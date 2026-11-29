# 0.7.7 neck plug (runtime-path renders, back faces culled)

Frames left to right: Flip 12, Idle 0/45, MenuIdle 0/84, Run 4/12, Select 4/6/9/12/15/18.
- Select: no see-through gap under the base ring during the twirl (the purple neck column stretches with the lift).
- Flip: the glass still lifts off its base on purpose (unchanged).
- Topology, welded: 20 open boundary edges, 2 non-manifold, the same as 0.6.3; the plug is closed (100 faces).
- Runtime skinning vs Blender: at most 0.26 cm off (Run), 0.04 cm in Select. Renders made at 4 and 2 skin bones.
Built by tools/blender/add_neck_plug.py on the 0.6.3 rig.
