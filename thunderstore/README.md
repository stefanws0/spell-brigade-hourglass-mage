# Hourglass Mage

A new playable wizard: **Horatio**, *Keeper of the Last Grain*, the hourglass mage. It has its own 3D model, skeleton and animations, and plays like
Eugenie (her stats and emotes).

**Borrowed Time** (starting spell): cogwheel bolts pin a clock timer on enemies. For 3 seconds the clock banks 40 % of
all damage the enemy takes, from everyone, then bursts at 12 for the whole bank (half to enemies nearby).

**Last Grain:** when a hit drops you below 30 % health, a clock dial unfolds around you for 4 seconds, its hands
sweeping backwards.
Enemies inside move, shoot and fire projectiles at 30 % speed (bosses resist part of it). It recharges in 45 seconds,
then waits for the next hit; a marker on your health bar shows it.

**Every player in a co-op lobby needs this mod** (same version), or joining fails.

Your save stays clean: the game's save file never contains the Hourglass Mage. Its selection and rank are kept in
`BepInEx/config/SpellBrigadeHourglassMage/save.json`.

## Settings

In `BepInEx/config/com.stefanws0.spellbrigadehourglassmage.cfg`:

- `HpThreshold` (0.30), `Duration` (4 s), `Cooldown` (45 s), `Radius` (6 m), `SlowFactor` (0.7 = 30 % speed)
- `SlowProjectiles`, `BubbleIntensity`, `FaceOpacity`, `SlowedEnemyEffect`, `ShowHudMarker`
- `VertexColors`: try `White` or `Black` if the model looks wrong
- `Model.Rig`: `Eugenie` falls back to the 0.2.0 model on Eugenie's skeleton
- `Debug.Hotkey`: Ctrl+G opens your bubble right away

Source and bug reports: https://github.com/stefanws0/spell-brigade-hourglass-mage
