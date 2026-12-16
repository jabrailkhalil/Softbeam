#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
app=dist/Softbeam.app
mkdir -p obj/Softbeam.iconset "$app/Contents/MacOS" "$app/Contents/Resources"
cp macos/Info.plist "$app/Contents/Info.plist"
plutil -lint "$app/Contents/Info.plist"
xcrun swift tools/MacIcon.swift
iconutil -c icns obj/Softbeam.iconset -o "$app/Contents/Resources/Softbeam.icns"
for arch in arm64 x86_64; do
    xcrun clang -O2 -target "$arch-apple-macos12.0" -c macos/Hardware.c -o "obj/Hardware-$arch.o"
    xcrun swiftc -swift-version 5 -O -target "$arch-apple-macos12.0" -import-objc-header macos/Hardware.h \
        macos/*.swift "obj/Hardware-$arch.o" -framework IOKit -o "obj/Softbeam-$arch"
done
lipo -create obj/Softbeam-arm64 obj/Softbeam-x86_64 -output "$app/Contents/MacOS/Softbeam"
lipo -archs "$app/Contents/MacOS/Softbeam"
lipo "$app/Contents/MacOS/Softbeam" -verify_arch arm64 x86_64
codesign --force --sign - --timestamp=none "$app"
codesign --verify --strict --verbose=2 "$app"
ditto -c -k --sequesterRsrc --keepParent "$app" dist/Softbeam-macOS.zip
if [[ "$*" == *--test* ]]; then
    checkdir=$(mktemp -d)
    ditto -x -k dist/Softbeam-macOS.zip "$checkdir"
    codesign --verify --strict "$checkdir/Softbeam.app"
    "$checkdir/Softbeam.app/Contents/MacOS/Softbeam" --self-test
fi
shasum -a 256 dist/Softbeam-macOS.zip
