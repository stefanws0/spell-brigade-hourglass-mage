#!/bin/sh
# All Pocket Watch review renders (runtime skinning path, back faces culled) into <review_dir>.
#   sh pw_make_review.sh <repo>/assets <review_dir>
B="${BLENDER:-/c/Program Files/Blender Foundation/Blender 5.3/blender.exe}"
HERE=$(cd "$(dirname "$0")" && pwd); A="$1"; R="$2"; F="$R/frames"; mkdir -p "$F"
run() { "$B" -b -P "$HERE/pw_review.py" -- "$A/HourglassMage_PocketWatch.hgm" "$A/HourglassMage_PocketWatch.hga" "$A/HourglassMage_PocketWatch.png" \
        "$A/PocketWatchHands.hgm" "$A/PocketWatchHands.json" "$A/PocketWatchHands.png" "$1" "$2" "$3" "$4" | grep -E "rror|Traceback"; }
run "$F/turn" "Idle:0" front,side,back,sideL,top55 600
run "$F" "Idle:0,15,30,45,60,75" front,side,threequarter 360
run "$F" "Run:0,2,4,6,8,10,12,14" front,side,threequarter 360
run "$F" "MenuIdle:0,20,40,60,80,100,120,140,160" front,threequarter 360
run "$F" "Flip:0,3,6,8,10,12,15,18,21" front,threequarter 360
run "$F/gif" "GIF:10:10:3:6" face,front 320
cd "$F"
python "$HERE/sheet.py" "$R/turnaround_idle.jpg" 5 turn/front_Idle_000.png turn/side_Idle_000.png turn/back_Idle_000.png turn/sideL_Idle_000.png turn/top55_Idle_000.png
python "$HERE/sheet.py" "$R/Idle_sheet.jpg" 6 front_Idle_0*.png side_Idle_0*.png threequarter_Idle_0*.png
python "$HERE/sheet.py" "$R/Run_sheet.jpg" 8 front_Run_*.png side_Run_*.png threequarter_Run_*.png
python "$HERE/sheet.py" "$R/MenuIdle_sheet.jpg" 9 front_MenuIdle_*.png threequarter_MenuIdle_*.png
python "$HERE/sheet.py" "$R/Flip_sheet.jpg" 9 front_Flip_*.png threequarter_Flip_*.png
python - "$F" "$R" <<'PY'
import sys, glob, os
from PIL import Image
F, R = sys.argv[1], sys.argv[2]
for view in ('face', 'front'):
    fr = [Image.open(p).convert('RGB') for p in sorted(glob.glob(os.path.join(F, 'gif', f'{view}_gif_*.png')))]
    fr = [f.convert('P', palette=Image.ADAPTIVE, colors=128) for f in fr]
    fr[0].save(os.path.join(R, f'hands_tick_lastgrain_{view}.gif'), save_all=True, append_images=fr[1:], duration=100, loop=0)
# in-game size: the top-down camera shows a wizard about 70-90 px tall
top = Image.open(os.path.join(F, 'turn', 'top55_Idle_000.png')).convert('RGB')
small = [top.resize((s, s), Image.LANCZOS) for s in (96, 128)]
canvas = Image.new('RGB', (96 * 4 + 128 * 4 + 40, 128 * 4 + 20), (60, 70, 55))
canvas.paste(small[0].resize((96 * 4, 96 * 4), Image.NEAREST), (10, 10)); canvas.paste(small[1].resize((128 * 4, 128 * 4), Image.NEAREST), (96 * 4 + 30, 10))
canvas.save(os.path.join(R, 'ingame_size_96_128px_x4.png')); small[0].save(os.path.join(R, 'ingame_size_96px.png'))
PY
echo REVIEW "$R"
