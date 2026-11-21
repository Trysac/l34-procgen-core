#!/usr/bin/env bash
# Builds cpp/build-wasm/seedworks.wasm (WASI preview1 reactor exporting the C API of
# include/seedworks/capi.h) and prints raw and gzip sizes.
# Usage: source tools/env.sh; bash cpp/tools/build-wasm.sh
set -euo pipefail
here="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
out="$here/build-wasm"
mkdir -p "$out"
srcs=(json encode generate capi gen_maze gen_cave_terrain gen_td_route gen_dungeon gen_wfc gen_building)
files=()
for s in "${srcs[@]}"; do files+=("$here/src/$s.cpp"); done
zig c++ -std=c++20 -Os -target wasm32-wasi -mexec-model=reactor \
  -fno-exceptions -fno-rtti -DNDEBUG \
  -I"$here/include" -I"$here/src" \
  "${files[@]}" \
  -Wl,--strip-all -Wl,--gc-sections -Wl,--max-memory=268435456 \
  -o "$out/seedworks.wasm"
raw=$(wc -c < "$out/seedworks.wasm")
gz=$(gzip -9 -c "$out/seedworks.wasm" | wc -c)
echo "seedworks.wasm: raw ${raw} bytes, gzip -9 ${gz} bytes"
