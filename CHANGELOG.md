# Changelog

## 0.8.19

- Candle Clock flame, from the first in-game captures of 0.8.18 (Hourglass 0.9.33): in the run the flame now reads as
  one flickering tongue, but on the select screen and in the lobby two things showed. An orange band along the top of
  the cards: at those small sizes the sheet's smaller mipmaps blended each frame with its neighbour, whose flame base
  sits right above; the sheet now loads without mipmaps. And a faint square box round the flame, the size of the
  halo particle: the halo is taken off (FlameGlow.png is gone). The warm point light stays, and lights the wax top.

## 0.8.18

- Choosing Horatio, then opening the Wizards panel, switched the pick back to Reginald (Stefan, in a co-op lobby). The
  panel's Open resolves the stored pick through the game's CharacterSelectionResolver, which keeps a wizard only when
  CharacterAvailabilityChecker passes it (Enum.IsDefined: never for a modded id) and else answers Reginald; the panel
  then selected Reginald and synced him to the lobby. The 0.8.14 fix only covered the selection getters. The checker
  now passes Horatio once he exists, and his skins when switched on (IsSkinAvailable, so ResolveSkin keeps his
  outfit). That also covers the character buttons' confirm and the panel's OnSelected, which resolve the same way.
- Candle Clock: a better candle flame. The cards now step through an 8-frame flicker sheet (FlameSheet.png, our own
  art made by tools/make_flame_texture.py in the spirit of the game's brazier flame: a teardrop that sways and
  breathes, a white-yellow core low in the middle, yellow body, orange rim, a red-orange tip and a hint of blue at the
  base) at 12 fps, the inner cards three frames ahead, instead of one white teardrop tinted gold and orange. A soft
  warm halo (one camera-facing particle, LDR alpha blend, from the wick up, not over the face) and a small warm point
  light on the wax top and shoulders flicker with it; all three deepen towards gold on a Last Grain flare. Colours
  stay at or under 1, so the select screen draws them and bloom leaves them alone. Each frame is its own card mesh
  with that frame's UVs, swapped in as the flame burns: URP's Particles/Unlit shader ignores a material's tiling and
  offset, so a first in-game test drew all eight frames at once. The halo's material skips the alpha clip, which
  drew a hard ring round its mostly transparent tint.
- Pocket Watch: the Select clip no longer passes through the chain. The presenting right forearm rose through the
  chain hanging in front of the shoulder (in 63 of 75 frames) and the bow put that hand on the chest under it. The
  elbow now stays down at the side, the forearm comes forward low and outside the chain, and the bow sweeps the hand
  out low like the other one: no chain edge crosses a forearm or glove in any frame (tools/clip_check.py --arms
  --chain --cross, and the new PocketWatchSelectTests), and the arm edges through the coat are no more than at rest.
- Pocket Watch: drawn at 0.9 in every scene (select screen, lobby, run). With its wide coat and big watch it covered
  about a third more screen than Horatio at the same height (front silhouette 1.78 against 1.35 m^2; Candle 1.22,
  Cuckoo 1.37); at 0.9 it is 1.44 (SkinInfo.ModelScale).
- Skin capture tour: "wizards" (opens the Wizards panel with Horatio picked and logs the pick) and "close" (close-ups
  in the run); the select tour also shoots the Select clip's bow.

## 0.8.17

- New outfit thumbnails for the Pocket Watch, Candle Clock and Cuckoo Clock, painted in the vanilla wizards' thumbnail
  style (Stefan: "badges ... generated in chat"): a tight head-and-shoulders crop on a painted diagonal gradient with
  chunky shapes and dark painted outlines, each skin its own background (teal-blue, plum, forest green), as the
  vanilla skins have. The old ones were small 3D renders on the Sandglass's purple. Painted in ChatGPT from the
  skins' renders with vanilla thumbnails as the style reference (art/thumbnails/*_painting.jpg), with 8 % less
  saturation; the locked thumbnails are flat black silhouettes (from ChatGPT mattes, art/thumbnails/*_matte.jpg) on
  the vanilla locked backdrop's charcoal, and the in-run portraits the face's square
  (tools/make_skin_thumbnails.py). Sizes as the game's sprites: 416x386, 416x386, 256x256.
- The Sandglass's thumbnails (outfit/select and in-run) have 12 % less saturation (mean 0.69 to 0.60; the vanilla
  skins' median is 0.63), tools/thumb_saturation.py.

## 0.8.16

- Pocket Watch: the watch chain follows the head through the Flip. The head turns 180 degrees against the chest there;
  the chain's watch part was rigid on the head and its foot on the shoulder, so the 25 cm between them stretched into
  a gold shard across the collar (26.8x). The strand from the crown to the shoulder (about 1.2 m) is now freed from
  the watch's side (Meshy had fused them) and blends from the head at the crown to the chest at the shoulder, so the
  turn is spread along all of it: it swings round with the watch and no chain edge passes 1.92x in any frame of any
  clip (Idle, Run, MenuIdle and Select look as before: within 1.13x). The two sides of the cut are closed with lids
  (navy on the watch, gold on the strand), hidden at rest, and the coat under the chain's foot no longer takes a share
  of the head's turn (tools/blender/skins/chain_follow.py, run by build_menu.sh after the weight clean-up).
  ChainStretchTests checks every frame; stretch_check.py has a --box option to check one area.
- Debug.SkinCaptureTour takes "flip": at the start of the run the Flip is held at frames 8-13 and each is shot from
  the gameplay camera and from close by (ClipMixer.HoldFlip, a capture aid only).

## 0.8.15

- Each skin has its own portraits: the outfit buttons showed the Sandglass four times. The Pocket Watch, Candle Clock
  and Cuckoo Clock get an outfit/select portrait (416x386), a locked silhouette and an in-run player-list portrait
  (256x256), rendered from the game models in the Sandglass art's framing, with its purple painted backdrop and dark
  outline (tools/make_skin_portraits.py; pw_review.py's new "portrait" view). SkinAssetTests checks that every skin
  has its own.
- The Cuckoo Clock's outfit tagline is now "Black Forest oak. Calls on the hour.": the old one wrapped onto a
  second line and ran into the READY button. TextsTests keeps every tagline within 40 characters (the Candle's).

## 0.8.14

- Outfit menu fixed: with Horatio selected it listed Reginald's outfits, and clicking one switched the wizard to
  Reginald. The game's GetSelectedCharacter/GetSelectedSkin check the stored id against the game's own list of
  wizards inside the getter and answer Reginald (0) for a modded one, even while Horatio is stored as selected. Since
  the outfit menu, its click, the lobby sync and a run's spawn all ask those getters, a run could also start as
  Reginald. Both getters now answer Horatio and his stored skin while he is the stored selection (SelectionFixTests).
- Debug.SkinCaptureTour "outfit": opens the outfit menu for Horatio, clicks each of his skins and logs what the
  menu's own lookups return, then looks at Reginald's menu.

## 0.8.13

Checked in the real game for the first time: lobby, select screen and a solo run for every skin (Debug.SkinCaptureTour).
- Candle Clock flame: the 0.8.12 material holds up in game. It is a small orange flame in the lobby, on the select
  screen and in a run, with no black card and no bloom disc. The Select flare was too much on the real select screen
  (a big pale cone over the head): it now grows to 1.2× (was 1.4×) and stays orange-gold.
- Pocket Watch select screen: the bow at the end of his Select tipped the watch 18° and lowered it 9.5 cm, which
  from the lobby's raised camera read as the face squashed and sunk into the collar. The body still bows, but the
  head leans back against it: the watch now tips at most 8° and drops at most 3.9 cm (tools/head_shape.py).
- Cuckoo Clock bird: seen from the front, sliding out of the door barely showed. It now comes further out
  (0.30, was 0.21), a little up, and grows by 30 % while it is out.
- Debug.SkinCaptureTour (developer aid, empty = off): "menus,1002" walks into a solo game, shows every skin in the lobby
  and on the select screen, then plays a short run as skin 1002 (standing, running in a circle, standing), saves
  screenshots into BepInEx/HourglassCaptures/tour and quits the game.

## 0.8.12

- Cuckoo Clock boots: each boot is now rigid on its foot bone, blending into the shin only over its top 5 cm. Before,
  the heels were partly on the pelvis and the shafts on the shins, so a boot bent and swelled (up to 21 % in the run)
  instead of lifting with the foot. BootShapeTests checks every frame of every clip: each boot keeps its rest-pose size
  within 3 % in its foot's space (tools/boot_check.py prints the numbers).
- Cuckoo Clock select screen, softer: the bob's body follows the bird's calls through a spring (it lags, overshoots and
  settles, with a small lean back before each bob), the head follows the body through a looser one, the thumbs ride
  the belt as he tips, and the hips shift his weight; the proud nod settles the same way (2.2 s). In the MenuIdle the
  pendulum sway now travels up the body (chest and head lag the hips), the hands ride the hips and the wing-flaps are
  smooth at their turns.
- Pocket Watch Select at Horatio's pace: 2.5 s (was 1.8 s), the presenting hand rises over 0.6 s and the bow eases in
  and out over 0.8 s. Peak arm speed is now 9.7 degrees a frame, against 15.4 in Horatio's Select (was 21.7).
- Select screen, all skins: the Select clip eases in from the idle and back out over 0.3 s (was a 0.08 s linear cut,
  kept for the in-game Flip's timing but now eased too).
- tools/arm_speed.py: peak arm angular speed per clip.

## 0.8.11

- Pocket Watch MenuIdle at Horatio's full range: the arms follow his clock path as it is, stopped only where a glove
  would come within 3 cm of the watch rim (about 1:50 and 10:10 o'clock: the watch is much wider than his hourglass)
  or the coat (about 4:50 and 7:10). Both hands now come up beside the watch at the start and end of the loop.
- Pocket Watch weights: the shoulder smoothing reaches further (22 cm round each shoulder joint, was 14 cm), so the
  coat's shoulder follows the raised arm in a smooth falloff to the chest instead of a seam; the armpit tube, the cuff
  rings on the forearms and the rigid gloves are unchanged.
- Packaging: the skins' layout files (PocketWatchHands.json, CandleFlame.json, CuckooHands.json, CuckooBird.json) now
  ship next to the other skin assets in the deploy and the Thunderstore zip; a missing mod asset fails the build, and
  SkinAssetTests checks that every file a skin names is packaged.

## 0.8.10

- Pocket Watch MenuIdle goes round like a clock, as Horatio's own does: his clip is read from the rig and each arm
  follows it in its ticks and timing (his left arm, the viewer's right, from about 2 down through 3 to 4:30 o'clock;
  his right from about 7:30 up through 9 to 10; each then swinging back in one sweep, alternating), squeezed into the
  elevations the coat and gloves can take, with nearly straight arms. Frame 0 matches the loop's end. No head tilt.

## 0.8.9

- Pocket Watch MenuIdle ticks again: each arm's raise and fall now goes in second-hand steps (6 up, 6 down), each a
  quick snap of about 3 frames with a small overshoot and a hold; the arm waits at the top for two ticks. The chest
  gives a tiny tick on the same clock (no head tilt). Everything else as in 0.8.8: alternating near-straight arms up
  beside the watch, the same weights, frame 0 the same as the loop's end.

## 0.8.8

- Pocket Watch MenuIdle: back to Horatio's alternating clock-hand idle, with whole-arm motion. One nearly straight arm
  swings up from the shoulder until the hand is beside the watch (the arm about 130 degrees up from hanging), holds,
  and comes all the way back down to his side; then the other arm. The body leans a touch away from the raised arm.
  Frame 0 and the loop's end are the same pose. The 0.8.4 weights (cuff rings on the forearms, rigid gloves, smoothed
  shoulders, the chain on the body) carry the raise without a shoulder or armpit wedge; the rig has no clavicle bone.

## 0.8.7

- Pocket Watch MenuIdle: its own clip now, with the arms doing the moving. Both hands start up beside the watch, tick
  down in clock-hand steps to his sides (each arm swinging at the shoulder and unbending at the elbow, the left a
  moment behind the right), rest there with a breath, then tick back up beside the watch. The elbows stay at least
  6 cm below the shoulders, the wrists hardly turn, and frame 0 and the loop's end are the same pose.
- Pocket Watch Select: no head tilt any more (turning the head pulled the collar and shoulders along), only a small
  nod on the snap; the resting hand hangs beside the coat instead of on it, and the bow's hand stops in front of the
  lapel.
- Cuckoo Clock Select: the Schuhplattler is gone; now a simple Cuckoo bob (2 s). His thumbs stay in his belt, the
  bird pops out at once and bobs twice, and on each bob the whole house tips forward with a small knee dip, the head
  trailing the body; then a small proud nod as the bird goes back in.

## 0.8.6

- Cuckoo Clock's Schuhplattler, reworked:
  - The heel slap behind (his arm could not reach it and flailed out sideways) is now a shoe slap: the left boot comes
    up out to the side with the knee turned out, near belt height, and he leans over and slaps its outside with the
    left hand.
  - It moves less like a robot: the pose keys run through a Catmull-Rom spline (easing and a little overshoot), each
    slap has a wind-up before and a rebound after, the hips and torso lead while the left arm follows 2 frames later,
    the right 3 and the head 4, the body bounces on the beat, the hips sway and the head tilts with the beats.
  - The hands ride the bounce and stay below the house's carved bottom, so the claps no longer clip into it.
  - 2.37 s; the bird pops out on the stomp at 2.1 s. The belt pose of his MenuIdle sits 5 cm further off the hips.
- Pocket Watch MenuIdle: the loop starts and ends with both hands up beside the watch, like Horatio's clock-hand idle,
  by bending the elbows (the upper arms stay at least 4.7 cm below the shoulders); frame 0 and the loop's end match
  (tools/blender/skins/menuidle_handup.py).
- Pocket Watch Select: the presenting hand stays beside the watch, at least 4.5 cm from its rim in every frame (it
  went into the rim before), and the head tilts away from it.
- tools/clip_check.py: how close each glove comes to the head and to the body and legs, every frame of every clip,
  signed (negative = under the surface).

## 0.8.5

- Pocket Watch: its own Select. He presents his watch face, the right hand coming up palm-up beside it, while the
  dial's hands put on a show: they spin forward three-odd turns, speeding up, then snap back onto 12 with a small
  overshoot (ClockHandsMotion.Show); the head bobs with the spin and nods on the snap, then a short gentleman's bow
  with the hand to the chest and the other arm swept out low. The hands tick on from 12:00 afterwards.
- Cuckoo Clock: the Select is now a quick Schuhplattler on a bouncy beat (2.3 s): both hands slap the thighs, a clap,
  the left knee comes up high and the left hand slaps it, the same on the right, the left heel kicks up behind and
  the left hand reaches back to it, then a hop and a stomp with a clap, when the bird pops out and calls. His arms
  are short, so each hand slaps the knee or heel on its own side, never across the body.

## 0.8.4

- Pocket Watch: the gold cuff rings ride wholly on the forearms. The first rig had put each ring's inner rim, which
  lies against the coat, on the body, so a raised arm pulled the cuff out into a long gold stripe along the sleeve.
  The watch chain over the right shoulder stays on the body, and the weights round each shoulder are smoothed, so
  no gold shard opens there either (tools/blender/skins/weight_cleanup.py rules `cuff` and `shoulder`).
- Cuckoo Clock: a bigger, snappier bird dance on Select: beaks snapping at chest height, fists at the armpits flung
  out to the sides on each wing flap, a deeper knee bend with a wider hip wiggle, and a dip, clap and hop at the end.
  The elbows stay at least 2.6 cm below the shoulders.

## 0.8.3

- Select screen, per skin:
  - **Candle Clock**: its own MenuIdle and Select. The monk holds both mitts cupped in front of him under the candle's
    dish, breathes slowly, sways a little and makes a small bow once per loop; picking him plays a quick monk's bow
    and the flame flares.
  - **Cuckoo Clock**: its own MenuIdle and Select. The woodcarver stands with his thumbs in his belt and sways like a
    pendulum; once per loop the bird peeks out of its door while he gives a small wing-flap of the elbows. Picking him
    plays a short bird dance (beaks, wings, knees and hips, a clap with a hop) while the bird comes out and calls for
    the whole dance.
  - **Pocket Watch**: Horatio's clock-hand MenuIdle and Select stay, with the elbows now at least 9 cm below the
    shoulders in every frame (was 3 cm on the high swings), so the gloves and sleeves no longer stretch.
- Weights of all three skins (tools/blender/skins/weight_cleanup.py): each glove is rigid on its hand bone (no more
  finger and cuff spikes), the upper arm only keeps a narrow tube round its bone (no armpit bulge of the habit or
  coat side), and the Cuckoo's green vest never follows the arms. The Candle's wide sleeve hem is wholly sleeve.
- Candle flame: bigger (about a quarter of the candle's height) and wider, so it reads at in-game size; the Last Grain
  flare grows it 1.4x (was 1.8x on a smaller flame).
- Tools: tools/stretch_check.py skins every frame of every clip like the game and reports stretched edges;
  tools/blender/skins/anim_kit.py poses the rig from targets (two-bone IK) for the new clips; build_menu.sh runs the
  clean-up, the clips and the export per skin.

## 0.8.2

- Select screen: the three skins no longer stretch a sleeve and the coat or vest panel beside it into a wedge. Their
  MenuIdle and Select clips (own copies in each skin's .hga; Horatio's own clips are unchanged) keep the clock-hand
  arm swing but hold the elbows below shoulder height; the forearms keep most of their raise, so the hands still go
  up like clock hands. tools/blender/skins/menuidle_lower.py, run on the rigged blend before export_hga.py.

## 0.8.1

- Two more Horatio skins from Stefan's Meshy models, built like the Pocket Watch (own skin resource, gameplay prefab and
  menu model each, Horatio's rig and clips fitted to the new proportions, modded ids kept out of the game's save):
  - **Candle Clock** (SkinId 1002): a monk scribe (hooded habit, rope belt, scrolls and quill, a brass bell) with a cream
    wax candle for a head, red hour rings and a gold holder dish. 6,200 triangles. A flame burns on the wick: three
    crossed outer cards and three inner ones drawn with the game's own MagicGlow shader (like the Last Grain dial; a
    plain fallback until the game has loaded it), a warm orange core in a gold flame, flickering and swaying, with a
    few rising embers. On Last Grain it flares bigger and gold for as long as the slow lasts. The drips were shifted
    from blood red towards crimson-orange wax (the hour rings stay red; tools/blender/skins/candle_drips.py).
  - **Cuckoo Clock** (SkinId 1003): a Black Forest woodcarver (green embroidered vest, lederhosen, puffy shirt, wool
    socks, pinecone weights, tool pouch) with a carved cuckoo house for a head. 6,800 triangles. The small dial has
    its own ticking hands (the Pocket Watch's system, scaled to the dial). A chunky painted cuckoo hides in the house and
    slides out of the door, calls (three bobs) and slides back on Last Grain and on level-up (when the level-up
    banner over the player turns on).
  - Config `Model.CandleSkin` / `Model.CuckooSkin` (default on), like `PocketWatchSkin`.
  - Pipeline: tools/blender/skins (generic rig fit from a json of landmarks). Review renders in
    `Documents/SpellBrigadeRefs/meshy/skins/<candle|cuckoo>/review`.

## 0.8.0

- Horatio's second skin, **Pocket Watch** (SkinId 1001), from Stefan's Meshy model: a gold pocket watch for a head
  (blank cream face, hour dots, hole eyes, an "o" mouth, a navy case behind it, a chain from the crown down the chest),
  navy coat with cape tails, cream waistcoat, brown gloves and boots. Pick it in the outfit selector like any skin; it
  has its own gameplay prefab and menu model, and shows Horatio's portraits for now.
  - Model: decimated from ~1.15M to 6,200 triangles with the watch face, chain and fingers protected, base colour baked
    to a new 2048 map, scaled to Horatio's height (tools/blender/skin_pocket_watch/, steps pw_1..pw_4).
  - Animation: Horatio's own 20-bone rig and his five clips (Idle, Run, Flip, MenuIdle, Select), refitted to the shorter
    body (skeleton and location keys x0.83), the head bone at the watch's centre, the arms moved to the wider shoulders
    and the mesh's forward-reaching arms turned onto Horatio's arm direction. The watch, its case and the chain's top
    are rigid on the head; the arms are weighted only inside a tube round each arm with a narrow band at the shoulder;
    the gold cuffs (fused to the coat in the Meshy model) stay with the arm.
  - Clock hands: two chunky matte-gold hands (#F0B030, orange-brown shadow edge, gold centre cap) on the face, children
    of the head bone. The minute hand ticks once a second (6 degrees, small overshoot), the hour hand creeps along; when
    Last Grain opens both spin backwards two turns in 0.6 s, stand still while the slow lasts, then tick on
    (Core/ClockHandsMotion).
  - Saves: the modded skin id stays out of the game's save like the character id; the choice is kept in the mod's
    save.json (SelectedSkin) and restored, back to the Sandglass if the skin is switched off.
  - Config `Model.PocketWatchSkin` (default on): off = only the Sandglass. Everyone in a co-op lobby needs the same
    setting (the skin adds a second network prefab).
  - Review renders (runtime skinning path, back faces culled): `Documents/SpellBrigadeRefs/meshy/skins/pocket-watch/review`.

## 0.7.14

- Stefan's own icons (made in ChatGPT, sources in art/chatgpt_icons, framed like the vanilla sprites by
  tools/make_chatgpt_icons.py):
  - Horatio's head sticker (miniIcon, next to TRAITS and as the title icon): the neutral hourglass face, 173x243 like
    the vanilla stickers;
  - two of his eight emotes: the laugh (slot 1) and the delighted one (slot 7); the other six stay Eugenie's for now;
  - Borrowed Time's spell icon in the game's disc-and-ring style, one per element (Default, Fire, Ice, Lightning,
    Acid, Dark; ring colours matched to the vanilla element icons). The select screen shows the new default icon; the
    in-run HUD and store icons still come from the host spell until the Borrowed Time code uses Game/SpellIcons.
  (0.7.12 and 0.7.13 are the Borrowed Time thread's.)

## 0.7.11

- Shoulders, the middle ground (Stefan on 0.7.9: "the arms are detached and he has holes in the armpits"): back to
  the 0.6.3 surface, all connected, no cuts and no lids, so the sleeves are attached again and nothing can open. Only
  the weights changed: the coat has no arm weight away from the shoulder, so the long side panels no longer stretch
  from the waist to the cuff (0.6.3's bat wing); between sleeve and coat the armpit is a smooth band that stretches
  with the arm, high up only. Points on the same spot share one weight set, so no seam opens. Checked through the
  runtime path with back faces culled at 4 and 2 skin bones (docs/concepts/anim/shoulder_band_0711). Only
  HourglassMage_own.hgm changed. (0.7.10 is left for the Borrowed Time thread.)

## 0.7.9

- No more "bat wing": with an arm raised, the coat's side panel no longer stretches from the waist to the cuff. Arms
  and coat are separate, closed shells now: every patch of the model belongs wholly to an arm or to the body, no coat
  vertex carries any arm weight (and no sleeve vertex any body weight), and the openings this leaves are closed with
  lids: an end cap in the sleeve, a lid in the coat's purple in the armhole. Long coat panels and shoulder trim that
  had arm weight stay with the coat. Checked through the runtime skinning path with back faces culled at 4 and 2 skin
  bones: no bridging triangles, no coat triangle stretched beyond 1.5x in the clock poses, open edges unchanged at 20
  (docs/concepts/anim/shoulder_split_079). Only HourglassMage_own.hgm changed.

## 0.7.8

- Borrowed Time now looks like the game's other attacks (Stefan: the cog and clock were too glowy). Every vanilla
  projectile has a solid, painted core with glow only as extras, so:
  - The cogwheel bolt is painted with the Sawblade's own material (SawBlade_mesh_Default: opaque, lit, painted gold),
    cloned at runtime, with the texture's gold bar laid over the gear (Shapes.GearUv). No glow body or halo; the game's
    trail stays. A plain gold stands in until the material is loaded.
  - The clock above clocked enemies: the time is the game's radial progress ring (Bell's ProgressCircle texture, in
    cream), full at the pin and empty at the burst; inside it a solid cream face with a dark edge, 12 ticks, a dark hand
    turning to 12, and the bank as a solid pie (gold, orange above 60 %, red when the burst will kill). No glow.
- Nothing of the game is shipped: materials and textures are found in memory and cloned.

## 0.7.7

- No more see-through gap under the glass's base ring in the character-select twirl: a closed neck plug in the scarf's
  purple runs from inside the chest up into the base plate, and in the Select clip the glass's 7 cm lift is carried by
  the Neck bone (which holds the plug's top) instead of the Head. The gameplay Flip is unchanged: there the glass lifts
  off on purpose. Built on the 0.6.3 mesh (tools/blender/add_neck_plug.py); checked through the runtime path with back
  faces culled, at 4 and 2 skin bones, open edges unchanged at 0.6.3's 20 (docs/concepts/anim/neck_plug_077).

## 0.7.6

- Debug screenshots (only with Debug.Hotkey on): Ctrl+F12 saves one any time (menu, select screen, run), and Ctrl+G
  (Last Grain) saves two, 0.6 s and 3 s into the bubble. Files go to BepInEx/HourglassCaptures; the log line names
  the file and the skin-weight quality the game draws with. If the game build lacks Unity's screen capture, the
  cameras are rendered and read back instead (without overlay UI).
- Tools: tools/blender/runtime_preview.py renders the EXPORTED .hgm + .hga through the runtime's skinning maths with
  back faces culled (as the game draws), and prints the mesh's topology; tools/blender/runtime_compare.py compares
  that per vertex with Blender's own deformation. They showed why 0.7.1/0.7.2 broke in game (see docs/concepts/anim).

## 0.7.5

- Last Grain lasts 50 % longer: LastGrain.Duration defaults to 6 s (was 4). A config still on the old default of 4 s
  is moved to 6 s at start (logged once); a hand-picked duration stays. The dial's timeline already follows the
  duration (unfold in the first 0.4 s, steady hands and backward sand in the middle, the racing hands and outro in
  the last second), and the trait text shows the configured seconds.

## 0.7.4

- Safety revert of the model: the own-rig mesh and animations (assets/HourglassMage_own.hgm, HourglassMage.hga) are
  back to their 0.6.3 versions. The 0.7.1/0.7.2 "puppet shoulders" mesh looked clean in the Blender review but showed
  shards, gaps at the shoulders and loose shoulder balls in the game (Stefan's screenshot); it is being re-checked
  against the exported files before it comes back. All code stays: the 7.8 m dial with config migration, the
  palettes, Borrowed Time, and the head spring capped at 4 degrees.

## 0.7.3

- Borrowed Time's bolt is a spinning cogwheel (8 teeth, 0.6 m, new setting BorrowedTime.Visual BoltSize). 0.7.0 drew
  the cog with the Orb's glow at 1.2 m, so it still looked like the Orb. Now every Orb visual on Horatio's bolts
  (meshes, particles, VFX graphs; the trail stays) is hidden, also after the projectile's own setup and on pooled reuse.
- The cog and the clock above clocked enemies are drawn in the game's own spell materials, cloned at runtime: Knelly's
  Bell armour glow (MagicGlow, see-through yellow) and the Orb's additive halo under the cog. Nothing of the game is
  shipped; if a material isn't loaded yet, a plainer fallback is used.
- The clock (Stefan's pick, "ring = time, pie = damage"): a translucent face with 12 ticks (big at 12/3/6/9) and a
  glowing rim; the bank as a pie from 12 (bank / the enemy's current health), gold, orange above 60 %, red when the
  burst will kill; a cream time ring outside the rim, full at the pin and empty at the burst; one hand turning to 12.
- Fix: the burst's damage info uses the player's own stats object (GameplayPlayerIdentity.Stats) instead of building
  an IPlayerStats wrapper from a pointer (refcheck flagged it).
- Check render vs the vanilla Orb and Bell armour: docs/concepts/borrowed-time/style_check.png.

## 0.7.2

- Fix (0.7.1 was never installed): shards at the shoulders. 0.7.1 split the coat from the sleeves per patch by where
  each patch's middle sat, so flat coat panels under the armpits and long trim slivers rode with the raised arms and
  stuck out. Now a patch rides with the arm only if it carries the arm's weight, lies on the sleeve tube (within
  14 cm of the arm on average) and runs down the arm; trim and panels outside the shoulder joint stay on the coat and
  are tucked into the shoulder ball, and the sleeve top is rounded into the ball. The chest and its trim are untouched.
- New automatic shape checks: silhouettes of every frame from the front and the select camera, flagging any sliver
  under 3 px wide that runs over 6 px (0 in MenuIdle, Idle, Run and Flip; one 7 px edge in one Select frame), and
  faces whose normals flip against the rest pose (0 in MenuIdle, 2 in Idle; the rest are at the knees, ankles and
  the back coat flap in the run, not at the arms).
- The Last Grain dial is 30 % bigger: LastGrain.Radius 6 -> 7.8 m. The slowed area is the same radius, so it grows
  with it. Configs still on the old default (6) are moved to 7.8 at start (logged); a hand-picked radius stays.
- Review: docs/concepts/anim/v072/ and docs/concepts/last-grain/radius_0.7.2/.

## 0.7.1

- Puppet shoulders: the arms no longer drag the coat. Each sleeve is its own piece (the seam between sleeve and coat
  is split, the sleeves sit only on the arm bones, the coat, collar and scarf carry no arm weight at all), a ball of
  coat sits in each shoulder so a raised arm shows coat rather than a hole, and the shoulder trim that the sleeve used
  to cover is tucked into it. Measured over every frame of every clip: torso, robe, collar and scarf vertices moved by
  the arms 0.0 cm.
- The hourglass stays seated: outside the twirl it never lifts and only rocks a little about the underside of its
  base (idle and run rocking halved), and the head spring leans it about the same point, at most 4 degrees
  (Model.HeadSpringMaxTilt). Base lift off the body: 0.0 cm in the menu, at most 0.5 cm idle, 1.2 cm running.
- Builds now compile against the test profile's interop (it matches the current game; the Default profile's is older).
- Review: docs/concepts/anim/v071/.

## 0.7.0

- Horatio starts every run with his own spell, **Borrowed Time** (step 1 of the spec): spinning cogwheel bolts pin a
  yellow clock timer on enemies; for 3 s the clock banks 40 % of all damage the enemy takes (any player, any source,
  never its own bursts), then bursts at 12: the whole bank to that enemy, half to enemies within 2.5 m. Crits and
  element work like any spell hit; the bank is capped at 5x the enemy's max health. Built on the game's Orb spell in
  Horatio's hands (no new spell type); every number is in the config under [BorrowedTime].
- Character select shows Borrowed Time as Horatio's signature spell (own name, text and icon); in a run Orb reads
  "Borrowed Time" while you play Horatio.
- Debug: BorrowedTime.DebugHotkey, Ctrl+B pins clocks on the 6 nearest enemies (host).
- Step 1 limits: clocks and bursts are drawn on the host only; the in-run spell icon is still Orb's; Last Grain does
  not freeze clocks yet. Check renders: docs/concepts/borrowed-time/.

## 0.6.3

- The Last Grain dial is "Sunlit gold" (option A, Stefan's pick from docs/concepts/last-grain/options_v2): a warm gold
  face and rim, white-gold numerals and hands, gold glints and sand, with the glow kept as low as the game's own ground
  spells (measured against the Sun Mage's Solarflare: no bloom blow-out; the old violet dial was about 40 % stronger
  and blew out to white). The slowed-enemy effect follows the same colours.
- New setting Visual.DialPalette: SunlitGold (default), AmberSand, FrozenTime, Minimal, SandVortex or Classic (the
  0.5-0.6.2 violet look). Switching is only a palette swap (Core/DialPalette.cs).
- Check render: docs/concepts/last-grain/sunlit_gold_0.6.3/.

## 0.6.2

- Arms that move like the game's own wizards (measured from Eugenie's, Knelly's and a coat-wearing wizard's clips):
  held away from the robe with bent elbows in the idle, a wider run swing in phase with the opposite leg with the
  forearm a frame late, hands on hips outside the robe in the select screen. Every arm pose goes through one solver:
  swing-only shoulders, a one-way elbow (0-140 degrees, never backwards), the mitt following the forearm.
- Cloth no longer warps with the arms: 310 robe and back-cape vertices were weighted to the arms (up to 35 cm away)
  and 932 coat vertices to the thighs; the upper arm now fades in past the shoulder joint, and the cloth weights are
  smoothed across the model's loose parts.
- The hourglass's gold base plate turns and lifts with the glass in the twirl (it was on the neck bone and stayed
  behind, so the glass span without its base).
- Select screen: the right arm's 6 o'clock and the left arm's overshoot at 6 no longer swing across the body.
- Review material and per-frame checks: docs/concepts/anim/v062/ (tools/blender/arm_check.py).

## 0.6.1

- Fix: Ctrl+G (Debug.Hotkey) did nothing while Last Grain was recharging, so after the first bubble it seemed dead
  for 45 s. The hotkey now opens the bubble whatever the cooldown or health (pressing it again while open starts it
  over) and logs "Debug hotkey pressed -> Last Grain".
- Fix: the VFX bundle dial was never used in a run. Unity freed the bundle's prefabs at the first scene change
  (UnloadUnusedAssets doesn't see the mod's reference), so the dial silently fell back to the code-built one. The
  prefabs are now kept (DontUnloadUnusedAsset) and the bundle reloads itself if they vanish anyway.

## 0.6.0

- The Last Grain dial and the slowed-enemy effect come from the mod's own Unity AssetBundle (assets/HourglassVfx.bundle,
  built from unity/HourglassVfx with Unity 6000.0.74f1 / URP 17.0.4, the game's versions). Its prefabs carry real
  particle systems with curves, gradients, flipbooks and prewarm: gold twinkles riding the rim, glowing sand orbiting
  backwards inside the dial, a burst of grains as it unfolds, a ring of glints when it locks in, the sand sucked back
  into the centre in the last second; on slowed enemies, sand drifting down, frozen grains hovering and a tiny clock
  face at their feet.
- The bundle's materials use a stand-in for the game's "Shader Graphs/MagicGlow" with the same name and properties;
  at runtime each one is rebuilt from the game's own MagicGlow material (with its noise textures), so it looks like
  the game's magic circles. The bundle is loaded with LoadFromFileAsync / LoadAssetAsync (the synchronous calls are
  stripped from this game build).
- Fallback chain: bundle dial, else the 0.5.0 game-shader dial built in code, else the 0.4.1 painted dial. The log
  says which ("Last Grain dial: VFX bundle path ..."). New setting Visual.UseVfxBundle (on).
- Everything in the bundle is the mod's own art (tools/make_vfx_textures.py); the preview in
  docs/concepts/last-grain/bundle_preview.gif is rendered by Unity from the game's camera angle.

## 0.5.5

- Run: upright. The torso stays within 1-2 degrees of its idle stance (like Eugenie's Move, whose upper body does not
  lean into the run), chest up, the glass level over the pelvis; bounce, hip shift, counter-twist and arm swing kept.
- Last Grain flip is back as a twirl: crouch, the glass rises 7 cm (its foot stays hidden in the collar), spins a full
  turn about its own vertical axis with a coin-like wobble, drops back with a squash and bounce; small body hop.
  Every loose part of the glass is now 100 % on the glass bone (glass parts reaching below the collar top used to
  stretch into a cone).
- Select: the same twirl with a small hop; the clock arm ticks one hour and back.
- Menu idle: both arms go round the whole dial. The left arm ticks 12 -> 6, the right arm takes over at 6 and ticks
  6 -> 12, they meet at 12 and the left arm carries on; relays are smooth, ticks snap.
- Head spring: the velocity/acceleration tracking moved to Core/MotionTracker.cs; a unit test checks that a steady
  run brings the glass back upright (the lean comes only from acceleration).

## 0.5.4

- Fix: the glass and collar had about 35 % of every vertex weighted to the pelvis, so any turn of the glass sheared it.
  The glass is now on its own bone (pivot at its centre), the collar on the Neck.
- Menu idle: a ticking clock. The left arm is a straight, stiff clock hand: it ticks clockwise from 12 to 5 (2-frame
  snap, overshoot, settle; the body bobs and the glass jiggles on every tick), then winds up and rewinds to 12.
  (The left arm: on screen its sweep goes outward and never crosses the glass.)
- Select (picked / ready): a small crouch and hop; the clock arm ticks one hour on take-off and back on landing.
- Run: a real run cycle (contact, down, passing, up, flight): hips that shift, turn and roll, a counter-twisting chest,
  arms and mitts trailing a frame, the carrying foot locked to the ground, and a glass that trails the bob and sways
  late with the hips. Idle: a slow 3 s breath, weight settling onto one leg and back, the glass following late.
- Runtime: the glass leans and wobbles with Horatio's real movement (starting, stopping, turning) on a damped spring
  about the top of the collar (Core/HeadSpring.cs). Settings: Model.HeadSpring, HeadSpringStiffness,
  HeadSpringDamping, HeadSpringGain, HeadSpringMaxTilt.
- The Last Grain flip of the glass is off for now (being redone); the select reaction has no flip either.
- Review material: docs/concepts/anim/ (GIFs, every-frame contact sheets, 128 px strips, arc plots).

## 0.5.3

- The wizard has a name: **Horatio**, *Keeper of the Last Grain* (picked by Stefan). The character-select name,
  description and READMEs use it; the mod and package stay "Hourglass Mage".

## 0.5.2

- Character select: the Hourglass Mage has its own pose. The game's menu models play the gameplay Idle (there is no
  per-wizard select animation; only music skins get a "Music" dance), so on a menu model the mod plays MenuIdle
  instead: left mitt on the hip, right mitt tapping the glass, glass tilted, slow bob (40 frames, loop). When the
  preview or a lobby seat switches to the Hourglass Mage, or that player turns ready, it plays Select: crouch, hop
  and a full spin of the glass (24 frames). Keyed in tools/blender/build_rig_v6.py. Preview: docs/concepts/menu_pose.gif.

## 0.5.1

- Fix: the own skeleton (rig v6) never ran in 0.3.0-0.5.0. `GetComponentInParent<Animator>(true)` throws a
  VerificationException in this game's IL2CPP interop, so the model fell back to Eugenie's skeleton (the log said
  "own rig failed ... using Eugenie's skeleton instead"). The Animator above the body and our animator below the
  player (for the Flip) are now found by walking the transforms by hand (Core/TreeWalk.cs, unit-tested). The trait
  row's GetComponentInChildren<T> fallback uses the non-generic overload for the same reason.

## 0.5.0

- The clock dial is drawn the way the game draws its magic circles: the game's own MagicGlow shader graph (found in
  memory at runtime and cloned from one of its rune/edge materials, so its noise animation comes along), white brush
  masks tinted with HDR violet and gold, and the game's soft circle textures for the ground glow and the rim. The
  ticks, numerals (brush strokes like the game's runes), hands and gear are the mod's own masks
  (tools/make_dial_masks.py); nothing of the game is shipped.
- Falls back to the 0.4.x painted dial if the game's shader isn't found; the log says which path rendered
  ("Last Grain dial: game shader path" / "fallback painted dial") and what was found ("Game VFX found: ...").
- New setting Visual.DialStyle (Game / Painted). Dial timing moved to Core/DialTiming.cs with unit tests.

## 0.4.1

- Fix: the sand on slowed enemies (and the dial's rim sparkles) didn't show. The particles borrowed the game's
  'sparks' material, whose effect shader renders nothing on particle systems built by a mod. They now use the mod's
  own soft grain (assets/Grain.png) and are 2-3 times bigger. The log reports, a second after the first enemy is
  slowed, how many enemies carry the effect and how many particles it has.

## 0.4.0

- Last Grain looks like a clock dial (design 1 of the concepts in docs/concepts/last-grain): a painted violet face
  with gold ticks, gold Roman numerals that appear one by one clockwise as it unfolds, an hour and a minute hand
  sweeping backwards at different speeds with a fading violet smear, a gold gear on the pivot and a softly pulsing
  rim with the odd gold sparkle. It unfolds over 0.4 s with a tick pulse; in the last second the hands race and the
  face fades and shrinks. Replaces the ring, sigil and dome. Textures: tools/make_clock_textures.py.
- Slowed enemies also get golden sand grains frozen in the air above them.
- New setting Visual.FaceOpacity (0.7) for the dial's face; Visual.BubbleIntensity now scales the whole dial.

## 0.3.1

- Select screen: the portrait, locked portrait, in-run portrait and TRAITS icon now come from Stefan's painted
  portrait (art/portrait_source_chatgpt.png), cropped to the sizes of the game's own sprites by
  tools/make_portraits_from_art.py (the Blender-rendered versions came from tools/make_portraits.py).

## 0.3.0

- Own skeleton (rig v6): 20 bones fitted to the hourglass: Root, Pelvis, Spine, Chest, Neck (the collar ring), Head
  (the glass, turning on its waist), arms and legs, and two coat flaps. Built by tools/blender/build_rig_v6.py.
- Own animations in the game's chunky style: Idle (1.0 s, breathing bob, gentle glass tilt, swaying mitts), Run
  (0.533 s, bouncy hop-run leaning forward, arms pumping, coat flapping, the glass upright with the body) and Flip
  (0.7 s, the glass turns a full circle on its waist when Last Grain opens, on every player's screen).
- Shorter arms: sleeves and mitts are pulled 20 % towards the shoulders and hang closer to the body.
- Eugenie's skeleton and Animator stay on the character, hidden, as the source of the movement state, the speed
  (freeze, tiny mode) and the footstep sounds; the Run follows her Move clock so the footsteps line up.
- New setting Model.Rig: Own (default) or Eugenie (the 0.2.0 model on her skeleton) as a fallback.

## 0.2.0

- Model: the arms are fitted to Eugenie's arm bones. The sleeves were about 1.8 times as long as her upper arm and the
  mitts hung 25 cm past her wrist, so in her run animation the arms swung wide and looked far too long. They now bend
  at her elbows and wrists (tools/blender/fit_arms.py; rig v5).
- Last Grain only opens on a hit: when it comes off cooldown while you are still low, it waits for the next hit that
  leaves you below the threshold.
- Stronger slow: enemies inside move, shoot and fire projectiles at 30 % speed (SlowFactor 0.7, was 0.6). Bosses and
  some elites resist part of it through the game's own slow resistance.
- Enemies being slowed get violet and gold sand around them, on every player's screen.
- New bubble look: a glowing clock ring on the ground, a turning hourglass sigil, a soft dome with a bright rim, falling
  golden sand and rising violet motes; it pops in and fades out.
- Character select: own portraits (normal and locked), in-run portrait and TRAITS icon, rendered from the model, and
  a "Last Grain" row under TRAITS with its numbers.
- The display name is one constant (Texts.Name), so it can be renamed in one place.
- Config: Visual.BubbleOpacity is replaced by Visual.BubbleIntensity; Visual.TintMenuIcon is gone (own portraits now);
  new Visual.SlowedEnemyEffect.

## 0.1.0

- First version: the Hourglass Mage (CharacterId 1000, one skin) with its own model, in character select, the menu
  previews, the lobby seats and in runs. Stats, spells and emotes are Eugenie's.
- Perk Last Grain: below 30 % health a violet bubble opens for 4 s and slows enemies, their shooting and their
  projectiles inside to 40 %; 45 s cooldown; HUD marker on the health bar. All configurable.
- Save-safe: the game's save never contains the modded character; its selection and rank live in
  BepInEx/config/SpellBrigadeHourglassMage/save.json.
