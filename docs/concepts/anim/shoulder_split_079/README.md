# 0.7.9 shoulder split: closed shells (runtime-path renders, back faces culled)

Frames left to right: Idle 0, MenuIdle 0 (12 o'clock, both arms up) / 21 / 42 (3) / 84 (6) / 126 (9), Run 4 / 12, Select 12.
`shells_*`: body grey, arm L red, arm R blue, flat-coloured lids and neck plug green. 0.7.7 shows the bat wing (arm-red
coat panels stretching to the waist); 0.7.9 has none.

Checks (tools/blender/runtime_preview.py, tools/blender/runtime_compare.py):
- vertices with mixed body + arm weight: 0 (was 867); triangles bridging body and an arm: 0 (was 131)
- coat triangles above the belt stretched more than 1.5x: 0 in every MenuIdle frame (worst 1.16x); was up to 87
  triangles, 44x. Run: 5-10 small ones up to 4x at the hips; Select: the neck plug stretching with the lift (by design)
- welded open boundary edges: 20 overall, as in 0.6.3; per shell body 4, arm L 12, arm R 4 (sum 20): the lids close
  every opening the split made
- runtime skinning vs Blender: at most 0.26 cm (Run); renders at 4 and 2 skin bones
Built by tools/blender/add_shoulder_split.py on the 0.7.7 rig (0.6.3 mesh + neck plug).
