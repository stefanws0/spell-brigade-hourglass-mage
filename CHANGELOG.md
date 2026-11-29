# Changelog

## Unreleased (animation redo, in review: not deployed)

- Fix: the glass and collar had about 35 % of every vertex weighted to the pelvis, so any turn of the glass sheared it
  and left the bottom cap behind (the "detaching" flip). The glass is now rigid on its own bone, pivoting at its centre.
- Flip / select reaction: anticipation crouch with the glass squashing into the collar, then it pops 27 cm straight
  up out of the collar (clear of collar and shoulders in every frame, checked per frame), turns a full circle in the
  screen plane about its own centre in the air (12 frames, ease in-out), drops back in with a squash and bounce while
  the body lands from its hop (a full turn: the gold cap with the face sits on the bottom bulb).
- The clock arm is straight and stiff: elbow locked, the mitt in line with the arm as the tip of the hand.
- Menu idle: a ticking clock. The left arm is the clock hand: it ticks clockwise from 12 to 5 with a 2-frame snap,
  overshoot and settle, the body bobs and the glass jiggles on every tick, then it winds up and rewinds to 12.
  (The left arm, not the right: on screen its sweep goes outward and never crosses the glass.)
- Run: a real run cycle (contact, down, passing, up, flight) with hips that shift, turn and roll, a counter-twisting
  chest, arms and mitts trailing a frame, the carrying foot locked to the ground and a glass that trails the bob and
  sways late with the hips. Idle: a slow 3 s breath, weight settling onto one leg and back, the glass following late.
- Runtime: the glass leans and wobbles with Horatio's real movement (starting, stopping, turning) on a damped spring
  about the top of the collar (Core/HeadSpring.cs, unit-tested). Settings: Model.HeadSpring, HeadSpringStiffness,
  HeadSpringDamping, HeadSpringGain, HeadSpringMaxTilt.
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
