#!/bin/bash
set -euo pipefail

RID="$1"
if [ -z "$RID" ]; then
    echo "Usage: $0 <runtime-identifier>"
    exit 1
fi

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ENTITLEMENTS="${SCRIPT_DIR}/Entitlements.plist"

PUB_DIR="./publish/${RID}"
APP_NAME="KingsValley1.app"
APP_DIR="${PUB_DIR}/${APP_NAME}"
MACOS_DIR="${APP_DIR}/Contents/MacOS"
RES_DIR="${APP_DIR}/Contents/Resources"

# Ad-hoc by default so forks and local builds still produce a launchable bundle.
# CI sets MACOS_SIGN_IDENTITY to a "Developer ID Application: ..." identity.
SIGN_IDENTITY="${MACOS_SIGN_IDENTITY:--}"

echo "Packaging macOS bundle for ${RID} into ${APP_DIR}..."

# The publish output goes to ./publish/<rid>; move it inside the bundle.
if [ ! -d "${PUB_DIR}" ]; then
    echo "Publish directory not found: ${PUB_DIR}" >&2
    exit 1
fi

mkdir -p "${MACOS_DIR}"
mkdir -p "${RES_DIR}"

find "${PUB_DIR}" -mindepth 1 -maxdepth 1 ! -name "${APP_NAME}" -exec mv {} "${MACOS_DIR}/" \;

# A nested .app without Info.plist makes `codesign --deep` fail with
# "bundle format unrecognized, invalid, or unsuitable".
find "${MACOS_DIR}" -mindepth 1 -maxdepth 1 -type d -name '*.app' -exec rm -rf {} +

# Build intermediates from the content pipeline are not runtime content.
if [ -d "${MACOS_DIR}/Content" ]; then
    find "${MACOS_DIR}/Content" -type d -name obj -prune -exec rm -rf {} + 2>/dev/null || true
fi

chmod +x "${MACOS_DIR}/KingsValley1"

cp tools/macos/Info.plist "${APP_DIR}/Contents/Info.plist"

ICON_SRC="src/KingsValley1.Desktop/Icon.png"
if [ -f "$ICON_SRC" ]; then
    echo "Generating AppIcon.icns from ${ICON_SRC}..."
    mkdir -p AppIcon.iconset
    sips -z 16 16     "$ICON_SRC" --out AppIcon.iconset/icon_16x16.png
    sips -z 32 32     "$ICON_SRC" --out AppIcon.iconset/icon_16x16@2x.png
    sips -z 32 32     "$ICON_SRC" --out AppIcon.iconset/icon_32x32.png
    sips -z 64 64     "$ICON_SRC" --out AppIcon.iconset/icon_32x32@2x.png
    sips -z 128 128   "$ICON_SRC" --out AppIcon.iconset/icon_128x128.png
    sips -z 256 256   "$ICON_SRC" --out AppIcon.iconset/icon_128x128@2x.png
    sips -z 256 256   "$ICON_SRC" --out AppIcon.iconset/icon_256x256.png
    sips -z 512 512   "$ICON_SRC" --out AppIcon.iconset/icon_256x256@2x.png
    sips -z 512 512   "$ICON_SRC" --out AppIcon.iconset/icon_512x512.png
    sips -z 1024 1024 "$ICON_SRC" --out AppIcon.iconset/icon_512x512@2x.png
    iconutil -c icns AppIcon.iconset -o "${RES_DIR}/AppIcon.icns"
    rm -rf AppIcon.iconset
else
    echo "No src/KingsValley1.Desktop/Icon.png found; the bundle uses the default icon."
fi

# Remove quarantine/provenance BEFORE signing so the resource seal is built
# from clean inputs. Without this, a fresh download is killed by Gatekeeper.
xattr -cr "${APP_DIR}" 2>/dev/null || true

echo "Signing ${APP_NAME} with: ${SIGN_IDENTITY}"
if [ "${SIGN_IDENTITY}" = "-" ]; then
    # --deep is required: the publish output contains unsigned DLLs/dylibs.
    codesign --force --deep --sign - "${APP_DIR}"
else
    # .NET (non-NativeAOT) needs the JIT entitlement with the hardened runtime.
    # Retry up to 3 times in case Apple's timestamp authority times out.
    SIGNED=0
    for attempt in 1 2 3; do
        if codesign --force --deep --options runtime --timestamp \
            --entitlements "${ENTITLEMENTS}" \
            --sign "${SIGN_IDENTITY}" "${APP_DIR}"; then
            SIGNED=1
            break
        fi
        echo "codesign attempt $attempt failed, retrying in 5 seconds..."
        sleep 5
    done
    if [ "$SIGNED" -ne 1 ]; then
        echo "codesign failed after 3 attempts."
        exit 1
    fi
fi

echo "Verifying signature..."
codesign --verify --deep --strict --verbose=2 "${APP_DIR}"

echo "macOS app bundle packaging complete."
