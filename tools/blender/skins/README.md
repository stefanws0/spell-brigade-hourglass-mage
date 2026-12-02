# Candle Clock and Cuckoo Clock skins (0.8.1)

The Pocket Watch's pipeline (../skin_pocket_watch) with the landmarks in a json per skin instead of found by colour.
Blender 5.3; `W` = `Documents/SpellBrigadeRefs/meshy/skins/<candle|cuckoo>/work`, `A` = the repo's `assets`.

1. Decimate + bake with the Pocket Watch's steps 1-2 (`pw_1_decimate.py ... 6200|6800 0.85`, `pw_2_bake.py`) into
   `$W/s1_low.blend`, `$W/s2_baked.blend`.
2. `sh iterate.sh $W candle.json Candle` (or `cuckoo.json Cuckoo`): `skin_rig.py` fits Horatio's rig and weights,
   `export_skin.sh` writes `HourglassMage_<Key>.{hgm,hga,png}`, then quick review renders.
3. Candle only: `python candle_drips.py $A/HourglassMage_Candle.hgm <png> $A/HourglassMage_Candle.png` shifts the
   drips from blood red towards crimson-orange wax and keeps the red hour rings (run it on the exported map).
   `python ../../make_flame_texture.py $A` (0.8.18: FlameSheet.png + FlameGlow.png); `$A/CandleFlame.json` = top of the wick.
4. Cuckoo only: `blender -b $W/s3_rigged.blend -P ../skin_pocket_watch/pw_4_hands.py -- $W/s4_hands.blend $A cuckoo_dial.json`
   then export_hgm (`ClockHands` -> `CuckooHands`); `blender -b $W/s3_rigged.blend -P cuckoo_bird.py -- $A $W/s5_bird.blend`
   then export_hgm (`CuckooBird`).
5. All three skins (0.8.3): `sh build_menu.sh <PocketWatch|Candle|Cuckoo> <rigged.blend> $W` runs `weight_cleanup.py`
   (rigid gloves, narrow armpit tube, the Cuckoo's vest off the arms; the Pocket Watch then `chain_follow.py`, 0.8.16:
   its chain freed from the watch's side and blended head-to-chest so it follows the Flip), then the select-screen clips (the Pocket Watch:
   `menuidle_lower.py -25 -50 0.5` on Horatio's clips; Candle and Cuckoo: their own `menu_candle.py` / `menu_cuckoo.py`
   written with `anim_kit.py`), exports the .hgm and .hga and runs `tools/stretch_check.py` on every frame of every clip.
   The texture is not re-exported (the UVs do not change), so the Candle's drip-shifted map stays.
6. `sh make_review.sh <Key> <review_dir> [CuckooHands]` with `REVIEW_EXTRA=review_extras.py` and `REVIEW_FLAME` /
   `REVIEW_BIRD` set (see review_extras.py) for the flame and the bird.
