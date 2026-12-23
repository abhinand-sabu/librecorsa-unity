using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace LibreCorsa
{
    internal sealed class RaceHud : MonoBehaviour
    {
        private static readonly Color Ink = new Color32(244, 249, 253, 255);
        private static readonly Color Panel = new Color32(13, 22, 31, 216);
        private static readonly Color Overlay = new Color32(6, 11, 16, 180);
        private static readonly Color ResumeTint = new Color32(34, 112, 82, 236);
        private static readonly Color ReverseTint = new Color32(176, 56, 48, 232);
        private static readonly Color Mint = new Color32(100, 227, 172, 255);
        private static readonly Color BrakeRed = new Color32(255, 136, 122, 255);
        private static readonly Vector2 TopLeft = new(0, 1);
        private static readonly Vector2 TopRight = Vector2.one;
        private static readonly Vector2 BottomLeft = Vector2.zero;
        private static readonly Vector2 BottomRight = new(1, 0);
        private static readonly Vector2 Center = new(0.5f, 0.5f);

        private RectTransform safe;
        private GameObject pauseMenu;
        private GameObject debugPanel;
        private Image reverseButtonBg;
        private Text speed, details, mode, reverseLabel, soundToggle, debugToggle, debugText, status;
        private RaceTouchControl wheel, gas, brake;
        private bool analog;
        private bool reverseMode;
        private bool debugVisible;
        private Func<bool> toggleMute;
        private Font font;
        private Rect safeArea;
        private Vector2Int screenSize;
        private float elapsed;
        private int frames;
        private int lastSpeed = int.MinValue;
        private int lastGear = int.MinValue;
        private int lastContacts = int.MinValue;
        private int lastFps = int.MinValue;

        public float Throttle => gas.Value;
        public float Brake => brake.Value;
        public float Steer => wheel.Value;
        public bool Reverse => reverseMode;

        public static RaceHud Create(Action reset, Action togglePause, Func<bool> toggleMute, bool initialMuted)
        {
            var root = new GameObject("Race HUD", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var hud = root.AddComponent<RaceHud>();
            hud.toggleMute = toggleMute;
            hud.Build(reset, togglePause, initialMuted);
            if (EventSystem.current == null)
            {
                var events = new GameObject("Race Input", typeof(EventSystem));
                var input = events.AddComponent<InputSystemUIInputModule>();
                if (input.actionsAsset == null)
                    input.AssignDefaultActions();
            }
            return hud;
        }

        private void Build(Action reset, Action togglePause, bool initialMuted)
        {
            GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.matchWidthOrHeight = 1f;
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            safe = NewRect("Safe area", transform);
            UpdateSafeArea();

            var panel = Box("Telemetry", safe, TopLeft, new Vector2(24, -24), new Vector2(238, 134), Panel);
            Write("RISE SHORT", panel, TopLeft, new Vector2(16, -9), new Vector2(205, 24), 16, Mint, TextAnchor.MiddleLeft);
            speed = Write("0 km/h", panel, TopLeft, new Vector2(16, -31), new Vector2(205, 58), 42, Ink, TextAnchor.MiddleLeft);
            details = Write("1  •  4/4 CONTACT", panel, TopLeft, new Vector2(16, -93), new Vector2(205, 30), 15, Ink, TextAnchor.MiddleLeft);

            Press("PAUSE", safe, TopRight, new Vector2(-24, -24), new Vector2(120, 52), Panel, togglePause);

            var debugBox = Box("Debug Strip", safe, new Vector2(0.5f, 1f), new Vector2(0, -24), new Vector2(540, 38), Panel);
            debugText = Write("DEBUG ...", debugBox, TopLeft, new Vector2(12, 0), new Vector2(516, 38), 15, Mint, TextAnchor.MiddleCenter);
            debugPanel = debugBox.gameObject;
            debugPanel.SetActive(debugVisible);

            var wheelHit = Box("Steering", safe, BottomLeft, new Vector2(24, 18),
                new Vector2(264, 264), Color.clear, true);
            var graphic = Place("Wheel", wheelHit, BottomLeft, Vector2.zero, wheelHit.sizeDelta);
            graphic.pivot = Center;
            graphic.anchoredPosition = wheelHit.sizeDelta * 0.5f;
            var ring = graphic.gameObject.AddComponent<WheelGraphic>();
            ring.color = Color.white;
            ring.raycastTarget = false;
            wheel = wheelHit.gameObject.AddComponent<RaceTouchControl>();
            wheel.Configure(true, null, position => graphic.localRotation = Quaternion.Euler(0f, 0f, -position * 180f));

            gas = Pedal("THROTTLE", -24f, Mint);
            brake = Pedal("BRAKE", -150f, BrakeRed);
            var revRect = Box("GearToggle", safe, BottomRight, new Vector2(-24f, 232f), new Vector2(110, 48), Panel, true);
            reverseButtonBg = revRect.GetComponent<Image>();
            var revBtn = revRect.gameObject.AddComponent<Button>();
            revBtn.targetGraphic = reverseButtonBg;
            revBtn.navigation = new Navigation { mode = Navigation.Mode.None };
            revBtn.onClick.AddListener(ToggleReverse);
            reverseLabel = Write("GEAR  D", revRect, TopLeft, Vector2.zero, new Vector2(110, 48), 18, Ink, TextAnchor.MiddleCenter);
            analog = PlayerPrefs.GetInt("AnalogPedals", 1) != 0;

            BuildPauseMenu(reset, togglePause, initialMuted);
            WriteMode();

            status = Write("", safe, Center, Vector2.zero,
                new Vector2(650, 80), 28, Ink, TextAnchor.MiddleCenter);
            status.gameObject.SetActive(false);
        }

        private void BuildPauseMenu(Action reset, Action togglePause, bool initialMuted)
        {
            var backdrop = NewRect("Pause Menu", transform);
            backdrop.anchorMin = Vector2.zero;
            backdrop.anchorMax = Vector2.one;
            backdrop.offsetMin = backdrop.offsetMax = Vector2.zero;
            var dim = backdrop.gameObject.AddComponent<Image>();
            dim.color = Overlay;
            dim.raycastTarget = true;

            var card = Box("Pause Card", backdrop, Center, Vector2.zero, new Vector2(320, 474), Panel);
            Write("PAUSED", card, TopLeft, new Vector2(0, -18), new Vector2(320, 40), 24, Mint, TextAnchor.MiddleCenter);
            Press("RESUME", card, TopLeft, new Vector2(32, -74), new Vector2(256, 54), ResumeTint, togglePause);
            Press("RESTART", card, TopLeft, new Vector2(32, -142), new Vector2(256, 54), new Color32(28, 42, 56, 236), () =>
            {
                reset();
                togglePause();
            });
            mode = Press("PEDALS", card, TopLeft, new Vector2(32, -210), new Vector2(256, 54), new Color32(28, 42, 56, 236), ToggleMode);
            soundToggle = Press(initialMuted ? "SOUND  OFF" : "SOUND  ON", card, TopLeft, new Vector2(32, -278), new Vector2(256, 54), new Color32(28, 42, 56, 236), ToggleSound);
            debugToggle = Press("DEBUG  OFF", card, TopLeft, new Vector2(32, -346), new Vector2(256, 54), new Color32(28, 42, 56, 236), ToggleDebug);

            Press("Powered by LibreCorsa", card, TopLeft, new Vector2(16, -410), new Vector2(288, 48),
                new Color32(28, 42, 56, 236), () => Application.OpenURL("https://librecorsa.org"));

            pauseMenu = backdrop.gameObject;
            pauseMenu.SetActive(false);
        }

        private void ToggleSound()
        {
            if (toggleMute == null || soundToggle == null)
                return;
            bool muted = toggleMute();
            soundToggle.text = muted ? "SOUND  OFF" : "SOUND  ON";
        }

        private void ToggleDebug()
        {
            debugVisible = !debugVisible;
            if (debugPanel != null)
                debugPanel.SetActive(debugVisible);
            if (debugToggle != null)
                debugToggle.text = debugVisible ? "DEBUG  ON" : "DEBUG  OFF";
        }

        public void SetDebugText(string text)
        {
            if (debugVisible && debugText != null)
                debugText.text = text;
        }

        public void SetPaused(bool paused)
        {
            if (pauseMenu != null)
                pauseMenu.SetActive(paused);
        }

        private RaceTouchControl Pedal(string label, float x, Color accent)
        {
            var size = new Vector2(110, 196);
            var rect = Box(label, safe, BottomRight, new Vector2(x, 24), size, Panel, true);
            var fill = Box("Pressure", rect, BottomLeft, new Vector2(5, 5), new Vector2(100, 0), accent);
            var labelText = Write(label, rect, TopLeft, Vector2.zero, new Vector2(size.x, 36), 17, Ink, TextAnchor.MiddleCenter);
            labelText.gameObject.AddComponent<Outline>().effectColor = new Color32(3, 9, 15, 220);
            var control = rect.gameObject.AddComponent<RaceTouchControl>();
            control.Configure(false, () => analog, pressure => fill.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, 186f * pressure));
            return control;
        }

        public void SetReverse(bool value)
        {
            reverseMode = value;
            if (reverseLabel != null)
                reverseLabel.text = reverseMode ? "GEAR  R" : "GEAR  D";
            if (reverseButtonBg != null)
                reverseButtonBg.color = reverseMode ? ReverseTint : Panel;
        }

        public void ToggleReverse() => SetReverse(!reverseMode);

        private void ToggleMode()
        {
            gas.Cancel();
            brake.Cancel();
            analog = !analog;
            PlayerPrefs.SetInt("AnalogPedals", analog ? 1 : 0);
            WriteMode();
        }

        private void WriteMode() => mode.text = analog ? "PEDALS  ANALOG" : "PEDALS  BUTTONS";

        public void CancelInput()
        {
            wheel.Cancel();
            gas.Cancel();
            brake.Cancel();
        }

        public void ShowError(string message)
        {
            status.text = message;
            status.gameObject.SetActive(true);
        }

        public void UpdateTelemetry(DrivingFrame frame, float dt)
        {
            elapsed += dt;
            frames++;
            if (elapsed < 0.25f)
                return;

            int contacts = 0;
            for (int i = 0; i < 4; i++)
                contacts += (frame.GroundedMask >> i) & 1;
            int kmh = Mathf.RoundToInt(Mathf.Abs(frame.SpeedKmh));
            int fps = Mathf.RoundToInt(frames / elapsed);
            if (kmh != lastSpeed)
            {
                lastSpeed = kmh;
                speed.text = $"{kmh} km/h";
            }
            if (frame.Gear != lastGear || contacts != lastContacts || fps != lastFps)
            {
                lastGear = frame.Gear;
                lastContacts = contacts;
                lastFps = fps;
                string gear = frame.Gear switch { -1 => "R", 0 => "N", _ => frame.Gear.ToString() };
                details.text = $"{gear}  •  {contacts}/4 CONTACT  •  {fps} FPS";
            }
            frames = 0;
            elapsed = 0f;
        }

        private void Update()
        {
            if (Screen.safeArea != safeArea || Screen.width != screenSize.x || Screen.height != screenSize.y)
                UpdateSafeArea();
        }

        private void UpdateSafeArea()
        {
            safeArea = Screen.safeArea;
            screenSize = new Vector2Int(Screen.width, Screen.height);
            safe.anchorMin = new Vector2(safeArea.xMin / screenSize.x, safeArea.yMin / screenSize.y);
            safe.anchorMax = new Vector2(safeArea.xMax / screenSize.x, safeArea.yMax / screenSize.y);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
        }

        private Text Press(string label, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size, Color fill, Action action)
        {
            var rect = Box(label, parent, anchor, offset, size, fill, true);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = rect.GetComponent<Graphic>();
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            button.onClick.AddListener(() => action());
            return Write(label, rect, TopLeft, Vector2.zero, size, 19, Ink, TextAnchor.MiddleCenter);
        }

        private Text Write(string value, RectTransform parent, Vector2 anchor, Vector2 offset, Vector2 size,
            int pointSize, Color color, TextAnchor alignment)
        {
            var label = Place(value, parent, anchor, offset, size).gameObject.AddComponent<Text>();
            label.text = value;
            label.font = font;
            label.fontSize = pointSize;
            label.fontStyle = FontStyle.Bold;
            label.color = color;
            label.alignment = alignment;
            label.raycastTarget = false;
            return label;
        }

        private static RectTransform Box(string name, Transform parent, Vector2 anchor, Vector2 offset,
            Vector2 size, Color color, bool hit = false)
        {
            var rect = Place(name, parent, anchor, offset, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.color = color;
            image.raycastTarget = hit;
            return rect;
        }

        private static RectTransform Place(string name, Transform parent, Vector2 anchor, Vector2 offset, Vector2 size)
        {
            var rect = NewRect(name, parent);
            rect.anchorMin = rect.anchorMax = rect.pivot = anchor;
            rect.anchoredPosition = offset;
            rect.sizeDelta = size;
            return rect;
        }

        private static RectTransform NewRect(string name, Transform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            return rect;
        }
    }
}
