#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
resources=${1:-build/Resources}
test -f "$resources/data.js" && test -f "$resources/scene.html" || { echo "Missing prepared assets. See macos/README.md"; exit 1; }
out="build/YierPet.app/Contents"
mkdir -p "$out/MacOS" "$out/Resources"
cp Info.plist "$out/"
ditto "$resources" "$out/Resources"
cp world.js keys.txt library.html library.js bridge.js "$out/Resources/"
xcrun clang -fobjc-arc -O2 -arch arm64 -arch x86_64 -mmacosx-version-min=13.0 \
    -framework Cocoa -framework CoreGraphics -framework JavaScriptCore -framework WebKit \
    main.m -o "$out/MacOS/YierPet"
codesign --force --sign - --timestamp=none build/YierPet.app
codesign --verify --strict --verbose=2 build/YierPet.app
ditto -c -k --keepParent build/YierPet.app build/YierPet-universal.zip
