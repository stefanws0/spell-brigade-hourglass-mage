#!/bin/sh
# 0.8.3: weight clean-up + select-screen clips + export, per skin, from its rigged blend.
#   sh build_menu.sh <Key> <rigged.blend> <work_dir>
#   PocketWatch: pw_3_rigged.blend, own clips (menu_pocket.py, 0.8.7; menuidle_lower.py and menuidle_handup.py were
#                the 0.8.2-0.8.6 way of reworking Horatio's MenuIdle)
#   Candle:      s3_rigged.blend,   own clips (menu_candle.py)
#   Cuckoo:      s3_rigged.blend,   own clips (menu_cuckoo.py), the green vest never follows the arms
# Writes <work_dir>/s3c_clean.blend, <work_dir>/s3m_menu.blend and assets/HourglassMage_<Key>.{hgm,hga} (the texture
# is left alone: the clean-up does not touch the UVs), then runs tools/stretch_check.py on every clip.
B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.3/blender.exe}"
HERE=$(cd "$(dirname "$0")" && pwd); A=$(cd "$HERE/../../../assets" && pwd -W); K="$1"; W="$3"
case "$K" in
  PocketWatch) OBJ=PocketWatch; RULES="cuff,shoulder=0.22,boots=0.17"; CLIPS="$HERE/menu_pocket.py"; CARGS=""; CLIPS2="$HERE/run_tune.py";;
  Candle)      OBJ=Candle;      RULES="boots=0.235"; CLIPS="$HERE/menu_candle.py"; CARGS=""; CLIPS2="$HERE/run_tune.py"; C2ARGS="${RUN_ARGS:-23 62 4 12 0}";;
  Cuckoo)      OBJ=Cuckoo;      RULES="green,boots=0.235"; CLIPS="$HERE/menu_cuckoo.py"; CARGS=""; CLIPS2="$HERE/run_tune.py"; C2ARGS="${RUN_ARGS:-23 62 4 12 0}";;
  *) echo "unknown skin $K"; exit 1;;
esac
"$B" -b "$2" -P "$HERE/weight_cleanup.py" -- "$W/s3c_clean.blend" $OBJ 0.13 0.5 "$RULES" 2>&1 | grep -E "CLEANUP|rror|Trace"
# 0.8.16: the Pocket Watch's chain is freed from the watch's side and follows the head through the Flip
[ "$K" = PocketWatch ] && "$B" -b "$W/s3c_clean.blend" -P "$HERE/chain_follow.py" -- "$W/s3c_clean.blend" 2>&1 | grep -E "CHAIN|rror|Trace"
"$B" -b "$W/s3c_clean.blend" -P "$CLIPS" -- "$W/s3m_menu.blend" $CARGS 2>&1 | grep -E "ELBOW|rror|Trace"
for C2 in $CLIPS2; do "$B" -b "$W/s3m_menu.blend" -P "$C2" -- "$W/s3m_menu.blend" $C2ARGS 2>&1 | grep -E "ELBOW|HANDUP|TUNED|tuned|rror|Trace"; done
TMP=$(mktemp -d)
"$B" -b "$W/s3m_menu.blend" -P "$HERE/../export_hgm.py" -- "$TMP" $OBJ "HourglassMage_$K" 2>&1 | grep -E "HGM|rror"
"$B" -b "$W/s3m_menu.blend" -P "$HERE/../export_hga.py" -- "$A/HourglassMage_$K.hga" 2>&1 | grep -E "CLIP|rror"
cp "$TMP/HourglassMage_$K.hgm" "$A/"; rm -rf "$TMP"
python "$HERE/../../stretch_check.py" "$A/HourglassMage_$K.hgm" "$A/HourglassMage_$K.hga"
