# Pocket Watch skin pipeline (0.8.0)

From Stefan's Meshy OBJ to the mod's files. Blender 5.3, run from this folder; `W` = `Documents/SpellBrigadeRefs/meshy/skins/pocket-watch`.

1. `blender -b -P pw_1_decimate.py -- <meshy.obj> $W/work/pw_1_low.blend 6200 0.85`
   normalise (Z up, faces -Y, feet at 0, 2.084 m tall) and decimate; the watch face's dents, bezel, ring, chain and
   gloves are protected.
2. `blender -b $W/work/pw_1_low.blend -P pw_2_bake.py -- $W/work/pw_2_baked.blend $W/work/PocketWatch_color.png`
   new UVs, base colour baked from the high-poly (2048).
3. `blender -b <rig>/HourglassMage_rigged_v6_0711.blend -P pw_3_rig.py -- $W/work/pw_2_baked.blend $W/work/pw_3_rigged.blend`
   Horatio's rig and clips refitted, arms turned onto his arm direction, weights.
4. `blender -b $W/work/pw_3_rigged.blend -P pw_4_hands.py -- $W/work/pw_4_hands.blend ../../../assets`
   the clock hands mesh, texture and layout json.
5. `sh pw_export.sh $W/work/pw_3_rigged.blend ../../../assets $W/work/pw_4_hands.blend`
   writes `HourglassMage_PocketWatch.{hgm,hga,png}` and `PocketWatchHands.hgm`.
6. `sh pw_make_review.sh ../../../assets $W/review`
   turnaround, clip sheets, the hands GIF and an in-game-size view, through the runtime skinning maths with back faces
   culled (`pw_review.py`; its `Motion` class is a copy of `Core/ClockHandsMotion.cs`).
