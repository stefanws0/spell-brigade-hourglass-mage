# Candle Clock and Cuckoo Clock skins (0.8.1)

The Pocket Watch's pipeline (../skin_pocket_watch) with the landmarks in a json per skin instead of found by colour.
Blender 5.3; `W` = `Documents/SpellBrigadeRefs/meshy/skins/<candle|cuckoo>/work`, `A` = the repo's `assets`.

1. Decimate + bake with the Pocket Watch's steps 1-2 (`pw_1_decimate.py ... 6200|6800 0.85`, `pw_2_bake.py`) into
   `$W/s1_low.blend`, `$W/s2_baked.blend`.
2. `sh iterate.sh $W candle.json Candle` (or `cuckoo.json Cuckoo`): `skin_rig.py` fits Horatio's rig and weights,
   `export_skin.sh` writes `HourglassMage_<Key>.{hgm,hga,png}`, then quick review renders.
3. Candle only: `python candle_drips.py $A/HourglassMage_Candle.hgm <png> $A/HourglassMage_Candle.png` shifts the
   drips from blood red towards crimson-orange wax and keeps the red hour rings (run it on the exported map).
   `python ../../make_flame_texture.py $A/FlameMask.png`; `$A/CandleFlame.json` = top of the wick.
4. Cuckoo only: `blender -b $W/s3_rigged.blend -P ../skin_pocket_watch/pw_4_hands.py -- $W/s4_hands.blend $A cuckoo_dial.json`
   then export_hgm (`ClockHands` -> `CuckooHands`); `blender -b $W/s3_rigged.blend -P cuckoo_bird.py -- $A $W/s5_bird.blend`
   then export_hgm (`CuckooBird`).
5. All three skins (0.8.2), before exporting the .hga: `blender -b <rigged.blend> -P menuidle_lower.py -- <out.blend>`,
   then `export_hga.py` on `<out.blend>` (lowers the MenuIdle / Select elbows below the shoulders; the .hgm is unchanged).
6. `sh make_review.sh <Key> <review_dir> [CuckooHands]` with `REVIEW_EXTRA=review_extras.py` and `REVIEW_FLAME` /
   `REVIEW_BIRD` set (see review_extras.py) for the flame and the bird.
