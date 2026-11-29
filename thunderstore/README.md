# Hourglass Mage

A new playable wizard: the **Hourglass Mage**, *Keeper of the Last Grain*. It has its own 3D model and plays like
Eugenie (her stats, spells and emotes).

**Last Grain:** when your health drops below 30 %, a violet bubble opens around you for 4 seconds. Enemies and their
projectiles inside move at 40 % speed. It recharges in 45 seconds, and a marker on your health bar shows it.

**Every player in a co-op lobby needs this mod** (same version), or joining fails.

Your save stays clean: the game's save file never contains the Hourglass Mage. Its selection and rank are kept in
`BepInEx/config/SpellBrigadeHourglassMage/save.json`.

## Settings

In `BepInEx/config/com.stefanws0.spellbrigadehourglassmage.cfg`:

- `HpThreshold` (0.30), `Duration` (4 s), `Cooldown` (45 s), `Radius` (6 m), `SlowFactor` (0.6 = 40 % speed)
- `SlowProjectiles`, `BubbleOpacity`, `ShowHudMarker`
- `VertexColors`: try `White` or `Black` if the model looks wrong
- `Debug.Hotkey`: Ctrl+G opens your bubble right away

Source and bug reports: https://github.com/stefanws0/spell-brigade-hourglass-mage
