# Hourglass Mage

A mod for The Spell Brigade that adds a new playable wizard: the **Hourglass Mage**, *Keeper of the Last Grain*.

![icon](thunderstore/icon.png)

- An 18th character in the character-select grid, with its own 3D model (an hourglass for a head), in the menu
  preview, the lobby seats and in runs.
- It plays like Eugenie: her stats, emotes, starting spell (21) and prestige spell (16). The portrait is Eugenie's,
  tinted violet, until it gets its own.
- Perk **Last Grain**: when your health drops below 30 %, a violet bubble opens around you for 4 seconds. Enemies
  inside move (and shoot) at 40 % speed, and so do their projectiles. Then it recharges for 45 seconds. A marker on
  your health bar shows where the threshold is and fills while it recharges, like Spud's Frenzy marker.
- Players are never slowed, and the game's speed (`Time.timeScale`) isn't touched.

Not on Thunderstore yet. Version 0.1.0 is untested in game.

## Co-op: every player needs this mod

The game only lets players into a lobby if their game data matches the host's (Netcode's `ForceSamePrefabs`). The
Hourglass Mage adds a new player object, so **everyone in a co-op lobby must have this mod**, at the same version.
Without it, joining fails.

How it works in co-op:

- The perk runs on every player's game from the replicated health. There are no extra network messages.
- The host slows the enemies, because enemy movement is decided by the host and sent to everyone.
- Each player slows their own copies of enemy projectiles, because those exist separately on every player's game.

## Settings

In `BepInEx/config/com.stefanws0.spellbrigadehourglassmage.cfg`, created on first launch:

| Section | Setting | Default | What it does |
|---|---|---|---|
| LastGrain | `HpThreshold` | 0.30 | health fraction below which the bubble opens |
| LastGrain | `Duration` | 4 | seconds the bubble stays open |
| LastGrain | `Cooldown` | 45 | seconds before it can open again |
| LastGrain | `Radius` | 6 | bubble radius in metres |
| LastGrain | `SlowFactor` | 0.6 | 0.6 = enemies at 40 % speed (the game's own slow-down, like quicksand) |
| LastGrain | `SlowProjectiles` | true | also slow enemy projectiles in the bubble |
| Visual | `BubbleOpacity` | 0.22 | how visible the violet bubble is |
| Visual | `ShowHudMarker` | true | the Last Grain marker on your health bar |
| Visual | `VertexColors` | None | try `White` or `Black` if the model looks too dark, flat or glowing (the wizard shader uses vertex colour as an effect mask) |
| Visual | `TintMenuIcon` | true | violet tint on the borrowed portrait |
| Debug | `Hotkey` | false | Ctrl+G opens your bubble right away (when it's ready) |

In co-op, the perk settings (`HpThreshold`, `Duration`, `Cooldown`, `Radius`, `SlowFactor`) should be the same for
every player. The host's values decide how enemies are slowed. Each player's own values decide the bubble they see
and their projectile slow.

## Your save

The game's save file never contains the Hourglass Mage. When the game saves, the mod writes Eugenie as your selected
character and keeps the Hourglass Mage's selection and rank in
`BepInEx/config/SpellBrigadeHourglassMage/save.json`. It puts them back when the save loads. Removing the mod leaves
a normal save.

## Logs

`BepInEx/SpellBrigadeHourglassMage.log`: what was added, the model and prefab checks, perk state changes, errors.
If the game crashes, the last `STEP` line shows what the mod was doing; the previous session's log is kept as
`SpellBrigadeHourglassMage.prev.log`.

## How it's built

- **Character:**
  - A copy of Eugenie's `CharacterResource` with `CharacterId 1000` and a copy of her first `CharacterSkinResource`
    with `SkinId 1000`.
  - Both are appended to the game's two repository lists, which the game loads from Resources.
- **Model:**
  - `assets/HourglassMage.hgm` is a small binary mesh exported from the rigged `.blend` by
    `tools/blender/export_hgm.py`. `assets/HourglassMage.png` is its 2048² colour map.
  - At runtime the mesh is built onto Eugenie's 58-bone skeleton: bones are matched by name and her bind poses are
    reused. The model was weighted to her rest pose; the bone positions match to about 2 cm.
  - The texture goes into a copy of her material (`_Color` and `_DarkColor`).
  - There are no AssetBundles and no game assets in this repository.
- **Gameplay prefab:**
  - An inactive copy of `GameplayPlayer_IllusionMage_Skin0` with the model swapped.
  - It gets its own `GlobalObjectIdHash` (FNV-1a of a fixed string, checked against the game's prefabs).
  - It is registered with `NetworkManager.AddNetworkPrefab` before the game starts or joins a lobby.
- **Patches:**
  - repository lookups
  - character-select button (fills the empty 18th grid cell) and menu models (all five preview visualizers)
  - `IsValidCharacter` / `IsValidSkin`
  - rank and skin entries before `SyncCharacter`
  - the music-layer label
  - save stripping and restoring
  - enemy projectile movement
- **Texts:** added to the game's `Localization_Strings` table, in English for every language.

## Building

Copy `GamePaths.props.user.example` to `GamePaths.props.user` and point it at your BepInEx folder (it defaults to
r2modman's Default profile). Then, with the game closed:

```bash
dotnet build src/SpellBrigadeHourglassMage -c Release -p:DeployToGame=true
# or into another profile:
dotnet build src/SpellBrigadeHourglassMage -c Release -p:DeployToGame=true -p:DeployDir="%APPDATA%\r2modmanPlus-local\TheSpellBrigade\profiles\test\BepInEx\plugins\SpellBrigadeHourglassMage"
```

The DLL needs `HourglassMage.hgm` and `HourglassMage.png` in the same folder; the deploy and package targets copy them.

- Tests: `dotnet test tests/SpellBrigadeHourglassMage.Tests`.
- Thunderstore zip: `dotnet build src/SpellBrigadeHourglassMage -c Release -t:Package`.
- Re-export the model after editing the `.blend`:
  `blender -b HourglassMage_rigged.blend -P tools/blender/export_hgm.py -- assets`.
  The tests check its winding, height and weights.

## My other mods

- [Crab Hitbox](https://github.com/stefanws0/Spell-brigade-crab-hitbox)
- [Dash](https://github.com/stefanws0/Spell-brigade-dash)
- [Health Bars](https://github.com/stefanws0/Spell-brigade-health-bars)
- [Lama Pen](https://github.com/stefanws0/Spell-brigade-lama-pen)
- [Minimap](https://github.com/stefanws0/Spell-Bridge-Minimap)
- [Mouse Ping](https://github.com/stefanws0/Spell-brigade-mouse-ping)
