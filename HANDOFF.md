# Gravelworks Unity port handoff

See [release requirements](README.md#upstream-code-and-release-requirements) before staging assets or sharing builds. The new Android ID installs separately from the original test app.

**Always update `HANDOFF.md` whenever you make any change to the workspace.** Record what changed, the relevant Git commit, what you verified, and the next concrete step.

## Start here

Open `/Users/abhi/Vibe Coding/LibreCorsa Workspace` as the local Codex or Antigravity project and read `AGENTS.md`. Run `bash unity/prepare-playable.sh` from the repository root, open `unity/LibreCorsa/` in Unity Hub, and enter Play Mode in `Assets/Scenes/RiseShort.unity`.

## Verified development setup

- Standalone Unity CLI **1.1.0** resolves as `unity` in a fresh zsh session. Its binary is at `/Users/abhi/.unity/bin/unity`.
- Unity Hub installed the Apple silicon Editor **Unity 6.6 (6000.6.11f1)** at `/Applications/Unity/Hub/Editor/6000.6.11f1/Unity.app`.
- Android Build Support, Android SDK & NDK Tools, and OpenJDK are installed in the Editor's `PlaybackEngines/AndroidPlayer/` folder. The SDK includes API 36 and Unity's bundled ADB. The verified NDK is **r27c (27.2.12479018)** and the verified OpenJDK is **17.0.21**.
- The CLI was installed in standalone mode. Unity's optional agent plugin and skills are pending separate setup if requested.

## Unity workspace setup

- The `Prepare the LibreCorsa Unity workspace` commit on `codex/unity-port` follows native baseline `fa67bc3`.
- Created and registered the local Unity 6.6 project from Unity's blank URP template. The project uses URP 17.6.0, the Input System, and glTFast 6.14.1 for the quantized native GLB meshes. [Unity glTFast documentation](https://docs.unity3d.com/Packages/com.unity.cloud.gltfast@6.14/manual/features.html)
- Configured `io.github.abhinandsabu.gravelworks` as the Android application ID with landscape rotation, Android ARM64 / IL2CPP, minimum API 26, and target API 36. The Android Studio `Medium_Phone_API_37.0` emulator uses an ARM64 Google Play image.
- `unity/prepare-playable.sh` compiles the existing C++ sources and Unity bridge for the Apple silicon Editor and Android ARM64. It stages the original render models, track and collision bytes, and original credits under Git-ignored `Assets/PrivateAssets/Resources/RiseShort/`. Run it again after changing any native source or restaging assets in another worktree.

## Working Android baseline

- Git branch `codex/unity-port` starts at `fa67bc3`, the copied native baseline. The Android app and C++ simulation live in `librecorsa-native/`. The neighboring `librecorsa/` directory is the upstream reference snapshot.
- `builds/LibreCorsa-Native-0.2.1-debug.apk` is the reference APK. The emulator tested analog and button pedal modes, acceleration and braking, track switching, and dry and wet RISE rendering. The RMX3710 check verified the APK installed and launched. The copied workspace also passed the Android build, unit tests, native physics tests, and audio mixer tests.
- The native game has a virtual steering wheel, progressive brake pressure, per-wheel ABS, and the original AMG, Formula, and Porsche models. Its circuits include both RISE layouts, Red Bull Ring GP, and Okayama GP. The native game is the reference for handling and controls.
- Original car and track files, HDR skies, and asphalt maps are in `asset-sources/`. See the native app's `ASSET_CREDITS.txt` and the upstream notices for attribution. The source archive and private asset packs are local workspace files.

## First playable milestone

The Unity scene is a solo dry session with the **Mercedes-AMG GT3 Evo** on **RISE Short**, a chase camera, a virtual steering wheel, two pedals, and reset. In Play Mode use the virtual controls or **WASD** or the arrow keys. Press **R** or **RESET** to restart. Touch higher on either pedal to apply more pressure, drag to change pressure, and lift to release. **PEDALS ANALOG** switches to full-pressure buttons.

`unity/native/UnitySim.cpp` connects `SimWorld` to Unity. The native simulator still runs the vehicle's fixed 500 Hz step and queries the original track meshes and walls. The Unity presentation reflects X to match glTFast and retains the AMG's 0.368 m model offset and the stock LF/RF/LR/RR wheel pivots.

The Android build entry point is `LibreCorsa.Editor.RiseShortBuild.BuildAndroid`. It defaults to `Builds/Gravelworks-Prototype.apk` under the Unity project and uses `BuildOptions.CompressWithLz4` so Unity's chunked LZ4 archive avoids Android `Defl:N` random-access seek stalls when loading `RISE.glb`. Use Android ARM64 and the installed Unity SDK and NDK.

- The native C++ regression suite passed all 26,876 assertions, including an AI lap of RISE Short.
- Apple silicon Play Mode verified the AMG accelerating to 32 km/h, steering, braking to a stop, both pedal modes and release, four-wheel contact, and reset.
- Android ARM64 APK (`unity/LibreCorsa/Builds/LibreCorsa-Unity-RISE-Short.apk`, 193 MB, LZ4-compressed) built cleanly via `LibreCorsa.Editor.RiseShortBuild.BuildAndroid` and was verified on `emulator-5554` (`sdk_gphone64_arm64`, Android API 37): RISE Short loads in ~0.53 s with `Grounded wheel mask: F` (`4/4 CONTACT`), and touch verification confirmed analog throttle pressure, braking back to `0 km/h`, virtual steering wheel rotation, `PEDALS ANALOG` ↔ `PEDALS BUTTONS` full-pressure toggle, and `RESET` back to the start/finish line.
- Physical device verification and mobile URP/shadow optimization pass on **realme RMX3710** (`mt6768` / Mali-G52 MC2, Android 15 / API 35): disabled FP16 HDR, per-pixel additional lights, reflection/light probe blending, and the 6-iteration High-Quality Bloom post-processing pass on Mobile; enabled tile store-action optimization, `0.75` render scale, `globalTextureMipmapLimit = 1`, `StaticBatchingUtility.Combine(track)`, and `900 m` camera far clip; upgraded main light shadows to a tight `2048` soft shadow map (`m_ShadowDistance: 22`, Low PCF soft shadows, `0.78` strength, `0.25` depth bias / `0.4` normal bias). Fixed chase-camera longitudinal rubber-banding/stutter in `RaceSession.cs` by anchoring the chase distance directly to `car.position` and smoothing only heading (`cameraForward`) and elevation (`cameraY`) with a `0.05 s` simulation `dt` clamp.
- Upgraded `WheelGraphic.cs` to a larger (`264×264`) procedural GT3 racing wheel (sculpted dark rim, 9/3 grip bolsters, 12-o'clock mint marker, tapered 3-spoke metal plate, hub cap, and spoke buttons), added a bare-bones Pause Menu (`PAUSE` top-right button + Escape/Back toggle, freezing `SimWorld` with `RESUME`, `RESTART`, `PEDALS ANALOG / BUTTONS`, and a `DEBUG ON/OFF` profiler strip, plus auto-pause on app background).
- Eliminated the remaining localized GPU stutters on RMX3710 (`mt6768` / Mali-G52 MC2): added per-layer spherical `layerCullDistances` (104 `Shrub_*` at 110 m, 164 `Acacia_*` at 200 m, small/medium `Prop_*` at 190 m, track/grandstands/terrain at 680 m), restricted `receiveShadows` to `Track`/`Ground`/`Terrain`, kept the original glTFast track/car materials intact, tightened soft shadows to `1024 @ 18 m` with `0.65` render scale, disabled anisotropic filtering and Unity's unused PhysX/Box2D fixed-step loops, set `SleepTimeout.NeverSleep`, and set **OpenGL ES 3** as the primary Android Graphics API (`m_Automatic: 0`, `OpenGLES3` first with `Vulkan` fallback). On-device profiling confirmed RMX3710 jumped from `23–27 FPS / 67–150 ms` Vulkan stalls to **`39–41 FPS / 33 ms` max** on OpenGL ES 3.
- Added honest `README.md` crediting LibreCorsa and upstream asset authors, and published a clean history (Unity port files only — excluding `librecorsa/`, `librecorsa-native/`, `asset-sources/`, `builds/`, and `PrivateAssets/`) to `https://github.com/abhinand-sabu/librecorsa-unity`.

- Added vehicle & engine audio (`VehicleAudio.cs` + extended 96-byte `DrivingFrame` in `UnitySim.cpp` / `NativeSim.cs` with `rpm`, `redlineRpm`, `tireScrub`, `kerbIntensity`): `unity/prepare-playable.sh` stages the 4 on-throttle + 4 off-throttle RPM WAV bands (`4200`/`6200`/`8200`/`11200`) and `shift_up`/`shift_down` one-shots under Git-ignored `Assets/PrivateAssets/Resources/RiseShort/Audio/*.bytes`; `VehicleAudio.cs` runs a lock-free `OnAudioFilterRead` port of the native DSP mixer (overlap-crossfaded RPM bands, shift one-shots, procedural wind, kerb rumble, bandpass tire scrub, peak limiter, and `SOUND ON / OFF` toggle in the Pause Menu). Built clean Android ARM64 APK (`195 MB`).
- Fixed white-line Z-fighting on RISE Short (`+0.018 m` Y lift on `Ground_Road_Lines` / `Track_Markings*` / `Track_Pit_Markings` and `nearClipPlane = 0.45 m`), added working Reverse gear (`R`) via `GEAR D / R` HUD toggle (and `X` key) with a `0.22 s` shift cooldown in `UnitySim.cpp` (verified reversing to 15 km/h on RMX3710), added URP Unlit LED rear tail/brake light bars + center GT3 3rd brake/rain light + white reverse lamps fitted directly into the AMG's rear light housings, upgraded `WheelGraphic.cs` to a flat-bottom GT3 butterfly wheel with shift paddles, rotary dials, and LED shift bar, and moved `VehicleAudio` to a child GameObject to clear the `AudioListener` callback warning. Verified live on RMX3710.

## Next concrete step

- Push and verify the audio build on the physical RMX3710 once reconnected, sync the clean `abhinand-sabu/librecorsa-unity` GitHub repo with the audio milestone, then expand toward lap timing/sector HUD, additional cars/circuits, and wet/dry weather rendering.

For agent handoffs, record the current Git commit, what runs, what was tested, and the next concrete step here. Use separate Git worktrees for concurrent edits.
