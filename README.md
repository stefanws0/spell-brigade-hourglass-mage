# Hourglass Mage

A mod for The Spell Brigade that adds a new playable wizard: **Horatio**, *Keeper of the Last Grain*, the hourglass mage.

![icon](thunderstore/icon.png)

- An 18th character in the character-select grid, with its own 3D model (an hourglass for a head), in the menu
  preview, the lobby seats and in runs.
- It has its own skeleton and animations: a bouncy hop-run leaning into the run, a breathing idle, and a flip of
  the hourglass head when Last Grain opens.
- It plays like Eugenie: her stats, emotes, starting spell (21) and prestige spell (16). It has its own portraits and
  TRAITS icon, rendered from the model.
- Perk **Last Grain** (shown under TRAITS): when a hit drops you below 30 % health, time stops ticking around you for
  4 seconds: a painted violet clock dial unfolds on the ground, its gold numerals appear one by one, and two gold
  hands sweep backwards trailing a violet smear (they race in the last second as it fades). Enemies inside move,
  shoot and fire projectiles 70 % slower, swirl with violet sand and have golden grains frozen in the air above them.
  Then it recharges for 45 seconds; after that it waits for the next hit. A marker on your health bar shows the
  threshold and fills while it recharges, like Spud's Frenzy marker.
- Players are never slowed, and the game's speed (`Time.timeScale`) isn't touched.

Not on Thunderstore yet.

The display name lives in one place, `Texts.Name` in `src/SpellBrigadeHourglassMage/Core/Texts.cs`.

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
| LastGrain | `SlowFactor` | 0.7 | 0.7 = enemies at 30 % speed (the game's own slow-down, like quicksand; see below) |
| LastGrain | `SlowProjectiles` | true | also slow enemy projectiles in the bubble |
| Visual | `BubbleIntensity` | 1 | how strongly the clock dial is drawn overall (0 = invisible) |
| Visual | `DialStyle` | Game | `Game`: drawn with the game's own magic-circle shader; `Painted`: the 0.4.x look (automatic fallback) |
| Visual | `FaceOpacity` | 0.7 | opacity of the dial's violet face; lower it if it hides ground hazards |
| Visual | `SlowedEnemyEffect` | true | violet sand around every enemy being slowed |
| Visual | `ShowHudMarker` | true | the Last Grain marker on your health bar |
| Visual | `VertexColors` | None | try `White` or `Black` if the model looks too dark, flat or glowing (the wizard shader uses vertex colour as an effect mask) |
| Model | `Rig` | Own | `Own`: its own skeleton and animations. `Eugenie`: the 0.2.0 fallback, the mesh on Eugenie's skeleton with her animations. Restart after changing |
| Debug | `Hotkey` | false | Ctrl+G opens your bubble right away (when it's ready) |

In co-op, the perk settings (`HpThreshold`, `Duration`, `Cooldown`, `Radius`, `SlowFactor`) should be the same for
every player. The host's values decide how enemies are slowed. Each player's own values decide the bubble they see
and their projectile slow.

### How strong the slow is

The mod hands the game a slow of `SlowFactor` (0.7). The game itself works out the final speed:
`speed = 1 - clamp((1 - resistance) * 0.7, 0, 0.99)`. It uses the strongest slow on the enemy; slows don't stack.

| Enemies | Resistance | Speed in the bubble |
|---|---|---|
| most enemies | 0 | 30 % |
| Hoarder, SneakyBug, ExplodingTick elite, TeethyWorm elite; Spitters' shooting | 0.5 | 65 % |
| Hydra, Squid, Toad (bosses) | 0.75 | 82.5 % |

Enemy projectiles have no resistance: they always move at 30 %.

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
- **Own rig (0.3.0):**
  - `tools/blender/build_rig_v6.py` builds the 20-bone skeleton, moves the weights onto it and keys the Idle, Run
    and Flip clips. `tools/blender/export_hga.py` bakes them at 30 fps into `assets/HourglassMage.hga` (bones, rest
    pose, bind poses, per-frame local transforms, already in Unity space). `assets/HourglassMage_own.hgm` is the mesh
    for that skeleton. `tools/blender/render_clips.py` renders check sheets.
  - In game the bones are built under the character's model, the mesh is skinned to them, and Eugenie's body is
    hidden. Her Animator keeps running unseen: `HourglassAnimator` reads IsMoving, SpeedMultiplier, the Animator
    speed and the phase of her Move state from it, crossfades Idle and Run (0.12 s) and plays Flip on top.
  - `Core/HgaFile.cs` parses and samples the clips; the unit tests check the bind poses, which way the skeleton
    faces, seamless loops, the hop timing and the flip.
- **Model:**
  - The `.blend` has the arms fitted to Eugenie's arm bones (`tools/blender/fit_arms.py`). The original sleeves were
    about 1.8 times as long as her upper arm and swung wide in her run animation.
  - Portraits and the TRAITS icon come from Stefan's painted `art/portrait_source_chatgpt.png`
    (`tools/make_portraits_from_art.py`); the dial's brush masks come from `tools/make_dial_masks.py` (drawn in game with the game's MagicGlow shader, found
    in memory) and the fallback dial's textures from `tools/make_clock_textures.py`;
    `tools/blender/render_clock_preview.py` + `tools/finish_clock_preview.py` render the preview in `docs/concepts/last-grain/`.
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

The DLL needs the files from `assets/` (`HourglassMage.hgm` and the PNGs) in the same folder; the deploy and package targets copy them.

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
