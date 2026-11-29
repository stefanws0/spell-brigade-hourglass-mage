# Why 0.7.1/0.7.2 looked clean in Blender and broke in game

Checked with the exported files, not the .blend: `tools/blender/runtime_preview.py` (runtime skinning, back faces
culled) and `tools/blender/runtime_compare.py` (per vertex against Blender's deformation).

- **Export and runtime skinning are faithful.** The exported .hgm + .hga skinned with the runtime's maths (4 weights,
  the HGA's bind poses) matches Blender's own deformation to within 0.03 cm in MenuIdle/Idle/Select and 0.26 cm in Run,
  for both 0.6.3 and 0.7.2. The 4-weight cut changes nothing visible (299 vertices have more than 4 weights in Blender;
  none of them is off by more than 1 cm).
- **The 0.7.2 mesh itself had holes.** Welded by position, 0.6.3/0.7.4 has 20 open boundary edges; 0.7.2 has 410. The
  shoulder rip (sleeve vs coat patches split apart, then tucked) left open seams. In the game, which culls back faces,
  they show as dark gaps at the back of both shoulders and as loose slivers by the shoulders (`back_*`, `low34_*`,
  bottom rows).
- **Why the review missed it:** the review renders used EEVEE without backface culling, from the front and 3/4 front
  only, with the hollow patches' inside faces filling the holes. No back view, no culling.
- **Open question for the game:** Unity skins with QualitySettings.skinWeights. If the game is set to 2 bones, every
  vertex with 3-4 weights moves by up to ~6-9 cm (both meshes, `SKIN_BONES=2`). The 0.7.6 debug capture logs the
  setting; in-game screenshots will tell.

Rule from now on: every mesh change is reviewed with `runtime_preview.py` (front, back, 3/4 back, low; culled) and
the welded open-edge count must not grow over 0.6.3's 20.
