# 0.7.11 shoulder middle ground: armpit band (runtime-path renders, back faces culled)

`compare_12_063_079_0711.jpg`: the 12 o'clock pose (both arms up) from the select camera, a 3/4 view and a low 3/4
view: 0.6.3 (coat web down to the belt), 0.7.9 (cut apart: detached arms, armpit holes in game), 0.7.11.
Other sheets, left to right: Idle 0, MenuIdle 0 (12) / 42 (3) / 84 (6) / 126 (9), Run 4 / 12, Select 12.

0.6.3 topology unchanged (no rip, no lids); only weights (tools/blender/add_shoulder_band.py on the 0.7.7 rig):
- one weight set per spot, so seams between the model's loose patches cannot open: welded open edges 20, as 0.6.3
- coat away from the shoulder has no arm weight: coat triangles above the belt with no arm weight grow at most
  1.10x in the clock poses and 1.23x in Run 4 (Run 12: 12 small hip triangles up to 1.52x, leg motion; Select: the
  neck plug following the lift)
- the armpit is a relaxed membrane between the sleeve and the coat within ~32 cm of the shoulder joint, so the
  stretch spreads over many faces instead of single slivers (top: 80 iterations, bottom: 120, used)
- runtime skinning vs Blender: at most 0.29 cm; renders at 4 and 2 skin bones
