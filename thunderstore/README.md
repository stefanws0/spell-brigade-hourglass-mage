# Hourglass Mage

A new playable wizard: **Horatio**, *Keeper of the Last Grain*, the hourglass mage. It has its own 3D model, skeleton
and animations, and plays like Eugenie (her stats and emotes) with its own passive: +3 XP gain.

**Skins:** the Sandglass, plus the Pocket Watch (its hands rewind on Last Grain), the Candle Clock (its flame flares
on Last Grain) and the Cuckoo Clock (the bird pops out on Last Grain and on level-ups).

**Borrowed Time** (starting spell): Horatio throws cogwheel bolts. A bolt's hit sticks a cog in the enemy; the cog
records the damage it takes for a few seconds, then pops for a share of it (the bigger the cog, the bigger the pop).
A thrown cog also bounces on to 2 more enemies. Element infusions colour the cogs and carry the element's effect.

**Red upgrades for Borrowed Time** (one pick each unless noted):

- **Split** (the game's own, up to 3): every bolt splits in two when it ends; the children plant small cogs.
- **Burst** and **Aim at highest HP** (the game's own Orb variants).
- **Chain:** a popping cog fans out to 2 enemies nearby, up to 2 deep, each bounce hitting on arrival. It goes for the
  healthiest enemy without a cog and pops after 1 s.
- **Explosion:** a popping cog explodes and hits the enemies around it; the bigger the cog, the wider the blast.
- **Overkill:** a wounded enemy that dies early hands its cog to the nearest enemy, keeping what it recorded.
- **Haste:** each cast throws a cog at a teammate for +25 % cast speed (solo: each pop hastes you).

**Last Grain:** when a hit drops you below 30 % health, a clock dial unfolds around you for 6 seconds. Enemies
inside move, shoot and fire projectiles at 30 % speed (bosses resist part of it). It recharges in 45 seconds; a violet
marker on your health bar shows it.

**Last Grain's save:** once every 3 minutes, a hit that would kill you leaves you at 1 health instead, opens the
bubble at once (even while it recharges) and makes you immune for half a second. A gold marker at the left end of
your health bar shows when it is ready again. The one-hit curse still kills.

**Every player in a co-op lobby needs this mod** (same version), or joining fails. Co-op hasn't been tested with
real players yet.

Your save stays clean: the game's save file never contains the Hourglass Mage. Its selection and rank are kept in
`BepInEx/config/SpellBrigadeHourglassMage/save.json`.

## Settings

In `BepInEx/config/com.stefanws0.spellbrigadehourglassmage.cfg`:

- `LastGrain`: `HpThreshold` (0.30), `Duration` (6 s), `Cooldown` (45 s), `Radius` (7.8 m), `SlowFactor` (0.7 = 30 % speed),
  `CheatDeath` (on), `CheatDeathCooldown` (180 s), `CheatDeathImmunity` (0.5 s)
- `Visual`: `ShowHudMarker`, `BubbleIntensity`, `DialStyle`, `DialPalette`
- `BorrowedTime.*`: the spell and its red upgrades
- `Debug.Hotkey`: Ctrl+G opens your bubble right away; `BorrowedTime.DebugHotkey`: Ctrl+K wounds the 6 nearest enemies

Source and bug reports: https://github.com/stefanws0/spell-brigade-hourglass-mage
