#!/usr/bin/env bash
set -euo pipefail

root=$(cd "$(dirname "$0")/.." && pwd)
project="$root/unity/LibreCorsa"
native="$root/librecorsa-native/app/src/main"
unity_editor_dir="${LIBRECORSA_UNITY_EDITOR_DIR:-/Applications/Unity/Hub/Editor/6000.6.11f1}"
android_ndk="${LIBRECORSA_ANDROID_NDK:-$unity_editor_dir/PlaybackEngines/AndroidPlayer/NDK}"
android_clang="$android_ndk/toolchains/llvm/prebuilt/darwin-x86_64/bin/aarch64-linux-android26-clang++"
if [[ ! -x "$android_clang" ]]; then
    echo "Android NDK compiler missing. Set LIBRECORSA_ANDROID_NDK to the installed NDK." >&2
    exit 1
fi

work=$(mktemp -d "${TMPDIR:-/tmp}/librecorsa-unity.XXXXXX")
trap 'rm -rf "$work"' EXIT
sources=("$root/unity/native/UnitySim.cpp" "$native"/cpp/{ai,core,physics,sim,track}/*.cpp)
flags=(-std=c++20 -O2 -ffast-math -fno-finite-math-only -fno-math-errno -fvisibility=hidden -I "$native/cpp")

echo "Building the Apple silicon Editor plug-in"
xcrun clang++ "${flags[@]}" -arch arm64 -mmacosx-version-min=13.0 -dynamiclib \
    "${sources[@]}" -o "$work/libLibreCorsaSim.dylib"

echo "Building the Android ARM64 plug-in"
"$android_clang" "${flags[@]}" -fPIC -shared -static-libstdc++ -Wl,-z,max-page-size=16384 \
    "${sources[@]}" -o "$work/libLibreCorsaSim.so"

copy_asset() {
    if ! cmp -s "$1" "$2"; then
        cp "$1" "$2"
    fi
}

resources="$project/Assets/PrivateAssets/Resources/RiseShort"
audio_resources="$resources/Audio"
plugins="$project/Assets/Plugins"
mkdir -p "$resources" "$audio_resources" "$plugins/macOS" "$plugins/Android/arm64-v8a"
copy_asset "$native/assets/models/amg-gt3-evo.glb" "$resources/AMG.glb"
copy_asset "$native/assets/models/rwanda_visual.glb" "$resources/RISE.glb"
copy_asset "$native/assets/tracks/rwanda_short.lctd" "$resources/Layout.bytes"
copy_asset "$native/assets/tracks/rwanda_colliders.bin" "$resources/Road.bytes"
copy_asset "$native/assets/tracks/rwanda_walls.bin" "$resources/Walls.bytes"
copy_asset "$native/assets/ASSET_CREDITS.txt" "$resources/ASSET_CREDITS.txt"
for clip in engine_on_4200 engine_on_6200 engine_on_8200 engine_on_11200 \
            engine_off_4200 engine_off_6200 engine_off_8200 engine_off_11200 \
            shift_up shift_down; do
    copy_asset "$native/assets/audio/${clip}.wav" "$audio_resources/${clip}.bytes"
done
copy_asset "$work/libLibreCorsaSim.dylib" "$plugins/macOS/libLibreCorsaSim.dylib"
copy_asset "$work/libLibreCorsaSim.so" "$plugins/Android/arm64-v8a/libLibreCorsaSim.so"
echo "RISE Short assets, audio banks, and both plug-ins are ready."
