#!/bin/sh
# Review renders of one skin (runtime skinning path, back faces culled), like skin_pocket_watch/pw_make_review.sh.
#   sh make_review.sh <Key> <review_dir> [hands_prefix|-]
# Moving parts come in through REVIEW_EXTRA / REVIEW_FLAME / REVIEW_BIRD (see review_extras.py), set by the caller.
B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.3/blender.exe}"
HERE=$(cd "$(dirname "$0")" && pwd); A=$(cd "$HERE/../../../assets" && pwd -W)
K="$1"; R="$2"; F="$R/frames"; HP="${3:--}"; mkdir -p "$F"
if [ "$HP" = "-" ]; then H1=-; H2=-; H3=-; else H1="$A/$HP.hgm"; H2="$A/$HP.json"; H3="$A/$HP.png"; fi
run() { "$B" -b -P "$HERE/../skin_pocket_watch/pw_review.py" -- "$A/HourglassMage_$K.hgm" "$A/HourglassMage_$K.hga" "$A/HourglassMage_$K.png" \
        "$H1" "$H2" "$H3" "$1" "$2" "$3" "$4" | grep -E "rror|Traceback"; }
run "$F/turn" "Idle:0" front,side,back,sideL,top55 600
run "$F" "Idle:0,15,30,45,60,75" front,side,threequarter 360
run "$F" "Run:0,2,4,6,8,10,12,14" front,side,threequarter 360
run "$F" "MenuIdle:0,20,40,60,80,100,120,140,160" front,threequarter 360
run "$F" "Flip:0,3,6,8,10,12,15,18,21" front,threequarter 360
run "$F/gif" "GIF:8:10:2:4" face,front 320
cd "$F"
S="$HERE/../skin_pocket_watch/sheet.py"
python "$S" "$R/turnaround_idle.jpg" 5 turn/front_Idle_000.png turn/side_Idle_000.png turn/back_Idle_000.png turn/sideL_Idle_000.png turn/top55_Idle_000.png
python "$S" "$R/Idle_sheet.jpg" 6 front_Idle_0*.png side_Idle_0*.png threequarter_Idle_0*.png
python "$S" "$R/Run_sheet.jpg" 8 front_Run_*.png side_Run_*.png threequarter_Run_*.png
python "$S" "$R/MenuIdle_sheet.jpg" 9 front_MenuIdle_*.png threequarter_MenuIdle_*.png
python "$S" "$R/Flip_sheet.jpg" 9 front_Flip_*.png threequarter_Flip_*.png
python - "$F" "$R" <<'PY'
import sys, glob, os
from PIL import Image
F, R = sys.argv[1], sys.argv[2]
for view in ('face', 'front'):
    fr = [Image.open(p).convert('RGB').convert('P', palette=Image.ADAPTIVE, colors=128) for p in sorted(glob.glob(os.path.join(F, 'gif', f'{view}_gif_*.png')))]
    fr[0].save(os.path.join(R, f'lastgrain_{view}.gif'), save_all=True, append_images=fr[1:], duration=100, loop=0)
top = Image.open(os.path.join(F, 'turn', 'top55_Idle_000.png')).convert('RGB')
s96, s128 = top.resize((96, 96), Image.LANCZOS), top.resize((128, 128), Image.LANCZOS)
c = Image.new('RGB', (96 * 4 + 128 * 4 + 40, 128 * 4 + 20), (60, 70, 55))
c.paste(s96.resize((384, 384), Image.NEAREST), (10, 10)); c.paste(s128.resize((512, 512), Image.NEAREST), (414, 10))
c.save(os.path.join(R, 'ingame_size_96_128px_x4.png')); s96.save(os.path.join(R, 'ingame_size_96px.png'))
PY
echo REVIEW "$R"
