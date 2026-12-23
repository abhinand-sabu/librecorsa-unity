# Gravelworks — Unity mobile prototype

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

The Unity bridge compiles against a separate native checkout. `unity/prepare-playable.sh` copies local track geometry, collision data, car and audio into Unity Resources, which are packaged in the APK. Only stage files you have permission to use. Replace restricted assets or obtain permission before using them in this port. Do not share the RISE test APK.

## Upstream code and release requirements

[Powered by LibreCorsa](https://librecorsa.org). This independent prototype is based on LibreCorsa. The repository name and internal Unity paths identify the upstream dependency.

- LibreCorsa's current simulation code, including `SimWorld`, is [AGPL-3.0-or-later](https://github.com/librecorsa/librecorsa/blob/main/LICENSE) with [additional terms](https://github.com/librecorsa/librecorsa/blob/main/ADDITIONAL-TERMS.md). This attribution does not grant a separate license to the original bridge files.
- Before sharing a combined build, license the combined work under AGPL-3.0-or-later, preserve copyright and license notices, document changes and dates, and provide the license, additional terms and matching Corresponding Source. Include the exact native sources, modifications, Unity code and build scripts. This checkout alone is incomplete. For a modified network service, offer remote users access to the matching source under AGPL section 13.
- Use independent branding and identifiers for player builds. Keep the linked Powered by LibreCorsa credit in the pause menu. See the [trademark policy](https://github.com/librecorsa/librecorsa/blob/main/TRADEMARK.md).

## Asset credits

Check [upstream asset terms](https://github.com/librecorsa/librecorsa/blob/main/CREDITS.md) for each model, livery and recording. The code license does not cover these assets.

- **RISE Motordrome**, including RISE Short, by Alp Yalay — all rights reserved. The separate licenses for the trees do not cover the circuit.
- **Audio and other cars** — some are licensed exclusively for LibreCorsa. Verify the origin and permissions of each clip and model before use.
- **Mercedes-AMG GT3** by Vecarz (livery based on toddeppe's & VTX's versions, as credited by LibreCorsa) — [CC BY-NC-SA 4.0](https://creativecommons.org/licenses/by-nc-sa/4.0/)
- **Acacia Tree** by evolveduk & **Cliff Shrub** by Natural_Disbuster (lemedesign) — [CC BY 4.0](https://creativecommons.org/licenses/by/4.0/)
- **Asphalt Track** by Dimitrios Savva & **Pure Sky HDRIs** by Greg Zaal / Jarod Guest (Poly Haven) — CC0

## Next Up

- Poly Haven HDRI skybox & reflections
- Live lap timing, best lap, and RPM shift bar
- Additional cars, circuits, and wet/dry weather rendering
