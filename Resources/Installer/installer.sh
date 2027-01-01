#!/bin/bash
# Made by libval (@libval)
# Usage: bash installer.sh [Gorilla Tag folder] [--legal]
# Installs the menu, or updates the one that is there.
set -euo pipefail

BEPINEX_URL="https://github.com/BepInEx/BepInEx/releases/download/v5.4.23.6/BepInEx_win_x64_5.4.23.6.zip"
BEPINEX_SHA="6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755"
RELEASES="https://tianjo.cc/goldentrophy/iis.Stupid.Menu/releases/download"
SERVERS=("https://iidk.online" "https://iidk.space" "https://iidk.gay")
PROTO="=https"

fail() {
    echo "Error: $1" >&2
    exit 1
}

fetch() {
    curl -fsSL --proto "$PROTO" --connect-timeout 15 --max-time 600 --max-filesize 67108864 "$1" -o "$2"
}

# Prints the first answer that matches the pattern. The servers are mirrors, for networks that block one of them.
ask_servers() {
    local server answer
    for server in "${SERVERS[@]}"; do
        fetch "$server$1" "$TEMP_DIR/answer" || continue
        answer="$(tr -d '\r\n\0' < "$TEMP_DIR/answer" | LC_ALL=C grep -oP "$2" | head -n 1)" || continue
        echo "$answer"
        return 0
    done
    return 1
}

sha_of() {
    sha256sum < "$1" | cut -d ' ' -f 1
}

# Reads the version out of a menu dll. Prints nothing when the file is not the menu.
menu_version() {
    LC_ALL=C grep -aoP 'org\.iidk\.gorillatag\.iimenu.{1,60}?\K\d{1,4}(\.\d{1,4}){2,3}(?=\x00\x00)' "$1" | head -n 1 || true
}

is_legal() {
    LC_ALL=C grep -aqF "Stupid Menu Legal" "$1"
}

is_older() {
    [ "$1" != "$2" ] && [ "$(printf '%s\n' "$1" "$2" | sort -V | head -n 1)" = "$1" ]
}

main() {
    local game="" legal=false
    local arg
    for arg in "$@"; do
        case "$arg" in
            --legal) legal=true ;;
            *) game="$arg" ;;
        esac
    done

    echo "Starting installer..."

    echo "Step 1. Checking dependencies..."
    local dependencies=(curl unzip sha256sum flock realpath) cmd
    for cmd in "${dependencies[@]}"; do
        command -v "$cmd" >/dev/null 2>&1 || fail "Missing dependency: $cmd"
    done

    if [ -z "$game" ]; then
        # From the terminal, since stdin is the script itself when it is piped into bash
        read -r -p "Enter where Gorilla Tag is on your PC (Press CTRL+SHIFT+V to paste!): " game < /dev/tty
    fi
    [ -d "$game" ] || fail "Game directory does not exist!"
    game="$(realpath -- "$game")"
    [ -n "$(find "$game" -maxdepth 1 -iname "gorilla*tag.exe" -print -quit)" ] || fail "Gorilla Tag.exe is not in that folder"
    [ -w "$game" ] || fail "You are not allowed to change files in that folder"

    exec 9< "$game"
    flock -n 9 || fail "The installer is already running for this folder"

    # make temporary directory because im not putting that in downloads bro
    TEMP_DIR="$(mktemp -d)"
    NEW_FILE=""
    trap 'rm -rf "$TEMP_DIR"; [ -z "$NEW_FILE" ] || rm -f "$NEW_FILE"' EXIT

    local plugins="$game/BepInEx/plugins" current="" current_version="" file version
    for file in "$plugins" "$game/Mods"; do
        [ ! -d "$file" ] || find "$file" -type f \( -name "*.iimenu-new" -o -name "*.iimenu-old" \) -delete
    done
    while IFS= read -r -d '' file; do
        version="$(menu_version "$file")"
        [ -n "$version" ] || continue
        if [ -z "$current" ] || is_older "$current_version" "$version"; then
            current="$file"
            current_version="$version"
        fi
    done < <(find "$plugins" "$game/Mods" -type f -iname "*.dll" -print0 2>/dev/null)

    if [ -n "$current" ]; then
        echo "Found version $current_version: $current"
        legal=false
        ! is_legal "$current" || legal=true
    fi
    local name="iis_Stupid_Menu" target="$plugins/ii's Stupid Menu.dll" sha_path=""
    if $legal; then
        name="iis_Stupid_Menu_Legal"
        target="$plugins/ii's Stupid Menu Legal.dll"
        sha_path="/legal"
    fi
    target="${current:-$target}"

    echo "Step 2. Checking for the latest version..."
    local latest expected
    latest="$(ask_servers /serverdata '"menu-version"\s*:\s*"\K\d{1,4}(\.\d{1,4}){2,3}(?=")')" || fail "Could not get the latest version. Nothing was changed, try again later."
    expected="$(ask_servers "/sha/$latest$sha_path" '^\s*\K[0-9a-fA-F]{64}(?=\s*$)')" || fail "Could not get the SHA-256 of version $latest. Nothing was changed, try again later."
    expected="${expected,,}"

    if [ -n "$current" ] && is_older "$latest" "$current_version"; then
        echo "You have $current_version, which is newer than the latest release ($latest). Nothing to update."
        return
    fi

    local download=true
    if [ "$current_version" = "$latest" ] && [ "$(sha_of "$current")" = "$expected" ]; then
        echo "You already have the latest version."
        download=false
    fi

    if $download; then
        echo "Step 3. Downloading ii's Stupid Menu² $latest..."
        local temp="$TEMP_DIR/menu.dll"
        fetch "$RELEASES/$latest/$name.dll" "$temp" || fail "The download failed. Nothing was changed, try again later."
        [ "$(sha_of "$temp")" = "$expected" ] || fail "The download does not match the official release (wrong SHA-256). Nothing was changed."
        [ "$(menu_version "$temp")" = "$latest" ] || fail "The downloaded file is not version $latest of the menu. Nothing was changed."
        local got_legal=false
        ! is_legal "$temp" || got_legal=true
        [ "$got_legal" = "$legal" ] || fail "The server sent the wrong edition of the menu. Nothing was changed."

        echo "SHA-256 matched."
    fi

    if [ -d "$game/MelonLoader" ] && [ ! -f "$game/BepInEx/core/BepInEx.dll" ]; then
        [ -n "$current" ] || target="$game/Mods/$(basename "$target")"
    else
        if [ ! -f "$game/winhttp.dll" ] || [ ! -f "$game/BepInEx/core/BepInEx.dll" ]; then
            echo "Step 4. Installing BepInEx 5.4.23.6..."
            fetch "$BEPINEX_URL" "$TEMP_DIR/bepinex.zip" || fail "The BepInEx download failed, try again later."
            [ "$(sha_of "$TEMP_DIR/bepinex.zip")" = "$BEPINEX_SHA" ] || fail "The BepInEx download is not the file it should be."
            unzip -oq "$TEMP_DIR/bepinex.zip" "BepInEx/*" -d "$game"
            unzip -nq "$TEMP_DIR/bepinex.zip" -x winhttp.dll -d "$game"
            # Starts the loader, so it goes last: a half finished install then stays off and is redone next time
            unzip -oq "$TEMP_DIR/bepinex.zip" winhttp.dll -d "$game"
            echo "BepInEx successfully installed!"
        fi
        if [ ! -f "$game/BepInEx/config/BepInEx.cfg" ]; then
            mkdir -p "$game/BepInEx/config"
            # The values of Resources/Git/BepInEx.cfg that are not already the BepInEx defaults
            cat > "$game/BepInEx/config/BepInEx.cfg" <<'CONFIG'
[Chainloader]
HideManagerGameObject = true

[Logging]
LogConsoleToUnityLog = true

[Logging.Console]
Enabled = true
LogLevels = All
CONFIG
        fi
    fi

    if $download; then
        echo "Step 5. Installing ii's Stupid Menu²..."
        mkdir -p "$(dirname "$target")"
        NEW_FILE="$target.iimenu-new"
        cp "$TEMP_DIR/menu.dll" "$NEW_FILE" || fail "The menu could not be written to $(dirname "$target"). Nothing was changed." # and this as well grosh
        sync
        [ ! -f "$target" ] || cp -p "$target" "$target.iimenu-old"
        mv -f "$NEW_FILE" "$target"
        if [ "$(sha_of "$target")" != "$expected" ]; then
            [ ! -f "$target.iimenu-old" ] || mv -f "$target.iimenu-old" "$target"
            fail "The new file was damaged while it was written, so your old one was put back."
        fi
        rm -f "$target.iimenu-old"
        echo "ii's Stupid Menu² $latest successfully installed! Restart the game if it is running."
    fi

    echo ""
    echo "!!! IMPORTANT !!!"
    echo 'ADD THIS TO YOUR GORILLA TAG LAUNCH OPTIONS: WINEDLLOVERRIDES="winhttp=n,b" %command%'
    echo ""
    echo "IF YOU DO NOT ADD THIS TO YOUR LAUNCH OPTIONS BEPINEX WILL NOT LOAD!!!"
}

main "$@"
