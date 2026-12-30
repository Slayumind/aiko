#!/bin/zsh
# Builds libaiko_tinyasr.dylib, the library that reads speech with tinyasr, for both kinds of Mac, into
# artifacts/tinyasr. The twin of build-tinyasr.ps1, from the same sources with the same hashes.
#
# Only the person who makes a new version of the library runs this: it needs Rust with the targets
# aarch64-apple-darwin and x86_64-apple-darwin. Everybody else gets the ready file from our release:
# mac/Scripts/make-app.sh fetches it.
#
#   tools/build-tinyasr-mac.sh             # cargo from PATH
#   CARGO=<folder>/bin/cargo tools/build-tinyasr-mac.sh
set -euo pipefail
cd "$(dirname "$0")/.."

cargo="${CARGO:-cargo}"
commit="c2e03f26442ab2e4b9e14c3919a85eede2f86d84"
origin="https://raw.githubusercontent.com/dkaraush/tinyasr/$commit"
crate="native/tinyasr"
build="artifacts/tinyasr-build"
target="artifacts/tinyasr"
library="libaiko_tinyasr.dylib"

while read -r sha name; do
  file="$build/tinyasr/$name"
  if [ ! -f "$file" ]; then
    mkdir -p "$(dirname "$file")"
    curl -sSfL -o "$file" "$origin/$name"
  fi
  if [ "$(shasum -a 256 "$file" | cut -d' ' -f1)" != "$sha" ]; then
    rm -f "$file"
    echo "the SHA256 of $name does not match"
    exit 1
  fi
done < "$crate/sources.sha256"

# The oldest macOS Aiko runs on, as in mac/Package.swift.
export MACOSX_DEPLOYMENT_TARGET=14.0
export CARGO_TARGET_DIR="$PWD/$build/target"
# A panic keeps the path of its source file: without this the folder of this machine is in the library.
# The encoded form, because a path may have spaces.
export CARGO_ENCODED_RUSTFLAGS="--remap-path-prefix=$PWD=aiko"
flags=(--release --locked --offline --manifest-path "$crate/Cargo.toml")

"$cargo" test "${flags[@]}"
for kind in aarch64 x86_64; do
  "$cargo" build "${flags[@]}" --target "$kind-apple-darwin"
done

mkdir -p "$target"
lipo -create \
  "$CARGO_TARGET_DIR/aarch64-apple-darwin/release/$library" \
  "$CARGO_TARGET_DIR/x86_64-apple-darwin/release/$library" \
  -output "$target/$library"
# The path of this machine out of the file; make-app.sh signs the library with the app.
install_name_tool -id "@rpath/$library" "$target/$library"
codesign --force --sign - "$target/$library"
lipo -info "$target/$library"
shasum -a 256 "$target/$library"
