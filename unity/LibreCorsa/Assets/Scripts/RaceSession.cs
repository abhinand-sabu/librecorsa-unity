using System;
using System.Diagnostics;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using Debug = UnityEngine.Debug;

namespace LibreCorsa
{
    [RequireComponent(typeof(Camera))]
    public sealed class RaceSession : MonoBehaviour
    {
        private const string ResourceRoot = "RiseShort/";
        private const int LayerShrubs = 8;
        private const int LayerTrees = 9;
        private const int LayerProps = 10;
        private static readonly string[] WheelNames = { "WHEEL_LF", "WHEEL_RF", "WHEEL_LR", "WHEEL_RR" };
        private readonly Transform[] wheels = new Transform[4];
        private readonly Quaternion[] wheelBindRotations = new Quaternion[4];

        private Transform car;
        private Material tailLightMaterial;
        private Material centerBrakeMaterial;
        private Material reverseLightMaterial;
        private bool lastBraking;
        private bool lastReversing;
        private NativeSim sim;
        private RaceHud hud;
        private VehicleAudio vehicleAudio;
        private DrivingFrame frame;
        private Vector3 cameraForward;
        private float cameraY;
        private bool snapCamera;
        private bool paused;
        private bool skipNextStep;
        private readonly Stopwatch timer = new();
        private float dbgElapsed;
        private int dbgFrames;
        private float dbgMaxDtMs;
        private float dbgMaxSimMs;
        private float dbgMaxPresentMs;
        private int dbgStartGc;
        private int dbgStutters;
        private string gfxApi;

        private void Awake()
        {
            QualitySettings.vSyncCount = 0;
            QualitySettings.anisotropicFiltering = AnisotropicFiltering.Disable;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            Physics.simulationMode = SimulationMode.Script;
            Physics2D.simulationMode = SimulationMode2D.Script;
            var raceCamera = GetComponent<Camera>();
            raceCamera.fieldOfView = 58;
            raceCamera.nearClipPlane = 0.45f;
            raceCamera.farClipPlane = 680;
            var cullDistances = new float[32];
            cullDistances[LayerShrubs] = 110f;
            cullDistances[LayerTrees] = 200f;
            cullDistances[LayerProps] = 190f;
            raceCamera.layerCullDistances = cullDistances;
            raceCamera.layerCullSpherical = true;

            var audioHost = new GameObject("Vehicle Audio");
            audioHost.transform.SetParent(transform, false);
            vehicleAudio = audioHost.AddComponent<VehicleAudio>();
            vehicleAudio.Initialize();
            hud = RaceHud.Create(ResetSession, TogglePause, vehicleAudio.ToggleMute, vehicleAudio.Muted);
            try
            {
                var carModel = Load<GameObject>("AMG");
                var trackModel = Load<GameObject>("RISE");
                sim = new NativeSim(Load<TextAsset>("Layout").bytes, Load<TextAsset>("Road").bytes, Load<TextAsset>("Walls").bytes);

                var track = Instantiate(trackModel);
                track.name = "RISE Short";
                // Keep the AMG's self-shadow and contact shadow within the mobile shadow budget.
                foreach (var renderer in track.GetComponentsInChildren<Renderer>())
                {
                    string meshName = renderer.gameObject.name;
                    bool isGroundSurface = meshName.StartsWith("Track", StringComparison.OrdinalIgnoreCase)
                        || meshName.StartsWith("Ground", StringComparison.OrdinalIgnoreCase)
                        || meshName.StartsWith("Terrain", StringComparison.OrdinalIgnoreCase);

                    // Lift coplanar road line/marking decals slightly to eliminate Z-fighting on mobile depth buffers.
                    if (meshName.IndexOf("Lines", StringComparison.OrdinalIgnoreCase) >= 0
                        || meshName.IndexOf("Markings", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        renderer.transform.position += Vector3.up * 0.018f;
                    }

                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = isGroundSurface;
                    renderer.lightProbeUsage = LightProbeUsage.Off;
                    renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;

                    if (meshName.StartsWith("Shrub", StringComparison.OrdinalIgnoreCase))
                        renderer.gameObject.layer = LayerShrubs;
                    else if (meshName.StartsWith("Acacia", StringComparison.OrdinalIgnoreCase))
                        renderer.gameObject.layer = LayerTrees;
                    else if (meshName.StartsWith("Prop", StringComparison.OrdinalIgnoreCase) && renderer.bounds.size.magnitude < 25f)
                        renderer.gameObject.layer = LayerProps;
                }
                StaticBatchingUtility.Combine(track);

                car = new GameObject("Mercedes-AMG GT3 Evo").transform;
                var visual = Instantiate(carModel, car).transform;
                visual.localPosition = Vector3.down * 0.368f; // Native AMG model fit, in metres.
                foreach (var renderer in visual.GetComponentsInChildren<Renderer>())
                {
                    // Skip tiny interior/detail submeshes in the mobile shadow pass.
                    if (renderer.bounds.size.magnitude < 0.45f)
                        renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                }
                BuildRearLights(visual);
                BindWheels(visual);

                frame = sim.Read();
                vehicleAudio.ResetTelemetry(frame.Gear, frame.Rpm);
                snapCamera = true;
                Present(0f);
                dbgStartGc = GC.CollectionCount(0);
                gfxApi = SystemInfo.graphicsDeviceType.ToString();
                Debug.Log($"RISE Short ready. Grounded wheel mask: {frame.GroundedMask:X}. Gfx: {gfxApi} ({SystemInfo.graphicsDeviceName})");
            }
            catch (Exception exception)
            {
                sim?.Dispose();
                sim = null;
                hud.ShowError("Could not load RISE Short. See the Unity log.");
                Debug.LogException(exception);
            }
        }

        private static T Load<T>(string name) where T : UnityEngine.Object
        {
            var asset = Resources.Load<T>(ResourceRoot + name);
            if (asset == null)
                throw new InvalidOperationException($"Missing RISE Short asset: {name}. Run unity/prepare-playable.sh.");
            return asset;
        }

        private void BindWheels(Transform visual)
        {
            foreach (var node in visual.GetComponentsInChildren<Transform>(true))
            {
                int index = Array.IndexOf(WheelNames, node.name);
                if (index < 0)
                    continue;
                wheels[index] = node;
                wheelBindRotations[index] = node.localRotation;
            }

            for (int i = 0; i < wheels.Length; i++)
            {
                if (wheels[i] == null)
                    throw new InvalidOperationException($"AMG is missing the {WheelNames[i]} wheel pivot.");
            }
        }

        private void Update()
        {
            if (sim == null)
                return;

            var keyboard = Keyboard.current;
            if (keyboard != null && keyboard.escapeKey.wasPressedThisFrame)
                TogglePause();

            if (paused)
                return;

            bool left = keyboard != null && (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed);
            bool right = keyboard != null && (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed);
            bool gas = keyboard != null && (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed);
            bool brake = keyboard != null && (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed);
            if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
                ResetSession();
            if (keyboard != null && keyboard.xKey.wasPressedThisFrame)
                hud.ToggleReverse();

            if (skipNextStep)
            {
                skipNextStep = false;
                Present(0f);
                return;
            }

            float rawDt = Time.unscaledDeltaTime;
            float dt = Mathf.Min(rawDt, 0.05f);
            float steer = left || right ? (right ? 1f : 0f) - (left ? 1f : 0f) : hud.Steer;

            timer.Restart();
            frame = sim.Step(dt, gas ? 1f : hud.Throttle, brake ? 1f : hud.Brake, steer, !left && !right, hud.Reverse);
            float simMs = (float)timer.Elapsed.TotalMilliseconds;

            timer.Restart();
            Present(dt);
            float presentMs = (float)timer.Elapsed.TotalMilliseconds;

            vehicleAudio.UpdateTelemetry(frame);
            hud.UpdateTelemetry(frame, rawDt);
            RecordDebugSample(rawDt * 1000f, simMs, presentMs);
        }

        private void RecordDebugSample(float dtMs, float simMs, float presentMs)
        {
            dbgElapsed += dtMs * 0.001f;
            dbgFrames++;
            if (dtMs > dbgMaxDtMs) dbgMaxDtMs = dtMs;
            if (simMs > dbgMaxSimMs) dbgMaxSimMs = simMs;
            if (presentMs > dbgMaxPresentMs) dbgMaxPresentMs = presentMs;

            int gcCount = GC.CollectionCount(0) - dbgStartGc;
            if (dtMs > 45f)
            {
                dbgStutters++;
                Debug.Log($"STUTTER dt={dtMs:F1}ms sim={simMs:F2}ms present={presentMs:F2}ms gc={gcCount} spd={frame.SpeedKmh:F0} pos=({frame.Position.x:F0},{frame.Position.z:F0})");
            }

            if (dbgElapsed >= 0.5f)
            {
                int fps = Mathf.RoundToInt(dbgFrames / dbgElapsed);
                hud.SetDebugText($"{fps} FPS | MAX {dbgMaxDtMs:F0}ms | SIM {dbgMaxSimMs:F1}ms | STUT {dbgStutters} | GC {gcCount} | {gfxApi}");
                dbgElapsed = 0f;
                dbgFrames = 0;
                dbgMaxDtMs = 0f;
                dbgMaxSimMs = 0f;
                dbgMaxPresentMs = 0f;
            }
        }

        private void Present(float dt)
        {
            car.SetPositionAndRotation(frame.Position, frame.Rotation);
            for (int i = 0; i < wheels.Length; i++)
            {
                WheelFrame wheel = frame.GetWheel(i);
                var steer = Quaternion.AngleAxis(-wheel.SteerRad * Mathf.Rad2Deg, Vector3.up);
                var spin = Quaternion.AngleAxis(wheel.SpinRad * Mathf.Rad2Deg, Vector3.right);
                wheels[i].localRotation = wheelBindRotations[i] * steer * spin;
            }

            Vector3 flatForward = Vector3.ProjectOnPlane(car.forward, Vector3.up);
            if (flatForward.sqrMagnitude < 1e-6f)
                flatForward = cameraForward.sqrMagnitude > 1e-6f ? cameraForward : Vector3.forward;
            else
                flatForward.Normalize();

            if (snapCamera)
            {
                cameraForward = flatForward;
                cameraY = car.position.y;
                snapCamera = false;
            }
            else
            {
                float yawAlpha = 1f - Mathf.Exp(-dt / 0.09f);
                float heightAlpha = 1f - Mathf.Exp(-dt / 0.05f);
                cameraForward = Vector3.Slerp(cameraForward, flatForward, yawAlpha).normalized;
                cameraY = Mathf.Lerp(cameraY, car.position.y, heightAlpha);
            }

            Vector3 anchor = new(car.position.x, cameraY, car.position.z);
            Vector3 eye = anchor - cameraForward * 7.4f + Vector3.up * 2.75f;
            Vector3 look = anchor + cameraForward * 4.2f - Vector3.up * 0.1f;
            transform.SetPositionAndRotation(eye, Quaternion.LookRotation(look - eye, Vector3.up));

            bool braking = frame.Brake > 0.05f;
            bool reversing = frame.Gear == -1;
            if (braking != lastBraking || reversing != lastReversing)
            {
                lastBraking = braking;
                lastReversing = reversing;
                ApplyRearLights(braking, reversing);
            }
        }

        private void BuildRearLights(Transform visual)
        {
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (unlit == null)
                return;

            tailLightMaterial = new Material(unlit) { name = "AMG Tail LED" };
            centerBrakeMaterial = new Material(unlit) { name = "AMG Rain/Brake LED" };
            reverseLightMaterial = new Material(unlit) { name = "AMG Reverse LED" };

            // Left & right signature AMG GT3 horizontal LED tail/brake bars on the outer rear lenses
            CreateLightBar("TailLight_L", visual, new Vector3(-0.59f, 0.745f, -2.115f), Quaternion.Euler(0f, 14f, 2f), new Vector3(0.42f, 0.046f, 0.035f), tailLightMaterial);
            CreateLightBar("TailLight_R", visual, new Vector3(0.59f, 0.745f, -2.115f), Quaternion.Euler(0f, -14f, -2f), new Vector3(0.42f, 0.046f, 0.035f), tailLightMaterial);
            // Center vertical GT3 rain / 3rd brake light
            CreateLightBar("CenterBrakeLight", visual, new Vector3(0f, 0.34f, -2.21f), Quaternion.identity, new Vector3(0.05f, 0.095f, 0.025f), centerBrakeMaterial);
            // Left & right inner white reverse lamps
            CreateLightBar("ReverseLight_L", visual, new Vector3(-0.42f, 0.695f, -2.145f), Quaternion.Euler(0f, 10f, 0f), new Vector3(0.11f, 0.026f, 0.028f), reverseLightMaterial);
            CreateLightBar("ReverseLight_R", visual, new Vector3(0.42f, 0.695f, -2.145f), Quaternion.Euler(0f, -10f, 0f), new Vector3(0.11f, 0.026f, 0.028f), reverseLightMaterial);

            ApplyRearLights(false, false);
        }

        private static void CreateLightBar(string name, Transform parent, Vector3 localPos, Quaternion localRot, Vector3 localScale, Material mat)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = name;
            Destroy(bar.GetComponent<Collider>());
            bar.transform.SetParent(parent, false);
            bar.transform.localPosition = localPos;
            bar.transform.localRotation = localRot;
            bar.transform.localScale = localScale;
            var renderer = bar.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
        }

        private void ApplyRearLights(bool braking, bool reversing)
        {
            if (tailLightMaterial != null)
                tailLightMaterial.SetColor("_BaseColor", braking ? new Color(1.0f, 0.10f, 0.05f, 1f) : new Color(0.68f, 0.03f, 0.03f, 1f));
            if (centerBrakeMaterial != null)
                centerBrakeMaterial.SetColor("_BaseColor", braking ? new Color(1.0f, 0.08f, 0.04f, 1f) : new Color(0.28f, 0.02f, 0.02f, 1f));
            if (reverseLightMaterial != null)
                reverseLightMaterial.SetColor("_BaseColor", reversing ? new Color(0.95f, 0.98f, 1.0f, 1f) : new Color(0.10f, 0.11f, 0.12f, 1f));
        }

        private void TogglePause() => SetPaused(!paused);

        private void SetPaused(bool value)
        {
            if (paused == value)
                return;
            paused = value;
            hud?.CancelInput();
            hud?.SetPaused(paused);
            vehicleAudio?.SetPaused(paused);
            if (!paused)
                skipNextStep = true;
        }

        private void ResetSession()
        {
            if (sim == null)
                return;
            hud.CancelInput();
            hud.SetReverse(false);
            sim.Reset();
            frame = sim.Read();
            vehicleAudio?.ResetTelemetry(frame.Gear, frame.Rpm);
            snapCamera = true;
            skipNextStep = true;
            Present(0f);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused)
                hud?.CancelInput();
        }

        private void OnApplicationPause(bool appPaused)
        {
            if (appPaused)
                SetPaused(true);
        }

        private void OnDestroy() => sim?.Dispose();
    }
}
