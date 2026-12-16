#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"
resources=${1:-build/Resources}
test -f "$resources/data.js" && test -f "$resources/scene.html" || { echo "Missing prepared assets. See macos/README.md"; exit 1; }
out="build/YierPet.app/Contents"
mkdir -p "$out/MacOS" "$out/Resources"
cp Info.plist "$out/"
cp "$resources"/catalog*.json "$out/Resources/"
for item in AppIcon.icns Sticker-Sources.md YIERBUBU-LICENSE.txt data.js frames scene.html; do
    ditto "$resources/$item" "$out/Resources/$item"
done
node prepare-library.mjs "$out/Resources"
cp world.js keys.txt library.html library.js bridge.js "$out/Resources/"
xcrun clang -fobjc-arc -O2 -arch arm64 -arch x86_64 -mmacosx-version-min=13.0 \
    -framework Cocoa -framework CoreGraphics -framework JavaScriptCore -framework WebKit -framework ImageIO -framework ServiceManagement -framework UniformTypeIdentifiers \
    main.m -o "$out/MacOS/YierPet"
chmod -R a+rX "$out"
node --check library.js
node test.mjs "$out/Resources"
codesign --force --sign - --timestamp=none build/YierPet.app
codesign --verify --strict --verbose=2 build/YierPet.app
ditto -c -k --norsrc --keepParent build/YierPet.app build/YierPet-universal.zip
