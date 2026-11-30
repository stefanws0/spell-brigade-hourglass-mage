#!/bin/sh
# Export the rigged Pocket Watch to the mod's files: assets/HourglassMage_PocketWatch.{hgm,hga,png}
#   sh pw_export.sh <pw_3_rigged.blend> <repo>/assets [<pw_4_hands.blend>]
B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.3/blender.exe}"
HERE=$(dirname "$0"); TMP=$(mktemp -d)
"$B" -b "$1" -P "$HERE/../export_hgm.py" -- "$TMP" PocketWatch HourglassMage_PocketWatch | grep -E "HGM|rror"
"$B" -b "$1" -P "$HERE/../export_hga.py" -- "$2/HourglassMage_PocketWatch.hga" | grep -E "HGA|CLIP|rror"
cp "$TMP/HourglassMage_PocketWatch.hgm" "$2/"; cp "$TMP/HourglassMage.png" "$2/HourglassMage_PocketWatch.png"
cp "$TMP/HourglassMage_PocketWatch_check.json" "$2/../tools/blender/skin_pocket_watch/export_check.json"
rm -rf "$TMP"
# the clock hands (pw_4_hands.py must have run on the same file: object ClockHands)
if [ -n "$3" ]; then
  TMP=$(mktemp -d)
  "$B" -b "$3" -P "$HERE/../export_hgm.py" -- "$TMP" ClockHands PocketWatchHands | grep -E "HGM|rror"
  cp "$TMP/PocketWatchHands.hgm" "$2/"; rm -rf "$TMP"
fi
