# Changelog

## 0.9.33

- Self-test (for the Test Kit's all-mods rounds, which press no keys): two checks under Debug.VisualSelfTest.
  Projectile slow: while the Last Grain dial is open, the speed factor real enemy projectiles get inside the dial
  against outside it, normal and homing, logged as PASS / FAIL / SKIP (SKIP when none flew inside). Ctrl+1 banner:
  the hotkey's own call (Grant Overkill) must switch BannerGui on, and off about 3 s after the last message
  (SelfTestChecksTests).
- Merged the skins' 0.8.17 and 0.8.18 (3483c44, skins branch); their notes follow.

### 0.8.18 (skins branch)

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

### 0.8.17 (skins branch)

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

## 0.9.32

- Fix (Stefan: "check all elements that have a status"): none of the game's element effects on an enemy are
  networked, so the cogs' own hits (dealt on the host alone) showed their effects only on the host. Clients now see
  them too: Acid poison and weaken, Ice chill and freeze (applied to the client's copy; no damage), the Fire burn's look
  (not its damage ticks), the Dark corruption's look and hit flash (the client's copy never turns on other enemies; a
  corrupting kill was networked already), and the Lightning hit flash on each struck enemy (the bounce lines stay the
  host's). Combos use the same effects. The Elements mod's Earth bursts and Air lifts from the cogs' hits show on
  clients through that mod's look-only ElementsVisuals (Elements 0.6.47 or newer; at most one per enemy per 0.5 s).
- Perf (the friend's laptop should host; tonight's Perf Probe: 5.0 MB/s of game-side garbage from Hourglass, a 98 ms
  first-bolt hitch, searches of every loaded object): shader properties by cached id (each by-name call made a new
  game-side string, thousands a second over the cogs), no lists or delegates made per frame, the game's lists walked
  by index, the enemy lookup on clients rebuilt 4x a second instead of every frame, child lookups by name cached, one
  tinted spark material per colour instead of one per cog, the first bolt's materials and the sounds' events warmed up
  as the run starts, the statues and structures tracked as they appear (not searched for every second), and a search
  that finds nothing runs at most 3 times per scene instead of every 5-10 s for the whole run. Looks and behaviour are
  unchanged.

- Fix (a friend's log as a joined client: a NullReferenceException in FrenzyMarker.Awake and OnDestroy): the health-bar
  markers copy Spud's Frenzy marker. The copy now loses every game script while it is still inactive (only Unity's
  own UI and animator stay), so the copied FrenzyMarker can never wake; if one can't be removed, the marker is left
  out instead.
- Fix (the same log: ~370 pairs of "Particle Velocity curves must all be in the same mode" and the Orbital one per
  session): Last Grain's orbiting sand set only Y of its velocity and orbital velocity as a random range; X and Z are
  now the same mode (0..0), so the look is unchanged. Needs the VFX bundle rebuilt from the Unity project.
- Fix (Stefan as a joined client: "acid didn't trigger on chained cogs' mobs"): the cogs' own hits (small hits, pops,
  Chain arrivals) are dealt on the host alone, and the game's Acid effect is local to each machine, so a client never
  saw it on mobs only the cogs hit. The host now forwards each Acid poison and weaken of those hits; the client applies
  it to its copy (look only; health stays the host's). Cog sync protocol 3: host and clients need 0.9.32.
- Fix (same session: "sounded like it missed some sounds"): the game's crit sound for the cogs' own hits played only
  on the host (it sits inside the game's damage path). Clients now play the same game sound when the crit's damage
  number arrives.
- New (Stefan: "soft and rate-limited"): the stuck cogs' small hits have a sound again (HitSound, "buzzsaw impact";
  unused since 0.8.0). Quieter than the bolt (HitSoundVolume 0.5) and at most HitSoundsPerSecond (4) over all cogs, the
  one closest to the camera first. It plays on every machine: on the host from the hit, on clients from the synced
  tick. The log reports the rate played every 30 s.

## 0.9.31

- New (Stefan): **friendly-fire cogs.** With friendly fire on, a Borrowed Time bolt that hurts a teammate sticks a cog
  in them like in an enemy: it records (teammates' spell hits on them are ticks), deals its small hits, grows with
  Borrowed Time hits and pops for what an enemy's cog would. The damage is the game's own friendly-fire hit, dealt on
  the teammate's own game through their hitbox (the friendly-fire multiplier, armour and dodge apply). Only real
  friendly-fire damage plants one: with friendly fire off, or when the bolt heals teammates instead (the "heals
  instead" red), nothing changes. Never on Horatio himself. The reds (Chain, Explosion, Overkill, Haste) and the
  element tick effects stay enemy-only. Setting BorrowedTime.Wound.AllyCog (on).
- Co-op fixes (Stefan as the joining client: cogs lagged behind hits, a hit on a second enemy showed its cog over the
  first, Dark's ticks weren't visible):
  - Clients map a cog to the live enemy with that network id. A pooled enemy that is inactive or despawned keeps its
    old id in the game's enemy list and no longer wins over the enemy that has the id now; a cog whose enemy is gone
    on the client is dropped after 0.75 s.
  - A Stick plants the client's cog at once, instead of at the next state message.
  - Each recorded tick, size step and small hit is sent as a small event: the client's cog pulses and fills with it,
    and small hits (Dark's corruption ticks among them) throw a few sparks in the element's colour.
  - Less network traffic (Stefan's co-op ran on an Epic relay): the full cog state went to every client 10 times a
    second, reliably. Now plants, pops and flights go reliably the frame they happen, ticks go unreliably (batched,
    at most 10 a second), and the full state only goes when something changed that no event said (at most 5 a
    second), as a keep-alive every 1.5 s, or not at all without cogs. Simulated fight (~16 cogs at a time): about
    5,400 bytes/s per client before, 820 after. Setting Net.CogSyncMode (Delta; Legacy = the old way).
  - Damage numbers for clients (Stefan hosting: the joining player missed numbers): the game shows on each machine
    only the hits that machine simulates, and the cogs' hits (small hits, pops, Chain arrivals, Explosion, Lightning
    ricochets, element procs) happen on the host alone. The host now sends each number it shows for such a hit and the
    client shows it through the game's own popup on its copy of the enemy. Setting Net.ClientDamageNumbers (Mod; All
    also sends the bolts' hits, which clients may then see twice; Off).
  - The cog sync's protocol is now 2: every player in a lobby needs 0.9.31.
- Performance (from the performance branch): the enemy-projectile patches go on only the first time an Hourglass
  Mage is in a mission; the test-hotkey banner is its own component, on only while a message shows (no GUI pass every
  frame); the per-wound log line is throttled (the first ten, the rest with VerboseLog); statues and structures are
  looked up in turns; Last Grain's tick no longer allocates every frame.

## 0.9.30

- Store page only: the description now names the four skins and the +3 XP gain passive. Nothing changed in the mod itself.

## 0.9.29

- New (Stefan): **Last Grain's save.** Once every 180 s, a hit that would take Horatio to 0 health leaves him at 1,
  opens the bubble at once (even while Last Grain recharges), grants 0.5 s of immunity (the game's own invulnerability
  plus a block in the hook) and plays a crack sound, shake and rumble. A gold marker at the left end of the health bar
  fills while it recharges. Owner-side (PlayerHealthContainer.RemoveHealthOnOwner), so it works for co-op clients too;
  the one-hit curse is left alone. Settings LastGrain.CheatDeath / CheatDeathCooldown / CheatDeathImmunity, Feel.SaveSound.
- Balance, the reds trim (Stefan: Borrowed Time with Split x3, Explosion and Chain was far too strong; each red about
  x1.3): Split's child bolts hit for 0.12x, plant cogs of that size and no longer start a bounce run of their own
  (Wound.SplitBoltScale); a Chain bounce carries its parent cog's size share (a small Split cog's pop no longer chains
  full-size bounces); Explosion's burst 0.27x (PopBurstFactor). The Split mechanic itself is the game's (2 children at
  +-45 degrees whenever a bolt ends). Option Wound.SplitHoming (children turn to free enemies), off.
- Chain rebuilt (Stefan's pick, "arrival strike + seek healthy"): each bounce hits on arrival for 0.85x the bolt's
  damage (times its depth scale and element), goes for the enemy in range with the most health left and no cog, and
  its cog pops after 1 s (Chain.ArrivalStrike, SeekHealthy, Fuse). Bounce cogs get a pop floor too (Chain.PopFloor).
- Fix (Stefan: the Last Grain dial was an opaque salmon disc in one run): the dial's translucent layers were copied
  from the first loaded material on URP Particles/Unlit; after an Earth infusion that was the Elements mod's crack
  material, opaque and salmon. They now always come from the mod's own clean material.
- Fix (Stefan: Overkill could be picked again and again): the game doesn't hold the mod's runtime red cards to their
  pick count; a red now leaves the shop once picked to its maximum.
- The Borrowed Time debug hotkey moved from Ctrl+B (the Health Bars mod spawns an elite on it) to Ctrl+K
  (BorrowedTime.DebugWoundKey; a B setting moves to K).
- Borrowed Time's icon in the HUD slot, level-up cards and the red store, per element (21 icons).
- Skins (from the skin branch, 0.8.17): new outfit thumbnails for the Pocket Watch, Candle Clock and Cuckoo Clock in the
  vanilla wizards' painted thumbnail style (head-and-shoulders crop, painted diagonal gradient, each skin its own
  background), black-silhouette locked thumbnails, matching in-run portraits; the Sandglass's thumbnails 12 % less
  saturated (tools/make_skin_thumbnails.py, tools/thumb_saturation.py).
- Test tooling: staged red variants ('A>B>C'), up to 10 matrix passes, Debug.SelfTestIconCaptures (HUD, level-up and
  red store captures with the UI), Debug.SelfTestReleaseCheck (Earth Last Grain close-ups, the save's double lethal hit).

## 0.9.28

- Fix (Stefan: "a quick flash of a huge cogwheel covering the screen"): a flying cog divided its size by its
  projectile's scale to keep its world size; the game shrinks a dying bolt towards 0 and sets a pooled one back to full
  size, so the cog was blown up (x10-x100 and more) and a reused bolt could show it for a frame. The cog is now hidden
  below projectile scale 0.05, resized right after the game sets a bolt up and once more after every Update. A cog guard
  checks every cog of ours each frame (wider than 6 m: logged and shrunk; within 3 m of the camera: logged). Check: 12
  min with Split x3 + Explosion + Chain, 2726 shrunk cogs hidden, 0 guard hits.
- Fix (Stefan: Reginald's orbs among the cogs with the Split red): the Split red's child bolts come through another
  pool path the cast hook never saw; the look is now settled in ProjectileController.Setup for every projectile (cast,
  split, burst, pooled reuse), and a pooled cog bolt taken by another spell gets its own look back.
- The pops' screen shake is limited to one per 0.6 s (dozens a second with Split + Explosion).
- Test tooling: Debug.SelfTestBurstCaptures (captures during a soak or matrix with bolt and guard counts).

## 0.9.27

- Balance (Stefan, option A): the per-element factor (Wound.ElementDamageScale) now also multiplies Borrowed Time's own
  bolt hit, before the game removes health and runs the element's effects, so the hit, the burn it lights and the
  chain it starts scale with it. Before, it only reached the wound's own damage (ticks, pop, bounces), 10-50 % of a
  combo's total, which is why FireLightning (mostly the game's burn) barely moved with its factor. New setting
  Wound.ElementScalesBoltHit (on; off = the 0.9.26 behaviour).
- The balance matrix now infuses Horatio's bolt with the element too (through the Test Kit, like the other wizards).
  Before, only his cogs carried it and the bolt hit plain, so his numbers never held the game's own effect of an
  infused hit: the 0.9.23-0.9.26 Borrowed Time element ratios understated him in real play.
- Factors rebased for this (each factor now covers the whole combo, recomputed from each combo's measured wound share
  so its total stayed) and then kept as measured (Stefan: the spread per element is in line with the vanilla wizards).
  Re-measured (35 combos, 2 windows each, Abstinence x3, boss and elites held, level 10; corrupted minions' hits left
  out), x a plain cog: FireLightning 3.6, AcidFire 3.4, AirLightning 3.4, EarthFire 3.1, AirFire 3.0, FireDouble 2.9,
  AcidLightning 2.5, LightningDouble 2.5, FireIce 2.2, IceLightning 2.0, DarkFire 2.0; singles 1.0-1.7.
- Test tooling: Debug.SelfTestVariants (Test Kit 0.3.24 red variants for the soak) and the round script's -Variants.

## 0.9.26

- Balance, a second damped step for the three combos still out of range after 0.9.25: AcidFire 0.46->0.39 (target
  ~1.3x Hatty), EarthAir 1.42->1.72 (~1.0x Hatty), FireLightning 0.41->0.51 (~2.2x a plain cog). Measured with 4
  windows each: AcidFire 1.89x->1.49x Hatty, FireLightning 1.17x->1.33x a plain cog; EarthAir read 0.70x->0.60x
  Hatty (within the noise, its factor went up).

## 0.9.25

- Balance from the 5-mage element matrix (Borrowed Time, Hatty, Reginald, StarMage, Smithy; each combo against a plain
  control window, Abstinence x3, boss and elites held, 2 windows each): per-element factors moved halfway toward
  Borrowed Time / Hatty 1.0-1.4 per combo. Down: AcidDouble 1.59->1.22, IceDouble 1.87->1.42, EarthDouble 2.3->1.76,
  AcidFire 0.62->0.46, DarkDouble 1.01->0.85, AcidDark 1.09->0.93. Up: AirDouble 1->1.75, EarthAir 0.88->1.42,
  FireLightning 0.32->0.41. Re-measured: 8 of 9 moved into or toward the range (AcidFire and EarthAir still outside,
  FireLightning noisy).

## 0.9.24

- Merged the skins' 0.8.16 (fe05bb6, skins branch):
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


## 0.9.23

- Fix (Stefan's run): cogs did nothing on the spider statue objectives. A statue (PetrifiedEnemy) has a health
  container and a hitbox but no Enemy, and the wound's small hits and its pop looked the hitbox up through the Enemy,
  so they were dropped (the bolt itself still hit). The wound now hits through the statue's own hitbox: the cog
  sticks, ticks and pops on statues like on enemies (WoundTargetTests).
- Statues are targets like enemies for area damage: the pop burst splashes them and Chain bounces, Overkill jumps, the
  +1 cog and a dying enemy's transfer can go to them (found once a second as the standing PetrifiedEnemy objects).
- Fix (Stefan: Last Grain's gold glow on a slowed TeethyWorm was "almost blinding"): an enemy without an emission map
  got an unset corruption emission texture, which the shader reads as white, so the whole worm lit up gold. The rim
  now uses black there (no emission); only the rim glows, as on other enemies. The rim itself is toned down to a
  subtle LDR gold (1.1, 0.8, 0.25; was HDR 2.0, 1.4, 0.4) at most 0.7 strength, so bloom never blows it out.
- Fix (Stefan): the end-of-run stats showed Borrowed Time as "Astral Orbs" with the Orb's picture (the run is over,
  so the in-run swaps were off). The end screen's spell rows now show Borrowed Time's name and icon on a Horatio's
  row; other players' Orbs stay Astral Orbs (EndScreenTests). Untested on a live end screen.
- The cogs are the attack (Stefan): the thrown cog bounces on from the enemy it hits to 2 more, one after another, like
  a Lightning chain (Wound.BounceCount 2; each bounce hits for 0.5x, BounceDamageFactor). Every Borrowed Time hit (the
  bolt, its bounces, Chain, the Lightning tick arcs, which now plant or grow cogs by default) puts a cog on the enemy
  or grows its cog one size step, 1 to 5 (Wound.SizeMax); the cog's look grows with it. A bigger cog crits more on its
  small hits and its pop (+5 % per step, CritPerSize). The pop is a single-target hit with a real crit roll; there is
  no area hit unless you pick the new red upgrade Explosion (replacing +1 cog): the pop then bursts for 0.3x around
  it, 1 m + 0.4 m per size step (PopBurstFactor, PopBurstRadius, RadiusPerSize). Arc-planted cogs never arc-plant
  (loop guard). The split-on-hit experiment is off (SplitOnHit 0). Explosion's blast banks into a neighbour's cog
  (a size step and the blast's worth in ticks) instead of hitting it, so it never kills wounded enemies early and
  pops their cogs for less (Wound.ExplosionBanks; it had measured below the base at level 16).
- Balance (Stefan: check every element and pair): measured per element with a no-element control window before each
  (packs, level 10, levels frozen). Per-element damage factors (Wound.ElementDamageScale) aim singles at 1.1-1.35x a
  plain cog and doubles/pairs (two infusions) at 1.4-1.7x, Lightning pairs at the top: the pairs above ~1.8x are trimmed
  (FireLightning and AirLightning ~3x, AcidFire 2.5x, DarkLightning 2.3x, EarthAir/EarthLightning/LightningDouble ~2x,
  DarkDouble 1.9x) and the weak ones lifted (EarthDouble 0.5x, FireDouble, IceDouble, DarkIce ~0.75x). The wound's damage grows 10 % per party level above 10, capped at +70 %
  (it fell to 0.6x Hatty late). Bigger cogs tick 15 % harder per size step.
- Fix (Stefan: with Lightning + Air the cog's ticks fired no Lightning): the Elements mod's pairs (105-115, e.g.
  Lightning + Air = 111 "Lightning Rod") weren't in the tick procs' table, so a wound of such an element fired nothing.
  Each tick now fires both halves: the Lightning arc (or the game element's mini) and the Air hop or Earth crack, each
  at TickPairFactor. Lightning pairs also set off the per-hit Lightning ricochet, Earth pairs count as Earth pops
  (ModPairsTests). The loop guard and the proc tagging are unchanged.
- Cogs on scroll boxes and other structures (Stefan; their dot too): breakable props have the plain HealthContainer,
  which the damage hook didn't watch, so the bolt hit them but no cog stuck. The hook now also watches that (not
  enemies' or players' health): the cog sticks and floats above the structure, its small hits and its pop damage it
  (through its hitbox, else straight off its health), and the pop burst, Chain, Overkill and the +1 cog can reach
  structures, enemies first. A structure destroyed under a cog is handled like a dying enemy. The WoundOnly self-test
  puts a cog on the nearest structure and checks that it took damage or broke. Clients don't see cogs on structures
  (the cog sync goes by enemy id).
- Hardening after a native FMOD crash right after a pop (round 28): every mod sound plays only at a captured, finite
  position and while FMOD runs; pop and hit sounds are limited to one per 0.05 s (Chain fan-out and Last Grain's
  ripple can pop many cogs in one frame); Last Grain's snapshot is stopped and released only while its handle is
  live, once (SoundGateTests). The crash's cause isn't proven; these were the risky patterns found.
- Chain spreads (Stefan: "chain isn't what I expected"): a pop's cog splits on to the 2 nearest enemies without a cog
  (Chain.FanOut 2, was 1), up to 2 bounces deep, so a cast makes up to 7 cogs; each bounce records 0.6x (Falloff, was
  0.75; bounce cogs have no pop floor). With Chain, a wounded enemy that dies early hands its cog on to the nearest
  enemy without one, keeping its ticks, as Overkill does (Chain.CarriesOnDeath). Option B, off: Wound.LightningArcCogs
  plants a small cog (ArcCogScale 0.5, no floor) on every enemy a Lightning tick arc jumps to; those never spread
  further (ChainSpreadTests).
- Toggles for the glowing streak/arcs (Stefan: "the small snake that splits into 2 is completely glowing"), both off
  until he says which it is: Visual.SoftTrail (the thrown cog's streak as a soft alpha-blended trail in the element's
  colour, the cog as the solid core) and Wound.LightningArcEvery (with LightningTickBounces 1: fewer, single tick
  arcs). The WoundOnly self-test ends with close-ups of a Lightning streak, the tick arcs and a Chain bounce.

## 0.9.22

- Balance (Stefan: Borrowed Time in the top two of the starting attacks, through combos rather than single hits).
  Measured against Reginald, Hatty, Smithy and StarMage in Test Kit packs, early / party level 10 / 16:
  - Tick procs without their limiters: full strength from the first tick (TickProcMin 1, was 0.5), Dark and Ice
    finish from any fill (TickFinishMode Always, was NearFull at 70 %), Lightning ticks chain with the vanilla 2
    ricochets (LightningTickBounces 2, was 1), Lightning/Acid/Air procs on every tick (new TickProcEvery 0, was 1 s),
    pair combos at full strength (new TickPairFactor 1, was 0.7), Earth tick cooldown 1 s (was 1.5).
  - The pop: its 7-tick floor holds all run (PopFloorFullUntilLevel/GoneAtLevel 100, was 6/12), it pays 1.4x (new
    PopFactor), and it bursts: every other enemy within 2 m takes 0.2x the pop and its cog gains a tick (new
    PopBurstFactor/PopBurstRadius; tagged, so no new cogs and no chains).
  - A cog lives 4 s (was 3) so more hits count; a cast every 3.4 s (was 4).
  - The loop guard, the proc tagging and "only the bolt's direct hit sticks a cog" are unchanged.
- Co-op (untested live): teammates' hits add half a tick to a cog (new Wound.OtherPlayerTickWeight 0.5); Haste only
  picks a teammate whose game runs on the host (its cast speed can't reach others yet); a client's Horatio starts his
  cast (+1 cog, Haste) from his bolt's first hit when the host never saw it leave.
- Co-op (untested live): clients see the stuck cogs. The host sends players who have the mod (a hello handshake) the
  stick, fill, pop and the Chain/Overkill/+1 cog flights by enemy NetworkObjectId, as Netcode named messages; damage
  stays the host's. Without the mod on either side nothing is sent.
- Self-test (balance): play a round as a vanilla wizard in a set skin from a party level, against the horde or one held
  enemy; the restored selection is now saved before the game quits.

## 0.9.21

- The stick reads: when a cog sticks, the pop's own ring flash and sparks (in the element's look, 0.7x a fresh cog's
  size) play with the Sawblade's hit sparks.
- Merged the skins' eadf543: the Cuckoo Clock's tagline fits on one line ("Black Forest oak. Calls on the hour.").

## 0.9.20

- Spin at a glance: one pale rivet on the cog's rim ring turns with the body (the only asymmetric thing on the cog).
- The cog separates from gold backgrounds (Horatio's hat, yellow mobs): a thin dark outline just outside its whole
  silhouette; the element colour stays on the tooth tips.
- The thrown cog is drawn 1.3x bigger (Visual.BoltVisualScale; its hitbox and damage don't change), and a volley's
  bolts are drawn a little to the side of each other (0, +0.2, -0.2, +0.4 m) and a quarter-tooth further round, so
  they read as separate cogs.
- Impact: when a cog sticks, the vanilla Sawblade's hit sparks in the element's colour at the cog's size, and the cog
  punches (+6 % for 80 ms). The hit sound ("buzzsaw impact") was already there.
- Last Grain: a 0.3 s gold flash on the border's rim and edge when it arrives (the end flash was already there); the
  clock, its inside and the brass border are unchanged, no particles.
- Self-test: the spin check passes or fails on the body and the rivet (core, swirl and sparks are information:
  smooth glows and random particles can't be tracked); in the lobby the outfit menu is opened for Horatio, each of
  his skins clicked and shot with the UI (HourglassCaptures/outfit_<time>).

## 0.9.19

- Merged the skins' 0.8.15 (0d987aa): each skin has its own outfit, select and in-run portraits.
- Merged the skins' 0.8.14 (8300dd3): the outfit menu fix. With Horatio selected it listed Reginald's outfits and a
  click switched the wizard; the game's selected-character/skin getters answered Reginald for a modded wizard, so a run
  could also start as Reginald. They now answer Horatio and his stored skin (SelectionFixTests).
- Every layer of the cog turns with its body, thrown and stuck the same way (Stefan: the effects turned clockwise while
  the cog turned counter-clockwise). Measured by the self-test's new spin check (each layer alone, its on-screen turn
  against the body's): before, the thrown body turned clockwise (-8.3 deg a step) and the stuck one counter-clockwise
  (+10.7), the thrown core and swirl didn't turn, the stuck swirl turned against its body, the sparks didn't turn.
  Now the thrown cog turns counter-clockwise like the stuck one, nothing is mirrored, the core and the rim swirl ride
  the spinning body, and the sparks simulate in their own space and follow the body.
- Self-test, unattended: it picks any open store in every scene while armed (a shop at a run's start stalled a round
  for 6 minutes), the watchdog is 4 minutes, it runs as Horatio in Sandglass (putting the selection back after), and
  the auto-start logs a heartbeat every 15 s. tools/selftest-round.ps1 keeps each round's log and closes its own game
  when Hourglass's log goes silent for 120 s.

## 0.9.18

- Merged the skins' final 0.8.12-0.8.13 (b3e8432): rigid Cuckoo boots, an LDR Candle flame, the Pocket Watch's run and
  Select at Horatio's pace (its head leans back against the bow), a softer Cuckoo, and Debug.SkinCaptures /
  Debug.SkinCaptureTour (developer aids, off by default). Their entries follow below, marked "(skins branch)".
- Borrowed Time tooth tips (review rounds 10-11): the colour caps are 75 % opaque (90 % read as flat stickers), so the
  brass shading shows through; a pure red (FireLightning) is no longer lifted like a warm brass hue and stays red; a
  dark blue (Lightning) moves half way to a sky blue, as the buzzsaw's blue teeth read. Round 11 review: some elements'
  tips are set to the colour their buzzsaw's teeth actually render at (Lightning cyan-blue, Dark blue-violet,
  FireLightning red-orange, Earth and Air warm yellow, DarkDouble silver; Acid stays green); no cap channel past 0.86
  (Air and DarkDouble tips read as white slabs); the cap flickers with the glow (60-100 %), the glow dims to 20 %; the
  rim swirl x4.5.
- The buzzsaw effects turn WITH the cog (Stefan: its scroll turned clockwise while the thrown cog turns the other way,
  so the motion cancelled out): the core, the rim swirl and the sparks are mirrored on the thrown cog; the stuck cog
  spins backwards while it records, the vanilla way, so it keeps them unmirrored (CogVisual.Mirror).
- A stronger middle (Stefan: noticeably, not extreme): the core fills the cog's hole and is drawn twice (a second layer
  turned 60 degrees, a little smaller; x1.6 colour alone left it as faint as before, its coverage being the shader's
  mask), still see-through. Both core layers ride on the spinning body (the vanilla core scrolls radially, so
  mirroring alone left it still while the body turned); colour x1.3 (x1.6 with two layers clipped Ice's middle).
- Tips (review round 14): Fire orange (1, 0.62, 0.25), apart from Default's yellow; Ice (0.55, 0.88, 1); Lightning a
  saturated sky blue (0.2, 0.62, 1).

## 0.9.17

- One cog for the throw and the enemy (Stefan: they must be the same model and look): CogVisual builds both. Its
  layers are the vanilla Sawblade's in the Sawblade's proportions to the body: the painted body spins; the element's
  own Sawblade core (CenterEffect: VfxSwirl, 0.55 of the blade's radius) and rim swirl (Edge: VfxSwirlRim, 1.36x)
  stay still while their shaders scroll, as the Sawblade's do (Earth, Air: the Default's, recoloured). Gone: the
  Magic Missile glow, the hot centre, the smear, our own ring, the stuck cog's solid field disc. Only the size (thrown:
  BoltSize; stuck: 0.5-1.0 m with the fill) and the fill differ; the stuck cog keeps its 70 % halo.
- The element's edge sits only on the teeth's outer faces (Stefan): the band follows each tooth's top land (outline
  bins above 60 % of the way from root to tip radius, plus one bin round each outer corner) and narrows to a sliver at
  its ends; none in the gaps.
- Edge colours (0.9.16 review, then 6 in-game review rounds): the band covers each tooth's whole top (0.14 deep) and
  is nearly full from a fresh cog (strength 0.85 + 0.15 fill^2, capped at 0.85), so the thrown cog's teeth glow too.
  Its colour is the element's own buzzsaw blade edge colour (the Sawblade variant's PlantSpell _EdgeColor: FireLightning
  red, Dark violet, DarkDouble silver), else the look's swirl colour (Earth, Air); warm ones lifted 0.55 towards
  (1, 0.95, 0.8) with HDR glow 1.5, cool ones glow 0.9 (more bloomed them to white or clipped the side teeth), dark
  ones (Lightning) lifted 0.3 towards white; Acid's yellow-green -> deep green. The tips are two layers: a solid,
  alpha-blended cap in that colour (the glow material alone adds onto the brass: blue read lavender, violet pink) and the
  glow on top, which flickers (dims to 30 % at 6 Hz; round 9: tooth-ring brightness 102-135 over 6 frames). The flicker now
  DIMS the edge to between 50 and 100 % (stretched Perlin, 4 Hz): a brighter swing clipped at white and never showed
  (round 6: edge brightness 148 -> 179 between frames, edge pixels x2).
- The cog body's Sawblade material had its yellow fresnel edge on, outlining every silhouette (the gaps too) in every
  element: off on the cog. The rim swirl draws both sides (its material culls back faces; it never showed) and x1.6
  brighter (x3: the rim glow measured 3-6x weaker than the buzzsaw's); the core fills the cog's hole as the
  Sawblade's fills its ring.
- Sparks in proportion (Stefan: far too big): the Sawblade's Ps_SparksLoop on both cogs, in world units: on the teeth,
  sizes x (cog radius / 0.98) x 0.5, speed and noise x (cog radius / 0.98), 10 a second; the pop's burst likewise
  (thrown cog: 0.026-0.041 m). Both ends of each range are set: the *Multiplier setters only rewrite the upper one.
- Early game (Stefan: the cogs feel weak early): Wound.PopMinTicks 7: a cog's first pop pays at least 7 ticks (Chain
  bounces don't), in full to party level 6 (Wound.PopFloorFullUntilLevel), fading to nothing at 12
  (Wound.PopFloorGoneAtLevel), so only the early game gets it. Measured (Soak, 75 s from the run's start, Test Kit
  horde): PopMinTicks 0: 18 pops, 1.0 tick and 118 paid on average, Borrowed Time 403 dps; PopMinTicks 7: 70 pops
  (cogs that counted no hits paid nothing before), 808 paid on average, 916 dps. 0 = the old behaviour.
- Self-test: Debug.SelfTestAutoRun walks the menus into a solo run (Play solo, ready) so the self-test runs
  unattended, and picks level-up cards itself (the first non-red card, StoreCard.ConfirmChoice; else the game's
  StorePanel.ForceChoice); Debug.SelfTestWatchdogMinutes (8) quits the game if the test hasn't finished; tools\selftest-round.ps1
  runs one round in the TEST profile; WoundOnly waits for the cogs before its first shot, shoots each element's own bolt (0.9.16: every second
  shot showed the previous element's), adds Ice and Acid bolts, close-ups of each full cog, bolt and flicker frame,
  and a side-by-side sheet for ten elements (vanilla Sawblade, thrown cog, stuck cog, same zoom), plus the stuck cog close; scope Soak (75 s of play
  for the Test Kit's damage log).

## 0.9.16

- Merged the skins' 0.8.11 (e80af59): Pocket Watch MenuIdle at Horatio's full clock range, wider shoulder weights,
  and the skins' layout JSONs packaged with the mod (a missing mod asset fails the build; SkinAssetTests).
- The cog flicker is clearly visible (0.9.13 review: under 3 %): Perlin noise is stretched 2.5x round its middle, so
  the swing reaches its ends; teeth rims +-40 % (was +-25 %), also on their HDR glow so full warm cogs flicker too;
  the flying cog's core and Magic Missile glow +-30 % (was +-15 %); both at 4 Hz (was 7 and 6).

## 0.9.15

- Merged the Horatio skins (branch skin-pocket-watch, its 0.8.0-0.8.10 at 104391b): Pocket Watch (SkinId 1001),
  Candle Clock (1002) and Cuckoo Clock (1003), with their config toggles (Model.PocketWatchSkin, Model.CandleSkin,
  Model.CuckooSkin) and save.json handling, on top of 0.9.14. The skins' own changelog entries follow the 0.9.x/0.8.x
  Borrowed Time ones below, marked "(skins branch)". The self-test logs the three skins' registration.
- The flying cog also gets the Magic Missile's (vanilla Orb's) soft glow behind it: a copy of that element's Orb "Glow"
  material (additive, Default-Particle) in its own colour (else the element's halo colour), 2.4x the cog, flickering
  with the core. The vanilla comparison shot has the Sawblade and the Magic Missile (Orb).
- Warm cog teeth rims (Default, Fire, Earth; 0.9.13 review: still read as brass): 0.85 of the way to a near-white
  (1, 0.95, 0.8) and an HDR glow of 2.4 (cool rims 1.2), so the bloom lifts them off the brass.

## 0.9.14

- The flying cog's inside is the vanilla Sawblade's translucent energy core (Stefan: the basic attack lacked the
  vanilla spells' see-through, moving inside): the Sawblade's own VfxSwirl mesh with a SawBlade_Core MagicCone material
  (alpha-blended, its noise scrolling through a gradient), in the exact colours of the element's vanilla Sawblade core
  when it has one (else the look's: Earth, Air, the Elements mod's pairs), flickering +-15 % at about 6 Hz
  (Visual.BoltVanillaCore; off: the old Dice face). The painted cog stays solid.
- Bits off the teeth: the vanilla Ps_SparksLoop now sprays from the cog's teeth (radius = the cog's), 18 a second,
  a little smaller, instead of 0.9 m out.
- Earth tick cracks at most once per 1.5 s per enemy (was 1.0; Wound.EarthTickCooldown).
- Self-test (WoundOnly): after the cogs and the flicker, the flying cog per element in flight, and the vanilla
  Sawblade and Orb beside Horatio for comparison.

## 0.9.13

- Cog teeth rim on warm elements (Default, Fire, Fire+Fire, Earth): three quarters of the way to the hot (1, 0.9, 0.6)
  and alpha x1.35, so the edge stands out from the brass; cool, dark and pair edges unchanged.
- Self-test: the flicker frames are of a parked cog (it stops following its enemy), and the shots wait while the
  level-up banner plays (it doesn't pause the game).

## 0.9.12

- Fix: the escape menu's spell details threw a NullReferenceException once a red upgrade (Overkill, Chain, Haste,
  +1 cog) had been picked: SpellVariantEntry.Show looks each picked variant up in the game's StoreItemDataRepository,
  and ours weren't there. They're added to it now, and a guard on Show fills our rows itself if the lookup still finds
  nothing. The self-test (Full, WoundOnly) calls Show for each and logs ok or the exception.

## 0.9.11

- The game's own Lightning chain bounces from a bolt's hit no longer stick cogs (Wound.LightningBouncesStick, off):
  only the bolt's direct hit sticks one; the bounces still add ticks to existing wounds. The bounces are recognised
  while the game's ricochet coroutine deals them.

## 0.9.10

- Fix (Stefan: cogs "jumped" to other mobs with a plain Default cog): only the bolt's own hit sticks a cog. Hits that
  carry Horatio's spell but aren't his bolt (a Dark-corrupted enemy attacking its neighbours, the Elements mod's Air
  thud and slam and Earth bursts) count at most as a tick: they're recognised while they run (the corrupted attack is
  patched as such; the Elements mod's DamageSource) and by their element, which isn't the spell's own. The +1 cog,
  Chain and Overkill paths still stick cogs, with the cast's element.
- Wound.TickFinishMode (NearFull, the default): from 70 % fill a wound's Dark ticks may corrupt fully and its Ice ticks
  have an 8 % freeze chance (half the vanilla freeze, its immunity respected); below 70 % as before. Capped keeps the
  0.9.7 caps, Always lifts them from any fill. Full corruptions and freeze tries show in the per-wound log line.

## 0.9.9

- Cog teeth rim: warm elements (Default, Fire, Fire+Fire, Earth) shift halfway to a hot (1, 0.9, 0.6) with +20 %
  alpha so the edge reads against the brass; pairs take their swirl half, so the second element shows (Fire+Lightning:
  Lightning blue). Never past 1 per channel.
- WoundOnly self-test: the cogs go on the nearest enemies inside the camera view; the flicker frames are a Lightning cog.

## 0.9.8

- The stuck cog's teeth glow at their edge in the cast's element colour (its halo colour, so Dark+Dark is indigo;
  never past 1 per channel): a band that hugs the cog's own outline, on the game's MagicGlow, subtle on a fresh wound
  and strong nearly full, flickering +-25 % (Perlin, 7 Hz) with a bright patch running round the rim. The cog body
  stays painted brass.
- The border's gap glow is gold at rest (1.0, 0.78, 0.35), its HDR kept low so it no longer reads white.
- Debug.SelfTestScope = WoundOnly: cogs at 0 / 50 / 100 % for Default, Fire, Ice, Lightning, Acid, Dark, Dark+Dark,
  Earth, Air and Fire+Lightning, one shot each, and 3 frames 0.1 s apart of a full cog's flicker, then it quits.

## 0.9.7

- Tick procs (Stefan): each small hit while a cog is stuck sets off a mini element effect, growing with the cog's fill
  (s = lerp(Wound.TickProcMin 0.5, Wound.TickProcMax 1.0, ticks / MaxTicks)), straight through the enemy's own
  element handlers with small numbers: Fire a burn of tick x s (never a crit), Ice a chill (never a freeze), Lightning
  one arc for 0.5 x tick x s (once a second per wound), Acid a poison (once a second per wound), Dark a corruption
  capped so one wound's ticks add at most half the threshold (ticks alone never corrupt), Earth a crack of
  0.3 x tick x s (once a second per enemy), Air a hop at 0.4 x s through Elements 0.5.1's ElementScale (no thud,
  once a second per wound, never on bosses; nothing with older Elements). Doubles as their element at 1.25x; pairs both elements at
  0.7x, a Lightning pair's arc giving its target the partner's mini at 0.25 (Dark 0.2). No splashes, knockbacks or
  double strikes. Every proc is tagged: never a tick, never a per-hit ricochet. Each wound's per-second log lists them.
- Debug.SelfTestScope = TickProcs: one wound per element and combo, its procs logged, no captures.

## 0.9.6

- No particle emitters inside Last Grain any more (the small orange dots on the ground): the dial's sand orbit,
  suck-in, unfold burst, tick flash and rim sparkles are gone (Visual.DialParticles, off). Inside the zone are only
  the clock, the border, the gold rims and the cogs.
- Border plates in light warm brass (about 0.78, 0.57, 0.26) with the stone detail showing, lighter bevels, ±10 %
  brightness and ±25 % width per plate; no gold outline per plate (Visual.ShrinePlateRim, off): the gold is only the
  glow in the gaps.
- Debug.SelfTestScope = LastGrainOnly: a short self-test (about 30 s) of Last Grain's shots, then it quits.

## 0.9.5

- Gold rim matches the vanilla corruption rim: the shader's own fresnel width and glow range, the factor the game
  runs on a corrupted enemy (read from the first one seen and logged; 1 until then; 0.9.4 ran 0.6), only the colour
  gold (2.0, 1.4, 0.4), its intensity pulsing 0.75-1.0 at 0.8 Hz.
- Border: the edge band starts 0.05 m outside the plates, 0.25 m wide, alpha 0.35, below them; nothing covers the
  plates any more.
- Self-test: it waits while the game is paused (a level-up screen) so no shot is a frozen frame; with the Test Kit's
  horde or enemies above 1x health (read from its config, read only) it logs that and skips Chain and Haste.

## 0.9.4

- Corruption wins over the gold rim (players must read which enemies are on their side): an enemy the game has
  corrupted (its renderers' property blocks carry the corruption factor) gets no rim; one corrupted while it has the
  rim is handed back at once, so the game's purple corruption shows, and is never lit again while corrupted. Giving
  the renderers back only replaces the slots that still hold our copy, never anything another system put there.
- Self-test: an enemy corrupted with the game's Dark effect before Last Grain, and a wounded, rimmed one corrupted
  during it (lastgrain_corrupted_slowed), with a log of what the rim did.

## 0.9.3

- Slowed enemies inside Last Grain get a gold rim light instead of the sand (Stefan's pick; Visual.SlowedLook): the
  enemy shader's own fresnel rim, gold (HDR x1.5, strength 0.6, pulsing 0.65-1.0 at 0.8 Hz), fading in over 0.15 s and
  out over 0.2 s, always gold. It's a copy of each enemy's own material, so it follows every animation, and the game's
  hit flash still wins. At most 24 enemies.
- Balance (Stefan): the wound's small hits set off no element effect (Element None); the cog hit and the pop keep the
  element. Every hit the wound makes is tagged, so its procs (the Lightning ricochet's bounces, its hits' element
  effects) never count as ticks on another wound or stick a cog: the ricochet loop between wounds is gone. Earth bursts
  never stick cogs, and the bursts of a wound's own Earth pop never add ticks. The small hits and the ricochet never
  roll a crit; the pop keeps its forced crit (or none when PayoutAsCrit is off). Each wound logs once a second what fed
  it and what was suppressed.
- Dark+Dark matches the vanilla DarkDouble spell (Stefan: too pink): its Orb's Glow is plain white, so the table's
  single-Dark magenta was used; now a near-black core with the deep purple rim (orb_dark_double _OuterColor) on the
  swirl, halo and trail, and the Sawblade's dark violet-grey sparks. The stuck cog's "about to pop" halo uses the
  element's halo colour. No ThemeResource colour is used for any vanilla element or combo.
- Border (0.9.2 captures): the edge shows only the MagicCircleEdge texture's bright band on a ring over the plates
  (the full plane washed the whole inside yellow, and white at the end flash); the plates are lighter (the game's stone
  albedo is dark: tint x2).
- No more warning on every launch: Explosion.TickDamage is a coroutine, so its iterator's MoveNext is what gets marked
  as damage over time; anything that can't be marked is logged at Info.
- Self-test: the Last Grain shots go by the bubble's game time (a level-up pause froze them before); the wounded pack
  shot shows the cogs with the gold rim and logs the biggest slowed enemy.

## 0.9.2

- Stefan's direction: Last Grain keeps the 0.8.x brass dial inside (sepia, markers, hand, sand) and gets only the new
  shrine BORDER around it (Visual.ShrineBorder, on), replacing the dial's painted frame ring and edge: one ring of 24
  painted brass plates just outside the markers, the gold gap glow, the game's magic-circle edge at 0.5, the low gold
  wall and the end flash. DialStyle is BrassSepia again (a config moved to Shrine comes back).
- The plates look painted: each shows a window of the game's own MagicCircle_b stone detail from memory (the mod ships
  no game art; ShrinePlate.png when the game's isn't there), tinted a darker, less saturated brass (about 0.62, 0.45,
  0.20) so the gold pops, with darker inner and outer bevels, a light top edge, ±10 % brightness per plate, ±15 %
  width jitter, a notch in every third, and a gold glowing rim.
- The 0.9.1 brushed ticks and hand are off (Visual.ShrineStrokes, DialStyle Shrine only); the time ghosts are off
  (Visual.TimeGhosts): the sand on slowed enemies is back as in 0.8.6.

## 0.9.1

The VFX rework (Last Grain), for review. Mechanics unchanged.

- Last Grain is a magic-circle shrine as a clock, a ground decal drawn under players and enemies (Visual.DialStyle =
  Shrine, the new default; a config on BrassSepia or Game moves to it): one ring of 24 brass plates (procedural, a
  seeded jitter and a notch in every third) drawn with a copy of the game's lit MagicCircle material on the mod's own
  plate maps, their edges and the gaps between them glowing gold and pulsing; the game's MagicGlow edge at the rim
  (alpha 0.5); the game shrine's MagicCone wall, low (0.35 m) and gold; 12 brushed brass ticks with a gold glow (12, 3,
  6, 9 twice as long) and a tapered brass hand with a round hub and a gold glow, sweeping backwards once over the
  duration. Nothing inside. At the end the wall drops, the ring flashes and the wounds pop as before. The wall's
  renderer is logged once. All textures are the mod's own (tools/make_shrine_masks.py).
- Time ghosts instead of sand on slowed enemies: two flat gold afterimages behind each enemy in the bubble (0.2 s and
  0.4 s old, alpha 0.45 and 0.22), refreshed at 10 Hz, at most 16 enemies. BakeMesh is stripped from the game build,
  so a skinned enemy's ghost is its own mesh on a copied skeleton posed from bone snapshots.
- The old brass dial, sepia interior, orange disc and markers are no longer used by default (BrassSepia still selects them).
- Self-test: a wounded pack with time ghosts inside Last Grain, the moment before the end and the end flash.

## 0.8.6

- Fire and FireDouble: the field takes the fire Sawblade trail's orange (1, 0.45, 0.05), the swirl and sparks a redder
  (1, 0.25, 0.03). Combos keep the vanilla combo glow rule.
- The pop: the ring's glow x3 (brightness scaled as a whole, so Dark keeps its hue) and 1.5x thicker, in the element's
  colour; the flash is white-hot for 0.1 s, then fades over 0.35 s. A pop with 7 or more ticks gives a small screen
  shake (the game's own, 0.15 for 0.12 s; Visual.PopShake).
- Self-test: the pop shot waits for the white-hot flash; Fire and Dark pops are shot too.

## 0.8.5

- The wound's cog lies FLAT over the enemy like a halo (Stefan): face up, spinning backwards about the vertical, no
  camera tilt. The "about to pop" halo lies flat just under it. The CogGap is measured from the cog's underside (its
  thickness), not its radius.
- Element combos (Stefan): every vanilla double and pair keeps the vanilla combo Orb's own glow as the field and
  halo, and takes its swirl and sparks from whichever half differs most from it, so neither half is lost (FireLightning
  and FireIce used to turn plain fire orange). The trail is the vanilla combo Sawblade's. The cog hit, the small hits
  and the pop all carry the combo, so the game runs its own combo effect (FireLightningEffect, AcidIceEffect, ...).
- Self-test: after the single elements it walks every combo (the 15 vanilla ones, EarthDouble, AirDouble) with a
  bolt shot, a 50 % wound beside the vanilla combo glow and a log line of its colours and effects.

## 0.8.4

- Wounds hurt while stuck (Wound.DotMode, default TicksPlusPop): a small hit of the cast's element every 0.5 s
  (Wound.DotInterval) for 0.2 x the cog's damage (Wound.DotFraction), then the full pop. GrowingTicks makes the small
  hits grow 20 % per counted tick and halves the pop; TicksOnly drops the pop; PopOnly is the 0.8.3 behaviour. The
  wound's own small hits never count as ticks.

## 0.8.3

- The wound's cog grows with its ticks: 0.5 m fresh, 1.0 m at the most (Visual.StuckSizeMin/Max). From 70 % it is
  "about to pop": full backwards spin and a soft halo in the element's colour pulsing at 4 Hz.
- Fire: the whole wound (field, swirl, halo, sparks) in fire orange, not just the field; each element's colours are
  logged with its first wound.

## 0.8.2

- The wound's cog floats fully ABOVE the enemy (Stefan): its bottom 0.3 m over the top of the visible model
  (Visual.CogGap), following tall enemies and Air's lift, tilted 25° to the camera; 0.6 m across (Visual.StuckSize).
- Fix: the pop's crit. The game's crit chance and damage are percentages (26 and 182 in the log): 0.8.1 sent a 1 %
  chance and divided the payout by 182. Now a 100 % chance and the payout divided by 1.82, so the total is right.

## 0.8.1

- The stuck cog sits in the enemy (about 60 % up, pushed into the body, tilted to the camera), not in front of it.
- Saturated fields: each element at its own brightness (Earth brown-gold, not peach), the white centre cut to about
  30 %; Fire takes the vanilla fire Sawblade's orange (about 1, 0.45, 0.05).
- The pop: a soft ring in the element's colour with a bright inner edge fading out; the sparks fly as streaks.
- Haste: a bigger orbiting cog (about 0.3 m) at hip height with gold sparkles.
- The pop's hit shows the game's own crit number (Wound.PayoutAsCrit): a certain crit with its bonus cancelled out.

## 0.8.0

Borrowed Time becomes Temporal Wound (Stefan's pick). The pocket watch over enemies, the clock bank and the old red
upgrades are gone; the thrown cog, its trail, its element colours and the Last Grain fixes stay.
- The cog sticks in the enemy it hits (about 60 % up its body, tilted to the camera) with a tick.
- For 3 s (Wound.Duration, scaled by Lifetime) every hit that enemy takes, from anyone, winds the cog up by one tick,
  at most one per source every 0.1 s and up to 10 (Wound.MaxTicks); damage over time (burning, lingering zones)
  doesn't count. The stuck cog spins backwards faster, grows to 1.6x and glows brighter as it fills; each tick pulses
  it.
- Then it pops: it flies up and fades, and the enemy takes ticks x the cog's own damage as one hit of the cast's
  element, with a ring, sparks and the bell. (Wound.Mode = PercentOfDamage instead records 40 % of all damage taken.)
- One wound per enemy: another cog on it adds a second, up to 5 s.
- A wounded enemy that dies first: the cog pops at once and pays the nearest enemy within 3 m, if any.
- Last Grain: wounds inside the dial don't run out; they all pop when it ends, rippling outwards.
- Lightning: every tick sets off the game's own Lightning ricochet from the wounded enemy. Dark (toggle
  Wound.DarkRecordsCorruptedDamage): a corrupted wounded enemy's damage to other enemies counts on its own wound.
- Red upgrades (in the variant shop for Horatio only): Overkill (a wounded enemy that dies early passes its cog to the
  nearest enemy within 4 m, keeping its ticks, timer restarted), Chain (a pop bounces the cog on to an enemy no cog of
  that cast has been in, up to 2 bounces, each 0.75x), Haste (each cast also hastes a teammate: +25 % cast speed for
  3 s; solo, each pop hastes Horatio for 1.5 s), +1 Cog (one more cog per cast at the next-nearest enemy).
- Test hotkeys (Debug.Hotkey): Ctrl+1 Overkill, Ctrl+2 Chain, Ctrl+3 Haste, Ctrl+4 +1 Cog, Ctrl+0 clears them;
  Ctrl+B (BorrowedTime.DebugHotkey) sticks wounds on the 6 nearest enemies.
- Not yet: other players don't see the stuck cogs; a remote teammate's Haste (its cast speed runs on their machine)
  and Haste's move speed.

## 0.7.24

- Borrowed Time casts every 4 s instead of 2.5 s (Stefan: too many watches). It's [BorrowedTime] Cooldown; configs
  still on the old 2.5 move to 4, a value set by hand stays. The clock itself still runs 3 s; Chain Reaction and
  Inheritance plant or move clocks, they don't cast.
- Chain Reaction: only a bolt's own clock chains; the smaller clocks it plants don't chain again (in Stefan's
  play-test one cast kept chaining through the whole horde).

## 0.7.23

- Fix (Stefan on 0.7.21: "Last Grain shows a square at its start"): the first bubble asked for the game's circle
  textures before the mod had looked them up, got none, and drew its shockwave and flash as plain white quads. The
  lookup now happens first, and a missing texture falls back to a drawn soft ring/disc, never to a bare quad.
- Borrowed Time's element colours come straight from the game: each element's vanilla Orb variant (its Glow and
  muzzle-flash colours). Earth and Air keep the Elements mod's colours. The watch face no longer clips (two clipped
  channels made Acid read yellow and Dark pink): its colour stays at or below 1, the extra brightness goes to the
  centre glow, and the swirl over it is gentler.
- Less work per frame: the red upgrades' stacks are read from the game at most twice a second.

## 0.7.22

- The cog's Sawblade trail reads stronger: its head 1.1x the cog, tapering to nothing, 0.4 s long, with 12 sparks a
  second (vanilla 5).
- The pocket watch's drained part is dark (85 %); the cog's hole is the element's saturated colour with only a small
  highlight (Default no longer looks cream).

## 0.7.21

- Borrowed Time's own red upgrades, offered in the variant shop to Horatio only (through the game's own variant
  machinery: variants 201-203 the game doesn't use, so picks, stacks and their network sync are the game's):
  - Inheritance: when a clocked enemy dies, its clock (time left and bank) jumps to the nearest unclocked enemy
    within 4 m.
  - Chain Reaction +1 (up to 5): a burst plants a smaller clock (50 % bank) on 1 more nearby enemy per stack; an
    enemy is chained once per cast.
  - Insurance (co-op only): bolts pin a clock on teammates they pass; the damage they take is healed back at 12.
  - Golden Volley is the Orb's own vanilla Burst variant, already in the shop.
- Last Grain freezes clocks inside the dial (their hand stops, the bank keeps filling); when the dial ends they all
  burst, rippling outwards over 0-60 ms.
- From the 0.7.20 self-test: the watch face no longer cuts blue (Dark read magenta, Ice and Lightning greenish); the
  self-test's tall-enemy step skips bosses and takes its capture.
- Test hotkeys (Debug.Hotkey): Ctrl+1 Inheritance, Ctrl+2 Chain Reaction +1, Ctrl+3 Insurance, Ctrl+4 Golden Volley,
  Ctrl+0 clears them; a short message shows at the top of the screen.

## 0.7.20

From the first in-game self-test (Stefan's "pink pocket watches"):
- The watch fields no longer clip: the glowing face was 3.5x bright over its whole surface, so Dark turned pure
  magenta and Ice/Fire white. The element hue now fills the face; only the centre glows white-hot at lethal.
- The pocket watch is 1.4x bigger (WatchSize 0.77) and its bottom floats 0.3 m over the enemy's model (WatchGap).
- The cog is 1.3x bigger (BoltSize 0.78), its body painted only (no glow), with a wider, brighter swirl ring in the
  element's colour; a pooled bolt's trail is cleared once more after it is placed.
- Last Grain: an opaque brass base under the painted frame; markers twice as wide and 1.6x as long.
- Every cloned material logs its shader and falls back when the game can't draw it.
- Debug.VisualSelfTest: spin measured from three cog shots 60 ms apart, a trail shot 0.15 s into the flight, a tall
  enemy spawned next to Horatio, Air applied through the Elements mod's own Ctrl+Q path.

## 0.7.19

- Borrowed Time's fields look like vanilla cores instead of flat stickers: the saturated element colour at the edge,
  the element's own swirl scrolling strongly over it, and a hot near-white centre (a soft additive glow).
- Default warns like the elements and stays gold: brighter towards 50 %, then a fast pulse and a white-hot core at
  lethal (the gold > orange > red ramp is gone: at 50 % it looked like Fire).
- The cog gets a soft swirl ring around it (like the Sawblade's VfxSwirlRim, 1.2x, about 60 %) in the element's colour.

## 0.7.18

- Last Grain: the brass frame 1.5x wider with a darker outline, the 12 markers 1.5x bigger (they were lost at game
  distance), half the sand around Horatio, kept within about half the radius.
- Borrowed Time's magic takes the cast's element, like vanilla: field, swirl, halo, sparks, burst ring for Default,
  Fire, Ice, Lightning, Acid, Dark, and the Elements mod's Earth and Air (two-element slots: field from the first,
  swirl and sparks from the second). The watch case and cog body stay painted gold. With an element the bank
  warning is brightness and a pulse instead of gold > orange > red.
- The cog spins at the vanilla Sawblade's rate (432 deg/s; new setting BorrowedTime.Visual.BoltSpin) with a fainter
  smear, and flies with the vanilla Sawblade's own trail and sparks for the element instead of the sand ribbon.
- The pocket watch floats WatchGap (0.35 m) over the enemy's visible model: it stays above tall enemies and follows
  enemies Air lifts.
- Debug.VisualSelfTest (off): a scripted in-game check with captures and frame times that quits the game when done
  and switches itself off.

## 0.7.17

- Fix (Stefan on 0.7.16: Ctrl+G lagged, a square around the circle, the rest foggy): Last Grain's sepia layers are real
  disc meshes now, so nothing outside the circle is tinted (the game build lacks the shader variant that kept a quad's
  corners clear). Debug screenshots are off unless Debug.CaptureOnHotkey is on, and then one per Ctrl+G (2 s) or
  Ctrl+B (1.5 s), at most 1920 wide, written off the main thread.

## 0.7.16

- Borrowed Time's own icons in a run too: the HUD spell slot, the store and upgrade cards and the stat panels show
  them, one per element (combinations show their first element's), while you play Horatio. Done by answering the icon
  lookup (SpellIconContainer.GetIcon) for the Orb's icons, never by changing the Orb itself, so other characters'
  Orb keeps its icon; in a co-op partner's spell overview their real Orb keeps its icon too.

## 0.7.15

- Rebases Last Grain brass (0.7.12) and the Borrowed Time pocket watch (0.7.13) onto 0.7.14, so one build has the
  brass dial, the pocket watch and cog, and Stefan's icons, sticker and emotes.
- Borrowed Time's own icons (one per element) are now on its spell panel at character select, through
  Game/SpellIcons. In a run the HUD and store still show the host spell's (Orb's) icons: Borrowed Time is the Orb
  for Horatio, and swapping the Orb's own icons would change them for every character too.
## 0.8.15 (skins branch)

- Each skin has its own portraits: the outfit buttons showed the Sandglass four times. The Pocket Watch, Candle Clock
  and Cuckoo Clock get an outfit/select portrait (416x386), a locked silhouette and an in-run player-list portrait
  (256x256), rendered from the game models in the Sandglass art's framing, with its purple painted backdrop and dark
  outline (tools/make_skin_portraits.py; pw_review.py's new "portrait" view). SkinAssetTests checks that every skin
  has its own.
- The Cuckoo Clock's outfit tagline is now "Black Forest oak. Calls on the hour.": the old one wrapped onto a
  second line and ran into the READY button. TextsTests keeps every tagline within 40 characters (the Candle's).

## 0.8.14 (skins branch)

- Outfit menu fixed: with Horatio selected it listed Reginald's outfits, and clicking one switched the wizard to
  Reginald. The game's GetSelectedCharacter/GetSelectedSkin check the stored id against the game's own list of
  wizards inside the getter and answer Reginald (0) for a modded one, even while Horatio is stored as selected. Since
  the outfit menu, its click, the lobby sync and a run's spawn all ask those getters, a run could also start as
  Reginald. Both getters now answer Horatio and his stored skin while he is the stored selection (SelectionFixTests).
- Debug.SkinCaptureTour "outfit": opens the outfit menu for Horatio, clicks each of his skins and logs what the
  menu's own lookups return, then looks at Reginald's menu.

## 0.8.13 (skins branch)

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

## 0.8.12 (skins branch)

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

## 0.8.11 (skins branch)

- Pocket Watch MenuIdle at Horatio's full range: the arms follow his clock path as it is, stopped only where a glove
  would come within 3 cm of the watch rim (about 1:50 and 10:10 o'clock: the watch is much wider than his hourglass)
  or the coat (about 4:50 and 7:10). Both hands now come up beside the watch at the start and end of the loop.
- Pocket Watch weights: the shoulder smoothing reaches further (22 cm round each shoulder joint, was 14 cm), so the
  coat's shoulder follows the raised arm in a smooth falloff to the chest instead of a seam; the armpit tube, the cuff
  rings on the forearms and the rigid gloves are unchanged.
- Packaging: the skins' layout files (PocketWatchHands.json, CandleFlame.json, CuckooHands.json, CuckooBird.json) now
  ship next to the other skin assets in the deploy and the Thunderstore zip; a missing mod asset fails the build, and
  SkinAssetTests checks that every file a skin names is packaged.

## 0.8.10 (skins branch)

- Pocket Watch MenuIdle goes round like a clock, as Horatio's own does: his clip is read from the rig and each arm
  follows it in its ticks and timing (his left arm, the viewer's right, from about 2 down through 3 to 4:30 o'clock;
  his right from about 7:30 up through 9 to 10; each then swinging back in one sweep, alternating), squeezed into the
  elevations the coat and gloves can take, with nearly straight arms. Frame 0 matches the loop's end. No head tilt.

## 0.8.9 (skins branch)

- Pocket Watch MenuIdle ticks again: each arm's raise and fall now goes in second-hand steps (6 up, 6 down), each a
  quick snap of about 3 frames with a small overshoot and a hold; the arm waits at the top for two ticks. The chest
  gives a tiny tick on the same clock (no head tilt). Everything else as in 0.8.8: alternating near-straight arms up
  beside the watch, the same weights, frame 0 the same as the loop's end.

## 0.8.8 (skins branch)

- Pocket Watch MenuIdle: back to Horatio's alternating clock-hand idle, with whole-arm motion. One nearly straight arm
  swings up from the shoulder until the hand is beside the watch (the arm about 130 degrees up from hanging), holds,
  and comes all the way back down to his side; then the other arm. The body leans a touch away from the raised arm.
  Frame 0 and the loop's end are the same pose. The 0.8.4 weights (cuff rings on the forearms, rigid gloves, smoothed
  shoulders, the chain on the body) carry the raise without a shoulder or armpit wedge; the rig has no clavicle bone.

## 0.8.7 (skins branch)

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

## 0.8.6 (skins branch)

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

## 0.8.5 (skins branch)

- Pocket Watch: its own Select. He presents his watch face, the right hand coming up palm-up beside it, while the
  dial's hands put on a show: they spin forward three-odd turns, speeding up, then snap back onto 12 with a small
  overshoot (ClockHandsMotion.Show); the head bobs with the spin and nods on the snap, then a short gentleman's bow
  with the hand to the chest and the other arm swept out low. The hands tick on from 12:00 afterwards.
- Cuckoo Clock: the Select is now a quick Schuhplattler on a bouncy beat (2.3 s): both hands slap the thighs, a clap,
  the left knee comes up high and the left hand slaps it, the same on the right, the left heel kicks up behind and
  the left hand reaches back to it, then a hop and a stomp with a clap, when the bird pops out and calls. His arms
  are short, so each hand slaps the knee or heel on its own side, never across the body.

## 0.8.4 (skins branch)

- Pocket Watch: the gold cuff rings ride wholly on the forearms. The first rig had put each ring's inner rim, which
  lies against the coat, on the body, so a raised arm pulled the cuff out into a long gold stripe along the sleeve.
  The watch chain over the right shoulder stays on the body, and the weights round each shoulder are smoothed, so
  no gold shard opens there either (tools/blender/skins/weight_cleanup.py rules `cuff` and `shoulder`).
- Cuckoo Clock: a bigger, snappier bird dance on Select: beaks snapping at chest height, fists at the armpits flung
  out to the sides on each wing flap, a deeper knee bend with a wider hip wiggle, and a dip, clap and hop at the end.
  The elbows stay at least 2.6 cm below the shoulders.

## 0.8.3 (skins branch)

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

## 0.8.2 (skins branch)

- Select screen: the three skins no longer stretch a sleeve and the coat or vest panel beside it into a wedge. Their
  MenuIdle and Select clips (own copies in each skin's .hga; Horatio's own clips are unchanged) keep the clock-hand
  arm swing but hold the elbows below shoulder height; the forearms keep most of their raise, so the hands still go
  up like clock hands. tools/blender/skins/menuidle_lower.py, run on the rigged blend before export_hga.py.

## 0.8.1 (skins branch)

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

## 0.8.0 (skins branch)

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

## 0.7.13

- Borrowed Time (Horatio's starting spell) gets its look, built the way vanilla builds its attacks: a solid painted
  frame with a glowing magic field inside and small extras.
  - Over a clocked enemy: a small pocket watch (Stefan's Meshy model, about 2.5k triangles) in the Sawblade's lit
    material, its bright edges glowing gold (an emission map times HDR gold, like the Sawblade and the Dice). Inside,
    a glowing Dice-style pie of the time left with the Sawblade's swirl scrolling over it; it drains clockwise behind a
    thick brass hand and turns gold, then orange at 50 %, then red once the burst will kill. A faint Orb-style halo
    behind it. It pops in with sparks and a tick, jumps on every banked hit, and wobbles and ticks faster once lethal.
  - The bolt is a spinning cog (Stefan's Meshy cog) with the same glowing field in its gap, a rotational smear and a
    sand trail; on a hit, a white-gold flash and the cog shrinking into the enemy, with a click.
  - The burst: a glowing crack down the case, then it splits in two with shards and the gear flies out; a thin gold
    ring races over the ground, gold sparks, a "ding", a 50 ms hit-stop on that enemy, and a very small screen shake
    for big bursts of your own.
  - New settings: BorrowedTime.Visual WatchSize, FrameMaterial (Meshy / Sawblade) and FieldStyle (DiceSwirl / Dice /
    Swirl); BorrowedTime Sounds, PinSound, HitSound, TickSound and BurstSound.
  - Host only for now: other players don't see the watches yet.
- Debug: Ctrl+B (pin watches on the 6 nearest enemies) now also saves screenshots 0.2, 1.5 and 2.9 s later.

## 0.7.12

- Last Grain has a new look, "brass dial over sepia" (Stefan's pick D), now the default (Visual.DialStyle = BrassSepia;
  configs still on the old "Game" default move to it; Classic brings back the glowing dial):
  - the ground inside turns an aged-photo sepia (a multiply plus an alpha-blended sepia tone, noise-mottled; the grass
    stays visible), with a soft 0.2 m edge;
  - a near-flat painted brass frame (the Sawblade's own gold material, dark outline, painted light and shade bands, a
    thin inner ring), the game's brushy MagicCircleEdge only on the frame, 12 chunky lozenge markers, one long hand
    with a counterweight and a spade tip trailing a soft wedge, and sand orbiting backwards. Nothing violet any more.
- New beats: 0.3 s anticipation (sand drawn into the hourglass, the inside darkens), an impact (white-gold flash on the
  glass, a shockwave, a small screen shake and a short rumble), the dial popping in with an overshoot, a tick every
  second (the hand jumps 30 degrees backwards), and a release in the last second (the hand races back, the dial
  shrinks into Horatio, an end flash and shake).
- Sounds from the game's own banks, picked by words and logged: activation (bell spawn), ticks (timer tick; the final
  seconds' variant in the last 3 s), the end (bell detonate). Other players' bubbles play at half volume and never shake
  or rumble your screen or controller.
- Slowed enemies: sepia sand and six motes circling their feet.
- New settings: Visual.SepiaStrength (0.7), Feel.ScreenShake, Feel.Sounds, Feel.Haptics, Feel.Snapshot (off),
  Feel.ActivationSound / TickSound / FinalTickSound / EndSound / SnapshotSound.
- For Borrowed Time later: LastGrainSystem.LastGrainEnded fires on every peer when a bubble closes.
- Debug: Ctrl+G now saves screenshots 0.1, 0.4, 0.6, 2, 3, 5.5 and 6.1 s into the bubble.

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
