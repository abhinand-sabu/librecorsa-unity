# LibreCorsa Unity (Mobile Port Journey)

A small personal passion project documenting my journey experimenting with a **Unity 6 (URP)** Android mobile port built around the C++ vehicle simulation from **[LibreCorsa](https://librecorsa.org)**.

This is an early, work-in-progress prototype — not an official LibreCorsa release, and not a finished game. I'm pushing the code here mainly to document the build, debugging, and mobile-optimization journey as it evolves.

## What's Working So Far

- **Native C++ Physics Bridge** (`unity/native/UnitySim.cpp` + `NativeSim.cs`): Drives Unity's car transform, wheel steering/spin, and telemetry directly from LibreCorsa's fixed 500 Hz C++ vehicle simulation (`SimWorld`), preserving the original units, handling, and track collision queries.
- **First Playable Slice (RISE Short + Mercedes-AMG GT3 Evo)**:
  - Car-anchored chase camera (smooth heading & elevation damping without world-space rubber-banding)
  - Flat-bottom GT3 butterfly virtual steering wheel (`WheelGraphic.cs`) with shift paddles, rotary dials, and LED strip
  - Progressive analog throttle & brake pedals (`RaceTouchControl.cs`) with an Analog / Buttons toggle and working **Reverse (`GEAR D / R`)**
  - Visible LED rear tail lights, bright brake-light flare + center GT3 3rd brake light, and white reverse lamps
  - Real-time **Vehicle Audio** (`VehicleAudio.cs`): lock-free `OnAudioFilterRead` DSP port with 4 on-throttle + 4 off-throttle RPM bands, upshift/downshift one-shots, wind, kerb rumble, and tire scrub
  - Bare-bones Pause Menu (`RESUME`, `RESTART`, `PEDALS`, `SOUND ON/OFF`, and toggleable `DEBUG` frame/sim profiler strip)
- **Mobile Optimization Journey (tested on realme RMX3710 / Helio G85 / Mali-G52 MC2)**:
  - Switched Android APK packaging to `BuildOptions.CompressWithLz4` to eliminate multi-minute `Defl:N` random-access seek stalls when loading large GLB track assets on Android (load time dropped to ~0.5 s).
  - Prioritized **OpenGL ES 3** over Vulkan on Android, eliminating 67–150 ms Mali-G52 pipeline stalls and boosting frame rate significantly.
  - Tuned Mobile URP (disabled FP16 HDR, per-pixel additional lights, and Bloom; added tight `1024 @ 18 m` Low-PCF soft shadows, per-layer spherical draw-distance culling for foliage/props, ground-only shadow receiving, and half-res mobile mipmaps).

## What Is *Not* In This Repo

To respect upstream licensing and third-party asset terms, **this repository intentionally excludes**:

- Upstream LibreCorsa source files (`librecorsa/` and `librecorsa-native/`)
- Compiled native plugins (`libLibreCorsaSim.dylib` / `libLibreCorsaSim.so`) and built `.apk` files
- Car models, track meshes, collider binaries, skyboxes, and textures (`Assets/PrivateAssets/`)

This repo contains only the Unity project configuration, C# scripts, the thin `UnitySim.cpp` bridge, and helper scripts. Building locally requires your own local LibreCorsa checkout and asset files staged via `unity/prepare-playable.sh`.

## Credits & Attribution

All core vehicle physics, track geometry, and original car/circuit work belong to **LibreCorsa** and their respective authors:

- **LibreCorsa** — [https://librecorsa.org](https://librecorsa.org) · [https://github.com/librecorsa/librecorsa](https://github.com/librecorsa/librecorsa) (see upstream [`CREDITS.md`](https://github.com/librecorsa/librecorsa/blob/main/CREDITS.md))
- **RISE Motordrome** by Alp Yalay (LibreCorsa) — [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)
- **Mercedes-AMG GT3** by Vecarz (livery based on toddeppe's & VTX's versions, as credited by LibreCorsa) — [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)
- **Acacia Tree** by evolveduk & **Cliff Shrub** by Natural_Disbuster (lemedesign) — [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
- **Asphalt Track** by Dimitrios Savva & **Pure Sky HDRIs** by Greg Zaal / Jarod Guest (Poly Haven) — CC0

## Next Up

- Poly Haven HDRI skybox & reflections
- Live lap timing, best lap, and RPM shift bar
- Additional cars, circuits, and wet/dry weather rendering
