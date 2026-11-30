#!/bin/sh
# Export a rigged skin (skins/skin_rig.py output) to the mod's files: <assets>/HourglassMage_<Key>.{hgm,hga,png}
#   sh export_skin.sh <rigged.blend> <assets_dir> <Key> <object_name>
B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.3/blender.exe}"
HERE=$(cd "$(dirname "$0")" && pwd); TMP=$(mktemp -d)
"$B" -b "$1" -P "$HERE/../export_hgm.py" -- "$TMP" "$4" "HourglassMage_$3" | grep -E "HGM|rror"
"$B" -b "$1" -P "$HERE/../export_hga.py" -- "$2/HourglassMage_$3.hga" | grep -E "HGA|rror"
cp "$TMP/HourglassMage_$3.hgm" "$2/"; cp "$TMP/HourglassMage.png" "$2/HourglassMage_$3.png"; rm -rf "$TMP"
