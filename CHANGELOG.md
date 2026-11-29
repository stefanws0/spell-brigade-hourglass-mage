# Changelog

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
