#!/bin/bash
# Made by libval (@libval)
set -e

BEPINEX_REPO="https://api.github.com/repos/BepInEx/BepInEx/releases/latest"
IIS_STUPID_MENU_SQUARED_REPO="https://tianjo.cc/api/v1/repos/libval/silliness/releases/latest" # grosh please change this to your repository

echo "Starting installer..."

echo "Step 1. Checking dependencies..."
for cmd in curl jq unzip; do
    if ! command -v "$cmd" >/dev/null 2>&1; then
        echo "Missing dependency: $cmd"
        exit 1
    fi
done

read -r -p "Enter where Gorilla Tag is on your PC (Press CTRL+SHIFT+V to paste!): " GAME_DIR
if [ ! -d "$GAME_DIR" ]; then
    echo "Error: Game directory does not exist!"
    exit 1
fi

GAME_DIR="$(realpath "$GAME_DIR")"

if ! find "$GAME_DIR" -maxdepth 1 -iname "*.exe" -print -quit | grep -q .; then
    echo "Warning: Gorilla Tag not found in given folder"
fi

# make temporary directory because im not putting that in downloads bro
TEMP_DIR="$(mktemp -d)"
trap 'rm -rf "$TEMP_DIR"' EXIT

echo ""
echo "Step 2. Fetching latest BepInEx release..."
BEPINEX_URL=$(curl -fsSL "$BEPINEX_REPO" | jq -er '
    [.assets[]
    | select(.name | test("^BepInEx_win_x64_.*\\.zip$"))
    | .browser_download_url]
    | if length == 1 then .[0]
      else error("Expected exactly one Windows x64 ZIP asset")
      end
')
echo "Step 3. Downloading BepInEx..."
curl -fL "$BEPINEX_URL" -o "$TEMP_DIR/bepinex.zip"

echo "Step 4. Extracting BepInEx into Gorilla Tag folder..."
unzip -oq "$TEMP_DIR/bepinex.zip" -d "$GAME_DIR"
echo "BepInEx successfully installed!"

echo ""
echo "Step 5. Fetching latest ii's Stupid Menu² release..." # change arg pattern line to be the name of your stupid dll grosh
PLUGIN_URL=$(curl -fsSL "$IIS_STUPID_MENU_SQUARED_REPO" | jq -er \
    --arg pattern "^silliness\.dll$" '
    [.assets[]
    | select(.name | test($pattern))
    | .browser_download_url]
    | if length == 1 then .[0]
      else error("Expected exactly one matching plugin DLL")
      end
')

echo "Step 6. Downloading ii's Stupid Menu²..."
curl -fL "$PLUGIN_URL" -o "$TEMP_DIR/silliness.dll" # also change this to be the name of your stupid dll grosh
PLUGIN_DIR="$GAME_DIR/BepInEx/plugins"
mkdir -p "$PLUGIN_DIR"
cp "$TEMP_DIR/silliness.dll" "$PLUGIN_DIR/" # and this as well grosh
echo "ii's Stupid Menu² successfully installed!"

echo ""
echo "!!! IMPORTANT !!!"
echo 'ADD THIS TO YOUR GORILLA TAG LAUNCH OPTIONS: "WINEDLLOVERRIDES="winhttp=n,b" %command%"'
echo ""
echo "IF YOU DO NOT ADD THIS TO YOUR LAUNCH OPTIONS BEPINEX WILL NOT LOAD!!!"


