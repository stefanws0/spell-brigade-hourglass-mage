#!/bin/sh
# Rig + export + quick review of one skin: sh iterate.sh <work_dir> <json> <Key> [jobs] [views]
B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.3/blender.exe}"
HERE=$(cd "$(dirname "$0")" && pwd); A="$HERE/../../../assets"; W="$1"
RIG="${RIG_BLEND:-$HOME/Documents/SpellBrigadeRefs/meshy/rig/HourglassMage_rigged_v6_0711.blend}"
"$B" -b "$RIG" -P "$HERE/skin_rig.py" -- "$W/s2_baked.blend" "$W/s3_rigged.blend" "$2" 2>&1 | grep -E "ARM|UNWEIGHTED|rror|Trace"
sh "$HERE/export_skin.sh" "$W/s3_rigged.blend" "$A" "$3" "$3" | grep -E "rror"
rm -rf "$W/rv" "$W/sh"
COLOR_SHELLS=1 "$B" -b -P "$HERE/../runtime_preview.py" -- "$A/HourglassMage_$3.hgm" "$A/HourglassMage_$3.hga" "$A/HourglassMage_$3.png" "$W/sh" "MenuIdle:40;Idle:0" select,back 2>&1 | grep -E "TOPOLOGY .welded|WEB"
"$B" -b -P "$HERE/../skin_pocket_watch/pw_review.py" -- "$A/HourglassMage_$3.hgm" "$A/HourglassMage_$3.hga" "$A/HourglassMage_$3.png" - - - "$W/rv" "${4:-Idle:0;Run:4,12;MenuIdle:40;Flip:10}" "${5:-front,threequarter,back}" 360 2>&1 | grep -E "rror|Trace"
cd "$W/rv" && python "$HERE/../skin_pocket_watch/sheet.py" ../first.jpg 5 front_*.png threequarter_*.png back_*.png ../sh/select_MenuIdle_040.png ../sh/back_MenuIdle_040.png ../sh/select_Idle_000.png ../sh/back_Idle_000.png
