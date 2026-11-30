namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UnityEngine.VFX;

/// <summary>
/// Borrowed Time's bolt is a spinning painted gold cogwheel. A postfix on
/// <c>ProjectileSpell.GetProjectileInstance(Vector3, ElementType)</c> (where the host spell takes a projectile from
/// its pool) marks every projectile a Horatio fires: all of the Orb's own visuals on it (mesh renderers, particle
/// renderers, VFX graphs) are hidden, and a procedural cogwheel (<see cref="Shapes.Gear"/>) painted with the Sawblade's own
/// gold material (solid and lit like every vanilla projectile core; UVs from <see cref="Shapes.GearUv"/>) is shown in their place. The game's trail renderers stay. Because the projectile's
/// own setup can switch its visuals back on after we got it, <see cref="Tick"/> hides them again every frame while the
/// bolt is ours. A pooled projectile that later goes to another player's Orb gets its visuals back.
/// 0.7.0 drew the gear with the Orb's glow material at 1.2 m, which just looked like the Orb again.
/// </summary>
internal static class ProjectileLook
{
    private const string Label = "ProjectileSpell.GetProjectileInstance(Vector3, ElementType)";
    private const string GearName = "HourglassMage_Gear";

    private sealed class Look
    {
        public GameObject Projectile = null!;
        public Transform Gear = null!;
        public MeshRenderer? Body;
        public readonly List<Renderer> Renderers = new();
        public readonly List<Behaviour> Effects = new();
        public bool Ours;
        public float Spin;
        public float Born;
        public readonly Dictionary<int, GameObject> Trails = new(); // the vanilla Sawblade trail per element (BoltTrail)
        public Material? FieldMat, SwirlMat, SmearMat, RimMat, HotMat;
        public Color Core1, Core2; // 0.9.14: the vanilla core's colours, flickered every frame
        public MeshRenderer? Glow;  // 0.9.15: the Magic Missile's (Orb's) soft additive glow behind the cog
        public Color GlowColour;
        public bool VanillaCore;
        public float Seed;
        public int Element = -1;
        public bool ClearTrail;
        public ulong Owner; // a pooled bolt: clear its trail again once the game has placed it
    }

    private static readonly Dictionary<IntPtr, Look> Looks = new();
    private static Mesh? _gearMesh;
    private static Material? _body;
    private static bool _bodyIsGame;
    private static float _nextBodyTry;
    private static int _logged;

    public static void Install(Harmony harmony)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var method = typeof(ProjectileSpell).GetMethod(nameof(ProjectileSpell.GetProjectileInstance), flags, null,
                new[] { typeof(Vector3), typeof(ElementType) }, null);
            if (method == null || !NativeCode.CanPatch(method, Label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {Label}; bolts keep the host spell's look.");
                return;
            }

            harmony.Patch(method, postfix: new HarmonyMethod(AccessTools.Method(typeof(ProjectileLook), nameof(Postfix))));
            ModLog.Step($"Borrowed Time: patched {Label} ({why})");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label}: {ex.Message}");
        }
    }

    private static void Postfix(ProjectileSpell __instance, ProjectileController __result, ElementType element)
    {
        if (__result == null || __instance == null) return;
        if (VisualSelfTest.DebugElement is { } forced) element = (ElementType)forced;
        try
        {
            bool ours = __instance.SpellType == Horatios.Host && Horatios.IsHoratio(__instance.OwnerClientId);
            Looks.TryGetValue(__result.Pointer, out var look);
            if (look != null && (look.Gear == null || look.Gear.WasCollected)) look = null;
            if (!ours && look == null) return;
            look ??= Create(__result.gameObject, __result.Pointer);
            look.Ours = ours;
            look.Owner = __instance.OwnerClientId;
            if (ours)
            {
                look.Born = Time.time; // launch squash
                Colour(look, element);
                look.ClearTrail = true;
                // Haste: one throw at a teammate per cast (a Burst's several bolts count once)
                if (Time.time - LastCastAt(look.Owner) > 0.5f)
                {
                    Casts[look.Owner] = Time.time;
                    WoundUpgrades.OnCast(look.Owner, __instance.transform.position, element, ElementColorsGame.For(element));
                }
                BoltTrail.Show(look.Projectile.transform, element, ElementColorsGame.For(element), look.Trails);
            }

            if (ours) Hide(look);
            else Restore(look);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-look", ex, Time.unscaledTime, 30f);
        }
    }

    private static readonly Dictionary<ulong, float> Casts = new();

    private static float LastCastAt(ulong owner) => Casts.TryGetValue(owner, out var t) ? t : -10f;

    /// <summary>Self-test: the spin angle of the youngest flying bolt of ours (degrees), or -1.</summary>
    public static float DebugSpin()
    {
        float best = -1f, born = float.MinValue;
        foreach (var look in Looks.Values)
            if (look.Ours && look.Projectile != null && !look.Projectile.WasCollected && look.Projectile.activeInHierarchy && look.Born > born)
            {
                born = look.Born;
                best = look.Spin;
            }

        return best;
    }

    /// <summary>True while one of our bolts is flying and between <paramref name="min"/> and <paramref name="max"/> s old.</summary>
    public static bool BoltInFlight(float min, float max)
    {
        float now = Time.time;
        foreach (var look in Looks.Values)
            if (look.Ours && look.Projectile != null && !look.Projectile.WasCollected && look.Projectile.activeInHierarchy &&
                now - look.Born >= min && now - look.Born <= max)
                return true;
        return false;
    }

    private static Look Create(GameObject projectile, IntPtr key)
    {
        var look = new Look { Projectile = projectile };
        foreach (var r in projectile.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r.TryCast<TrailRenderer>() != null) continue; // trails stay: the game's own streak
            look.Renderers.Add(r);
        }

        try
        {
            foreach (var v in projectile.GetComponentsInChildren<VisualEffect>(true))
                if (v != null)
                    look.Effects.Add(v);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-vfx", $"Borrowed Time: couldn't look for VFX graphs on the bolt ({ex.Message}).");
        }

        // the gear: a holder we turn flat and spin, with the painted gear in it
        var holder = new GameObject(GearName);
        holder.transform.SetParent(projectile.transform, false);
        float size = SpellConfig.BoltSize.Value;
        float lossy = Mathf.Max(0.0001f, projectile.transform.lossyScale.x);
        holder.transform.localScale = Vector3.one * (size / 2f / lossy);
        // the vanilla stack (like the Sawblade): the solid painted cog (Stefan's Meshy cog, or the code gear), the
        // Sawblade's energy core in its hole and between its spokes, a faint rim swirl as a rotational smear, sparks
        var meshy = FrameMeshes.Get(FrameMeshes.CogName);
        look.Body = Part(holder.transform, "Body", meshy != null ? FrameMeshes.Material(FrameMeshes.CogName) : Body(), 1f, 0f, meshy);
        float hole = meshy != null ? FrameMeshes.CogHole : 0.3f;
        var field = MeshBuild.New("HourglassMage_CogField");
        MeshBuild.Swirl(field, Solids.Swirl(0f, hole, 1f, 0f, 32, 3));
        look.Seed = UnityEngine.Random.value * 100f;
        if (SpellConfig.BoltVanillaCore.Value)
        {
            // 0.9.14 (Stefan: the basic attack lacked the vanilla spells' see-through, moving inside): the Sawblade's own
            // CenterEffect: its VfxSwirl mesh with a SawBlade_Core MagicCone material (alpha-blended, a noise scrolling
            // through a gradient at _animate_Speed (0, 1.5)), in the hole; recoloured per element in Colour()
            var core = SpellMaterials.Energy("CogCore", SpellMaterials.CoreName, 3001, out _);
            look.FieldMat = core;
            look.VanillaCore = true;
            var swirlMesh = GameVfx.FindMesh("VfxSwirl");
            if (swirlMesh != null)
            {
                // VfxSwirl is 2.1 across in its XY: its outer edge on the hole's
                var t = MeshBuild.Part(holder.transform, "Core", swirlMesh, core, new Vector3(0f, 0f, -0.006f));
                float k = hole / 1.05f * 1.04f;
                t.localScale = new Vector3(k, k, 1f);
            }
            else MeshBuild.Part(holder.transform, "Core", field, core, new Vector3(0f, 0f, -0.006f));

            // 0.9.15 (Stefan names Magic Missile too): the vanilla Orb's "Glow", a Default-Particle quad on an additive
            // UniversalParticleLit material 1.95x the orb, in the element's colour; behind the cog, flickering with the core
            var gq = Fx.Primitive(PrimitiveType.Quad, "MissileGlow", holder.transform, null);
            gq.transform.localPosition = new Vector3(0f, 0f, 0.03f);
            gq.transform.localScale = new Vector3(2.4f, 2.4f, 1f);
            look.Glow = gq.GetComponent<MeshRenderer>();
        }
        else
        {
            var fm = Field.Create("CogField", 3001);
            look.FieldMat = fm;
            Field.Set(fm, (1f, 0.82f, 0.30f), 1.5f, 1f);
            MeshBuild.Part(holder.transform, "Field", field, fm, Vector3.zero);
            var fo = Field.Overlay("CogFieldSwirl", 3002);
            look.SwirlMat = fo;
            if (fo != null)
            {
                Field.Set(fo, (1f, 0.82f, 0.30f), 1.5f, Field.OverlayFade);
                MeshBuild.Part(holder.transform, "FieldSwirl", field, fo, new Vector3(0f, 0f, -0.01f));
            }
        }
        // the hot centre of the gap field (soft additive glow) and a VfxSwirlRim-style ring around the cog
        var hotMat = SpellMaterials.Halo("CogHot", Color.white, 3004);
        look.HotMat = hotMat;
        var hot = Fx.Primitive(PrimitiveType.Quad, "Hot", holder.transform, hotMat);
        hot.transform.localPosition = new Vector3(0f, 0f, -0.02f);
        hot.transform.localScale = new Vector3(hole * 1.6f, hole * 1.6f, 1f);
        var rim = MeshBuild.New("HourglassMage_CogRim");
        MeshBuild.Swirl(rim, Solids.Swirl(0.98f, 1.3f, 1f, 0f, 64, 2));
        var rm = SpellMaterials.Energy("CogRim", SpellMaterials.RimSwirlName, 3002, out _);
        look.RimMat = rm;
        MeshBuild.Part(holder.transform, "Rim", rim, rm, new Vector3(0f, 0f, 0.005f));
        var smear = MeshBuild.New("HourglassMage_CogSmear");
        MeshBuild.Swirl(smear, Solids.Swirl(0.9f, 1.25f, 1f, 0f, 48, 2));
        var sm = SpellMaterials.Energy("CogSmear", SpellMaterials.RimSwirlName, 3003, out _);
        look.SmearMat = sm;
        SpellMaterials.SetEnergy(sm, new Color(2.4f, 1.7f, 0.3f, 1f), new Color(1f, 0.8f, 0.3f, 1f), 1f, WoundMath.SmearFade(SpellConfig.BoltSpin.Value));
        MeshBuild.Part(holder.transform, "Smear", smear, sm, Vector3.zero);
        look.Gear = holder.transform;
        Looks[key] = look;
        if (_logged++ < 3)
        {
            var names = new List<string>();
            foreach (var r in look.Renderers) names.Add($"{r.gameObject.name}:{r.GetIl2CppType().Name}");
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: cogwheel bolt on '{projectile.name}' ({size:0.##} m); hiding {look.Renderers.Count} renderer(s) [{string.Join(", ", names)}] and {look.Effects.Count} VFX graph(s)."));
        }

        return look;
    }

    private static MeshRenderer Part(Transform holder, string name, Material? mat, float scale, float z, Mesh? mesh = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(holder, false);
        go.transform.localScale = new Vector3(scale, scale, 1f);
        go.transform.localPosition = new Vector3(0f, 0f, z);
        go.AddComponent<MeshFilter>().sharedMesh = mesh ?? GearMesh();
        var mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        if (mat != null) mr.sharedMaterial = mat;
        return mr;
    }

    private static void Hide(Look look)
    {
        // the painted material may only have loaded after this bolt was made
        var body = FrameMeshes.Get(FrameMeshes.CogName) != null ? FrameMeshes.Material(FrameMeshes.CogName) : Body();
        if (look.Body != null && body != null && look.Body.sharedMaterial != body) look.Body.sharedMaterial = body;
        foreach (var r in look.Renderers)
            if (r != null && r.enabled)
                r.enabled = false;
        foreach (var e in look.Effects)
            if (e != null && e.enabled)
                e.enabled = false;
        if (!look.Gear.gameObject.activeSelf) look.Gear.gameObject.SetActive(true);
    }

    private static void Restore(Look look)
    {
        foreach (var r in look.Renderers)
            if (r != null)
                r.enabled = true;
        foreach (var e in look.Effects)
            if (e != null)
                e.enabled = true;
        look.Gear.gameObject.SetActive(false);
        BoltTrail.Hide(look.Trails);
    }

    /// <summary>
    /// Every frame: keeps the Orb's visuals off on our bolts and spins the gears (flat to the ground, turning about the
    /// vertical axis like a thrown sawblade, 2 turns a second).
    /// </summary>
    public static void Tick(float dt)
    {
        if (Looks.Count == 0) return;
        List<IntPtr>? dead = null;
        foreach (var kv in Looks)
        {
            var look = kv.Value;
            if (look.Projectile == null || look.Projectile.WasCollected || look.Gear == null || look.Gear.WasCollected)
            {
                (dead ??= new List<IntPtr>()).Add(kv.Key);
                continue;
            }

            if (!look.Ours || !look.Projectile.activeInHierarchy) continue;
            Hide(look);
            if (look.ClearTrail)
            {
                // GetProjectileInstance runs before the game moves the pooled bolt to its new start: clear once more
                // after that, so no streak runs from where it flew last
                look.ClearTrail = false;
                BoltTrail.Clear(look.Trails);
            }
            look.Spin = (look.Spin + SpellConfig.BoltSpin.Value * dt) % 360f;
            if (look.VanillaCore)
            {
                // the vanilla spells' flicker over the shader's own scroll; 0.9.16: +-30 % on stretched Perlin noise at
                // 4 Hz (was +-15 % at 6 Hz on raw noise: too faint to see)
                float f = CogRim.Flicker(Mathf.PerlinNoise(Time.time * CogRim.FlickerHz, look.Seed), CogRim.CoreFlicker);
                SpellMaterials.SetEnergy(look.FieldMat, look.Core1, look.Core2, f, 0.9f);
                var gm = look.Glow != null && look.Glow.enabled ? look.Glow.sharedMaterial : null;
                if (gm != null)
                {
                    float ga = Mathf.Clamp01(look.GlowColour.a * f);
                    var gcol = new Color(look.GlowColour.r, look.GlowColour.g, look.GlowColour.b, ga);
                    if (gm.HasProperty("_BaseColor")) gm.SetColor("_BaseColor", gcol);
                    if (gm.HasProperty("_Color")) gm.SetColor("_Color", gcol);
                }
            }
            look.Gear.rotation = Quaternion.Euler(0f, look.Spin, 0f) * Quaternion.Euler(90f, 0f, 0f);
            float lossy = Mathf.Max(0.0001f, look.Projectile.transform.lossyScale.x);
            look.Gear.localScale = Vector3.one * (SpellConfig.BoltSize.Value / 2f / lossy * WoundMath.Squash(Time.time - look.Born));
        }

        if (dead != null)
            foreach (var k in dead)
                Looks.Remove(k);
    }

    // The Sawblade's own painted gold material (opaque, lit, PlantSpell), like every vanilla projectile core. Until the
    // game has it in memory a plain gold stands in; the first bolt after it loads switches to the real one.
    private static Material? Body()
    {
        if (_body != null && (_bodyIsGame || Time.realtimeSinceStartup < _nextBodyTry)) return _body;
        _nextBodyTry = Time.realtimeSinceStartup + 5f;
        var m = SpellMaterials.Sawblade("BT_GearBody", 2000);
        bool game = m != null && m.shader != null && m.shader.name.Contains("PlantSpell");
        if (_body == null || game)
        {
            if (_body != null && _body != m) UnityEngine.Object.Destroy(_body);
            _body = m;
            _bodyIsGame = game;
        }
        else if (m != null) UnityEngine.Object.Destroy(m); // another fallback copy: not needed

        return _body;
    }

    /// <summary>The cast's element on the cog's magic: field, swirl, smear (the painted body stays gold; the trail is BoltTrail's).</summary>
    private static void Colour(Look look, ElementType element)
    {
        if (look.Element == (int)element) return;
        look.Element = (int)element;
        var c = ElementColorsGame.For(element);
        var b = c.Base;
        if (look.VanillaCore)
        {
            // the vanilla Sawblade core of this element when the game has one (its exact colours), else the look's own
            var (c1, c2, from) = VanillaCore(element, c);
            look.Core1 = c1;
            look.Core2 = c2;
            if (look.Glow != null)
            {
                var (gm, gc, gfrom) = MissileGlow(element, c);
                if (gm != null) look.Glow.sharedMaterial = gm;
                look.GlowColour = gc;
                look.Glow.enabled = gm != null;
                if (_loggedCores.Contains((int)element) == false)
                    ModLog.Info($"Borrowed Time: flying cog glow for {element}: {gfrom}.");
            }
            SpellMaterials.SetEnergy(look.FieldMat, c1, c2, 1f, 0.9f);
            if (_loggedCores.Add((int)element))
                ModLog.Info($"Borrowed Time: flying cog core for {element}: {from} (_Color1 {c1}, _Color2 {c2}).");
        }
        else
        {
            Field.Set(look.FieldMat, (b.R, b.G, b.B), 1.1f, 1f);
            Field.SetSwirl(look.SwirlMat, c.Swirl1.Normalized(), c.Swirl2.Normalized(0.7f), 1f, 0.5f);
        }
        // a small centre highlight only, in the element's own colour (0.7.20 review: Default's hole read cream)
        var h = c.Base.Lerp(new Rgb(1f, 1f, 1f), 0.35f);
        SpellMaterials.SetColor(look.HotMat, new Color(h.R * 0.2f, h.G * 0.2f, h.B * 0.2f, 0.2f));
        // the rim ring (0.98-1.3x) at about 85 % of the vanilla swirl's brightness: it carries the element colour at game
        // distance (0.7.19 self-test: at 60 % and 1.2x the cogs still read gold)
        SpellMaterials.SetEnergy(look.RimMat, ElementColorsGame.ToColor(c.Swirl1), ElementColorsGame.ToColor(c.Swirl2), 0.85f, 0.7f);
        SpellMaterials.SetEnergy(look.SmearMat, ElementColorsGame.ToColor(c.Swirl1), ElementColorsGame.ToColor(c.Swirl2.Normalized()), 1f, WoundMath.SmearFade(SpellConfig.BoltSpin.Value));
    }

    private static readonly HashSet<int> _loggedCores = new();

    /// <summary>
    /// The core colours for <paramref name="element"/>: the element's own vanilla Sawblade variant's CenterEffect
    /// material (SawBlade_Core_*: _Color1 HDR, _Color2) when the element has one, else from the look (Earth, Air, the
    /// Elements mod's pairs): the swirl colour as the bright end, the field as the base, kept under clipping.
    /// </summary>
    private static (Color C1, Color C2, string From) VanillaCore(ElementType element, ElementColors look)
    {
        try
        {
            int v = (int)element;
            if (v == 0 || ElementLook.Split(v).HasValue)
            {
                var box = CharacterInfoDisplay.GetSpellData(SpellType.Sawblade)?.Configuration?.PrefabContainer;
                var prefab = box != null ? box.GetPrefab(element) : null;
                if (prefab != null)
                    foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    {
                        var m = r != null ? r.sharedMaterial : null;
                        if (m == null || r.gameObject.name != "CenterEffect" || !m.HasProperty("_Color1")) continue;
                        return (m.GetColor("_Color1"), m.HasProperty("_Color2") ? m.GetColor("_Color2") : m.GetColor("_Color1"), $"the game's '{m.name}'");
                    }
            }
        }
        catch (Exception)
        {
            // fall through to the look's colours
        }

        var s = look.Swirl1.Normalized(2f);
        var f = look.Base.Normalized();
        return (new Color(s.R, s.G, s.B, 0f), new Color(f.R, f.G, f.B, 0f), "the element's look (no vanilla Sawblade core)");
    }

    private static readonly Dictionary<int, Material?> GlowMats = new();

    /// <summary>
    /// The Magic Missile (Orb) glow for <paramref name="element"/>: a copy of that element's vanilla Orb "Glow" material
    /// (additive, Default-Particle, its own colour) when the element has an Orb variant whose glow has a colour, else
    /// the Default glow tinted with the look's halo colour (kept under 1 per channel). One copy per element.
    /// </summary>
    private static (Material? Mat, Color Colour, string From) MissileGlow(ElementType element, ElementColors look)
    {
        int v = (int)element;
        Material? src = null;
        try
        {
            var box = CharacterInfoDisplay.GetSpellData(SpellType.Orb)?.Configuration?.PrefabContainer;
            foreach (var e in new[] { element, ElementType.None })
            {
                if (e != ElementType.None && !ElementLook.Split(v).HasValue && v != 0) continue;
                var prefab = box != null ? box.GetPrefab(e) : null;
                if (prefab == null) continue;
                foreach (var r in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    if (r != null && r.gameObject.name == "Glow" && r.sharedMaterial != null)
                    {
                        src = r.sharedMaterial;
                        break;
                    }

                if (src != null) break;
            }
        }
        catch (Exception)
        {
            src = null;
        }

        if (src == null) return (null, Color.clear, "none (no Orb glow in memory)");
        if (!GlowMats.TryGetValue(v, out var m) || m == null)
        {
            m = new Material(src) { name = src.name + "_HourglassCog" };
            m.hideFlags = HideFlags.HideAndDontSave;
            GlowMats[v] = m;
        }

        // the game's colour when it is one (not white/black/grey), else the element's halo
        var g = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : Color.white;
        var gr = new Rgb(g.r, g.g, g.b);
        bool own = ElementLook.Usable(gr) && (v == 0 || ElementLook.Split(v).HasValue);
        var hc = own ? gr.Normalized() : look.Halo.Normalized();
        float alpha = 0.55f;
        return (m, new Color(hc.R, hc.G, hc.B, alpha), own ? $"the game's '{src.name}' {gr}" : $"'{src.name}' tinted {hc}");
    }

    private static Mesh GearMesh()
    {
        if (_gearMesh != null) return _gearMesh;
        var (pos, nor, tris) = Shapes.Gear(8, 0.72f, 1f, 0.3f, 0.3f);
        var uvs = Shapes.GearUv(pos, 0.3f, 1f, 0.15f);
        int n = pos.Length / 3;
        var v = new Il2CppStructArray<Vector3>(n);
        var nn = new Il2CppStructArray<Vector3>(n);
        var uv = new Il2CppStructArray<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
            nn[i] = new Vector3(nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]);
            uv[i] = new Vector2(uvs[i * 2], uvs[i * 2 + 1]);
        }

        var m = new Mesh { name = "HourglassMage_Gear" };
        m.hideFlags = HideFlags.HideAndDontSave;
        m.vertices = v;
        m.normals = nn;
        m.uv = uv;
        m.triangles = (Il2CppStructArray<int>)tris;
        m.RecalculateBounds();
        return _gearMesh = m;
    }
}
