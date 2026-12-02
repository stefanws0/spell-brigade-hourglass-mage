namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;

/// <summary>
/// 0.9.17 (Stefan: the thrown cog and the cog on an enemy must be the same model with the same look, and its yellow
/// overlay must read like the buzzsaw's): ONE cog, built here for both. Its layers are the vanilla Sawblade's, in the
/// same proportions to the body (Sawblade_Default, AssetRipper crawl): the painted body spins (the Sawblade's Blades,
/// 1.96 across, radius 0.98); the energy core (CenterEffect: VfxSwirl mesh 2.1 across at 0.5143, a SawBlade_Core
/// MagicCone material) and the energy swirl round the rim (Edge: VfxSwirlRim mesh 2.1 across at 1.272, a
/// Sawblade_Swirl MagicCone material) stay still while their shaders scroll, as the Sawblade's do; both are copies of
/// the element's own vanilla Sawblade materials (Earth, Air and other non-vanilla elements: the Default's, recoloured).
/// On top, the element's edge on the tooth tips (<see cref="CogRim.Tips"/>). Nothing else: no Orb glow, no hot centre,
/// no smear, no ring of our own. The root lies in its XY plane at radius 1, its front (-Z) up; the caller places and
/// scales it (the thrown cog: <see cref="SpellConfig.BoltSize"/>; the stuck one: 0.5 to 1 m with the fill).
/// </summary>
internal sealed class CogVisual
{
    /// <summary>The vanilla Sawblade's blade radius (its Blades mesh is 1.96 across).</summary>
    public const float BladeRadius = 0.98f;

    /// <summary>The vanilla core's and rim swirl's radii in blade radii: VfxSwirl / VfxSwirlRim (1.05) x 0.5143 / 1.272.</summary>
    public const float CoreRatio = 1.05f * 0.5143f / BladeRadius, SwirlRatio = 1.05f * 1.272f / BladeRadius;

    /// <summary>How much brighter than the vanilla's our rim swirl is drawn (its wisps are small on a cog).</summary>
    public const float SwirlBoost = 4.5f;

    /// <summary>0.9.18: how much brighter than the vanilla's our core is drawn.</summary>
    public const float CoreBoost = 1.3f; // round 14: with the second layer, 1.6 clipped Ice's middle to white // round 6 review: the rim glow measured 3-6x weaker than the buzzsaw's at 1.6

    public readonly Transform Root, Spin;
    public float HalfDepth { get; } = 0.06f;
    public int Element { get; private set; } = -1;
    private readonly MeshRenderer? _coreR, _core2R, _swirlR;
    private Material? _core, _swirl;
    private readonly Material? _edge, _cap;
    private Color _c1, _c2;
    private Rgb _edgeColour;
    private bool _warm;
    private readonly float _seed = UnityEngine.Random.value * 100f;
    private static Mesh? _edgeMesh, _gearMesh;
    private static Texture2D? _edgeTex;
    private static Material? _gearBody;
    private static readonly HashSet<string> Logged = new();

    public CogVisual(Transform parent, string name)
    {
        var go = new GameObject(name);
        Root = go.transform;
        Root.SetParent(parent, false);
        CogGuard.Register(this, name);
        Spin = new GameObject("Spin").transform;
        Spin.SetParent(Root, false);
        var meshy = FrameMeshes.Get(FrameMeshes.CogName);
        if (meshy != null)
        {
            Keep(_bodyR, MeshBuild.Part(Spin, "Body", meshy, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero));
            HalfDepth = Mathf.Clamp(meshy.bounds.extents.z, 0.01f, 0.5f);
            _edgeMesh ??= EdgeMesh(meshy);
            _edgeTex ??= EdgeTexture();
            _edge = GameVfx.Glow("CogTeethEdge", _edgeTex, Color.white, Color.white, 3003)
                    ?? Fx.TexturedMaterial("HourglassMage_CogTeethEdge", _edgeTex, Color.white, 3003);
            // round 9 review: the glow material adds its colour onto the brass (blue + orange read lavender): an unlit,
            // alpha-blended cap in the element colour under it covers the brass, so the tips show the element's true hue
            _cap = Fx.TexturedMaterial("HourglassMage_CogTeethCap", _edgeTex, Color.white, 3002);
            if (_edgeMesh != null && _cap != null) Keep(_bodyR, MeshBuild.Part(Spin, "TeethCap", _edgeMesh, _cap, new Vector3(0f, 0f, -HalfDepth - 0.003f)));
            if (_edgeMesh != null && _edge != null) Keep(_bodyR, MeshBuild.Part(Spin, "TeethEdge", _edgeMesh, _edge, new Vector3(0f, 0f, -HalfDepth - 0.006f)));

            // 0.9.20 (review: the Default cog is gold on gold against Horatio's hat and yellow mobs): a thin dark outline
            // just outside the whole silhouette, gaps included (the element colour stays on the tips)
            _outlineMesh ??= OutlineMesh();
            _outline ??= Fx.TexturedMaterial("HourglassMage_CogOutline", null, new Color(0.05f, 0.03f, 0.015f, 1f), 3005); // review r1: no outline showed at 3001 (the swirl/glow at 3002+ washed it): drawn after them, solid
            if (_outlineMesh != null && _outline != null) Keep(_bodyR, MeshBuild.Part(Spin, "Outline", _outlineMesh, _outline, new Vector3(0f, 0f, -HalfDepth - 0.001f)));

            // 0.9.20 (review: the spin direction should read at a glance): one pale rivet on the rim ring, turning with
            // the body, the one thing on the cog that isn't symmetric
            _rivet ??= Fx.TexturedMaterial("HourglassMage_CogRivet", TextureFiles.Texture("Grain.png"), new Color(1f, 1f, 1f, 1f), 3004); // round 1: pale gold vanished into the brass
            if (_rivet != null)
            {
                var rv = Fx.Primitive(PrimitiveType.Quad, "Rivet", Spin, _rivet);
                rv.transform.localPosition = new Vector3(0f, 0.79f, -HalfDepth - 0.007f);
                rv.transform.localScale = new Vector3(0.34f, 0.34f, 1f); // review r1: 1.5 % of the diameter didn't read; the soft dot's core ~8 %
                var mr = rv.GetComponent<MeshRenderer>();
                if (mr != null) _cueR.Add(mr);
            }
        }
        else
        {
            Keep(_bodyR, MeshBuild.Part(Spin, "Body", GearMesh(), GearBody(), Vector3.zero));
        }

        // the vanilla core and rim swirl: still (only the body turns), in the Sawblade's proportions
        var coreMesh = GameVfx.FindMesh("VfxSwirl");
        if (coreMesh != null)
        {
            // round 14 review: the vanilla core scrolls radially (its _animate_Speed is along V), so mirroring alone left
            // it still while the body turned: both core layers ride on the spinning body, turning with the cog
            var t = MeshBuild.Part(Spin, "Core", coreMesh, null, new Vector3(0f, 0f, -0.006f));
            // 0.9.17 round 1: the vanilla core fills the blade's ring (its inner edge is about 0.55 of the tips): ours
            // fills our cog's hole the same way
            // round 8: at 1.02 its bright edge showed as a line on the inner rim; 0.9.18 (Stefan: stronger middle): 1.0
            float k = (meshy != null ? FrameMeshes.CogHole : CoreRatio) * 1.0f / 1.05f;
            // 0.9.18 (Stefan: the buzzsaw's scroll turns clockwise while our cog turns the other way, so the motion
            // cancels out): mirrored on X, so the core's scroll turns WITH the cog (its material draws both faces)
            t.localScale = new Vector3(k, k, 1f); // spin check: mirrored, its own turning scroll cancelled the body's turn
            _coreR = t.GetComponent<MeshRenderer>();
            // 0.9.18 round 13 (x1.6 colour left the middle as faint as before: its coverage is the shader's mask and
            // noise, not the colour): a second layer of the same core, turned 60 degrees and a little smaller, so the
            // middle is visibly denser and still see-through
            var t2 = MeshBuild.Part(Spin, "Core2", coreMesh, null, new Vector3(0f, 0f, -0.007f));
            t2.localRotation = Quaternion.Euler(0f, 0f, 60f);
            t2.localScale = new Vector3(k * 0.94f, k * 0.94f, 1f);
            _core2R = t2.GetComponent<MeshRenderer>();
        }

        var swirlMesh = GameVfx.FindMesh("VfxSwirlRim");
        if (swirlMesh != null)
        {
            // spin check: on Root, only its own scroll moved it (against the stuck cog's turn): it rides the body too
            var t = MeshBuild.Part(Spin, "Swirl", swirlMesh, null, Vector3.zero);
            float k = SwirlRatio / 1.05f;
            // spin check: its own scroll turns clockwise on screen at about 370 deg/s, faster than the body; every cog
            // turns counter-clockwise, so the swirl alone is mirrored: its scroll then turns counter-clockwise too
            t.localScale = new Vector3(-k, k, 1f);
            _swirlR = t.GetComponent<MeshRenderer>();
        }
    }

    /// <summary>The element's look: copies of its vanilla Sawblade core and swirl, and its tooth-tip edge colour.</summary>
    public void SetElement(ElementType element, ElementColors look)
    {
        if (Element == (int)element) return;
        Element = (int)element;
        int v = (int)element;
        bool vanilla = v == 0 || ElementLook.Split(v).HasValue;
        _core = Swap(_coreR, _core, "CenterEffect", SpellMaterials.CoreName, element, vanilla, 3001, out var coreFrom);
        if (_core2R != null) _core2R.sharedMaterial = _core;
        _swirl = Swap(_swirlR, _swirl, "Edge", SpellMaterials.RimSwirlName, element, vanilla, 3002, out var swirlFrom);
        // 0.9.17 round 1: the swirl's material culls back faces (_Cull 2) and ours never showed: both sides
        if (_swirl != null && _swirl.HasProperty(Props.Id("_Cull"))) _swirl.SetFloat(Props.Id("_Cull"), 0f);
        if (!vanilla)
        {
            // no vanilla Sawblade for this element: the Default's, in the look's colours at the vanilla HDR levels
            var s = look.Swirl1.Normalized();
            var s2 = look.Swirl2.Normalized();
            var b = look.Base.Normalized();
            SetColours(_core, new Color(s.R * 2f, s.G * 2f, s.B * 2f, 0f), new Color(b.R, b.G, b.B, 0f));
            SetColours(_swirl, new Color(s.R * 3f, s.G * 3f, s.B * 3f, 0f), new Color(s2.R * 3f, s2.G * 3f, s2.B * 3f, 0f));
        }

        // 0.9.17 round 5: at a cog's size the vanilla swirl's wisps read faint next to the buzzsaw's: x1.6 (HDR)
        var w1 = Get(_swirl, "_Color1");
        var w2 = Get(_swirl, "_Color2");
        SetColours(_swirl, new Color(w1.r * SwirlBoost, w1.g * SwirlBoost, w1.b * SwirlBoost, w1.a), new Color(w2.r * SwirlBoost, w2.g * SwirlBoost, w2.b * SwirlBoost, w2.a));
        // 0.9.18 (Stefan: the middle should be noticeably stronger, not extreme): the core's colours x1.6 (HDR), still
        // translucent (its alpha and mask are the vanilla's)
        _c1 = Get(_core, "_Color1") * CoreBoost;
        _c2 = Get(_core, "_Color2") * CoreBoost;
        // 0.9.17 round 6 review (FireLightning cyan against the buzzsaw's red, Dark pink against violet): the tip colour
        // is the element's own buzzsaw blade edge colour (its PlantSpell _EdgeColor), else the look's swirl colour
        var edgeFrom = "the look";
        var tipSrc = look.Swirl1;
        if (vanilla)
        {
            var blade = VanillaMaterial(element, "Blades");
            if (blade != null && blade.HasProperty(Props.Id("_EdgeColor")))
            {
                var ec = blade.GetColor(Props.Id("_EdgeColor"));
                var er = new Rgb(ec.r, ec.g, ec.b);
                if (Math.Max(er.R, Math.Max(er.G, er.B)) > 0.05f)
                {
                    tipSrc = er;
                    edgeFrom = $"the game's '{blade.name}' edge {er}";
                }
            }
        }

        (_edgeColour, _warm) = CogRim.Tint(tipSrc.Normalized());
        if (CogRim.RenderedTip(v) is { } rendered)
        {
            _edgeColour = rendered;
            _warm = false;
            edgeFrom += ", set to the buzzsaw's rendered tip colour";
        }
        if (Logged.Add("el" + v))
            ModLog.Info($"Borrowed Time: cog look for {element}: core {coreFrom}, swirl {swirlFrom}{(vanilla ? "" : " (recoloured)")}, tooth-tip edge {_edgeColour}{(_warm ? " warm" : "")} from {edgeFrom}.");
    }

    /// <summary>
    /// Every frame: the body turned to <paramref name="spin"/> degrees, the core flickering (stretched Perlin, 4 Hz,
    /// +-30 %), the tooth-tip edge at its fill strength (flickering +-40 %, its texture's bright patch running round).
    /// </summary>
    public void Tick(float fill, float now, float spin, float intensity = 1f)
    {
        Spin.localRotation = Quaternion.Euler(0f, 0f, -spin);
        float nz = Mathf.PerlinNoise(now * CogRim.FlickerHz, _seed);
        float f = CogRim.Flicker(nz, CogRim.CoreFlicker);
        SetColours(_core, new Color(_c1.r * f, _c1.g * f, _c1.b * f, _c1.a), new Color(_c2.r * f, _c2.g * f, _c2.b * f, _c2.a));
        if (_edge == null) return;
        var rc = _edgeColour;
        // the cap: the element colour, solid (90 % at full strength), steady; the glow on top flickers
        float dim = CogRim.Dim(nz);
        // round 11 review: the cap flickers with the glow (between 60 and 100 %), and no channel goes past CapMax
        float capA = Mathf.Min(1f, CogRim.Strength(fill, 0.5f) / CogRim.Dim(0.5f)) * 0.75f * intensity * (0.6f + 0.4f * dim);
        float cm = Mathf.Max(rc.R, Mathf.Max(rc.G, rc.B));
        float cs = cm > CogRim.CapMax ? CogRim.CapMax / cm : 1f;
        // 0.9.23 (review: Earth's dark brown tips read as the gold body): a dark tip colour only shows through its cap
        // (the additive glow of a dark colour adds next to nothing), so a dark cap is laid on fully opaque
        if (0.2126f * rc.R + 0.7152f * rc.G + 0.0722f * rc.B < 0.35f) capA = Mathf.Min(1f, capA * 1.6f);
        Fx.SetColor(_cap, new Color(rc.R * cs, rc.G * cs, rc.B * cs, capA));
        float a = Mathf.Min(_warm ? CogRim.MaxAlpha : 1f, CogRim.Strength(fill, 0.5f) / CogRim.Dim(0.5f) * (_warm ? CogRim.WarmAlpha : CogRim.CoolAlpha)) * dim * intensity;
        float gk = (_warm ? CogRim.WarmGlow : CogRim.CoolGlow) * dim;
        GameVfx.SetGlow(_edge, new Color(rc.R, rc.G, rc.B, 1f), new Color(rc.R * gk, rc.G * gk, rc.B * gk, 1f), a);
        if (!_edge.HasProperty(Props.Id("_EmmisionColor"))) Fx.SetColor(_edge, new Color(rc.R, rc.G, rc.B, a));
        var scroll = new Vector2(now * 0.35f % 1f, 0f);
        foreach (var tp in ScrollIds)
            if (_edge.HasProperty(tp)) _edge.SetTextureOffset(tp, scroll);
    }

    /// <summary>
    /// 0.9.18: which way the core's and swirl's scroll turns. The vanilla scroll turns clockwise (seen from above); the
    /// thrown cog turns the other way, so its effects are mirrored (the default); the stuck cog spins backwards while
    /// it records, the vanilla way, so it un-mirrors them. Either way the effects turn WITH the body.
    /// </summary>
    public void Mirror(bool mirrored)
    {
        MirrorOne(_coreR, mirrored);
        MirrorOne(_core2R, mirrored);
    }

    private static readonly int[] ScrollIds = { Props.Id("_MainTex"), Props.Id("_diffuse"), Props.Id("_Emmision") };

    private static void MirrorOne(Renderer? r, bool mirrored)
    {
        if (r == null) return;
        var s = r.transform.localScale;
        r.transform.localScale = new Vector3(Mathf.Abs(s.x) * (mirrored ? -1f : 1f), s.y, s.z);
    }

    private readonly List<Renderer> _bodyR = new(), _cueR = new();
    private static Mesh? _outlineMesh;
    private static Material? _outline, _rivet;
    private static float[]? _outlineR;

    /// <summary>0.9.20: a dark band 0.005-0.045 outside the cog's whole outline (all bins, gaps included).</summary>
    private static Mesh? OutlineMesh()
    {
        var r = _outlineR;
        if (r == null) return null;
        int n = r.Length;
        var v = new Il2CppStructArray<Vector3>((n + 1) * 2);
        var uv = new Il2CppStructArray<Vector2>((n + 1) * 2);
        var tris = new Il2CppStructArray<int>(n * 6);
        int ti = 0;
        for (int k = 0; k <= n; k++)
        {
            float a = 2f * Mathf.PI * (k + 0.5f) / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
            float rr = r[k % n];
            v[k * 2] = new Vector3(c * (rr + 0.005f), s * (rr + 0.005f), 0f);
            v[k * 2 + 1] = new Vector3(c * (rr + 0.075f), s * (rr + 0.075f), 0f);
            uv[k * 2] = new Vector2(0.5f, 0.5f);
            uv[k * 2 + 1] = new Vector2(0.5f, 0.5f);
            if (k == n) break;
            int i0 = k * 2;
            tris[ti++] = i0; tris[ti++] = i0 + 2; tris[ti++] = i0 + 1;
            tris[ti++] = i0 + 1; tris[ti++] = i0 + 2; tris[ti++] = i0 + 3;
        }

        var m = MeshBuild.New("HourglassMage_CogOutline");
        m.vertices = v;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>0.9.28: the cog's first body renderer (the guard reads its world bounds), or null.</summary>
    public Renderer? BodyRenderer => _bodyR.Count > 0 ? _bodyR[0] : null;

    private static void Keep(List<Renderer> list, Transform t)
    {
        var r = t != null ? t.GetComponent<MeshRenderer>() : null;
        if (r != null) list.Add(r);
    }

    /// <summary>
    /// 0.9.18 spin check: shows only one layer ("body": the painted body and its tooth tips; "core": both core layers;
    /// "swirl": the rim swirl; "none": nothing), or every layer (null).
    /// </summary>
    public void ShowOnly(string? layer)
    {
        foreach (var r in _bodyR) if (r != null) r.enabled = layer == null || layer == "body";
        foreach (var r in _cueR) if (r != null) r.enabled = layer == null || layer == "cue" || layer == "body";
        foreach (var r in new[] { _coreR, _core2R }) if (r != null) r.enabled = layer == null || layer == "core";
        if (_swirlR != null) _swirlR.enabled = layer == null || layer == "swirl";
    }

    private Color? _swirlKeep1, _swirlKeep2;

    /// <summary>Spin check: the swirl drawn <paramref name="k"/> x brighter (1 puts it back), so a faint one can be tracked.</summary>
    public void DebugSwirlBoost(float k)
    {
        if (_swirl == null) return;
        _swirlKeep1 ??= Get(_swirl, "_Color1");
        _swirlKeep2 ??= Get(_swirl, "_Color2");
        SetColours(_swirl, _swirlKeep1.Value * k, _swirlKeep2.Value * k);
        if (Mathf.Approximately(k, 1f))
        {
            _swirlKeep1 = null;
            _swirlKeep2 = null;
        }
    }

    /// <summary>The core's and swirl's materials (self-test checks).</summary>
    public string Describe() => $"core '{(_core != null ? _core.name : "none")}', swirl '{(_swirl != null ? _swirl.name : "none")}'";

    public void Destroy()
    {
        if (_core != null) UnityEngine.Object.Destroy(_core);
        if (_swirl != null) UnityEngine.Object.Destroy(_swirl);
        if (_edge != null) UnityEngine.Object.Destroy(_edge);
        if (_cap != null) UnityEngine.Object.Destroy(_cap);
        if (Root != null) UnityEngine.Object.Destroy(Root.gameObject);
    }

    private static Material? Swap(MeshRenderer? r, Material? old, string child, string fallbackName, ElementType element, bool vanilla, int queue, out string from)
    {
        from = "none";
        if (r == null) return null;
        var src = VanillaMaterial(vanilla ? element : ElementType.None, child) ?? SpellMaterials.FindByName(fallbackName);
        Material? m;
        if (src != null)
        {
            m = new Material(src) { name = src.name + "_HourglassCog" };
            m.hideFlags = HideFlags.HideAndDontSave;
            m.renderQueue = queue;
            from = $"the game's '{src.name}'";
        }
        else
        {
            m = SpellMaterials.Energy("Cog" + child, fallbackName, queue, out _);
            from = "the fallback";
        }

        r.sharedMaterial = m;
        if (old != null) UnityEngine.Object.Destroy(old);
        return m;
    }

    private static readonly Dictionary<(int, string), Material?> Vanilla = new();

    /// <summary>The material on the vanilla Sawblade variant's <paramref name="child"/> renderer for an element.</summary>
    public static Material? VanillaMaterial(ElementType element, string child)
    {
        var key = ((int)element, child);
        if (Vanilla.TryGetValue(key, out var hit) && hit != null && !hit.WasCollected) return hit;
        Material? found = null;
        try
        {
            var box = CharacterInfoDisplay.GetSpellData(SpellType.Sawblade)?.Configuration?.PrefabContainer;
            GameObject? prefab = null;
            try
            {
                prefab = box != null ? box.GetPrefab(element) : null;
            }
            catch (Exception)
            {
                // an element the container doesn't know
            }

            prefab ??= box != null ? box.DefaultPrefab : null;
            if (prefab != null)
                foreach (var mr in prefab.GetComponentsInChildren<MeshRenderer>(true))
                    if (mr != null && mr.gameObject.name == child && mr.sharedMaterial != null)
                    {
                        found = mr.sharedMaterial;
                        break;
                    }
        }
        catch (Exception)
        {
            found = null;
        }

        Vanilla[key] = found;
        return found;
    }

    private static Color Get(Material? m, string p) => m != null && m.HasProperty(Props.Id(p)) ? m.GetColor(Props.Id(p)) : Color.white;

    private static void SetColours(Material? m, Color c1, Color c2)
    {
        if (m == null) return;
        if (m.HasProperty(Props.Id("_Color1"))) m.SetColor(Props.Id("_Color1"), c1);
        if (m.HasProperty(Props.Id("_Color2"))) m.SetColor(Props.Id("_Color2"), c2);
    }

    // The code gear (no Meshy cog in the assets): the Sawblade's painted material on a procedural gear.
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

    private static Material? GearBody() => _gearBody ??= SpellMaterials.Sawblade("BT_GearBody", 2000);

    /// <summary>
    /// The teeth rim band: the cog's outline (from its own vertices) from 0.05 inside to 0.09 outside, UV u round it;
    /// 0.9.17: only on the teeth's top lands (<see cref="CogRim.Tips"/>), each tooth's band narrowing to a sliver at its
    /// ends, none in the gaps between the teeth.
    /// </summary>
    private static Mesh? EdgeMesh(Mesh cog)
    {
        try
        {
            // points along every triangle edge, not only the vertices: the long low-poly arcs between the teeth have
            // few vertices, and the silhouette must not dip in where they are sparse
            var verts = cog.vertices;
            var tri = cog.triangles;
            const int per = 6;
            var xy = new float[tri.Length * per * 2];
            int o = 0;
            for (int t = 0; t + 2 < tri.Length; t += 3)
                for (int e = 0; e < 3; e++)
                {
                    var a0 = verts[tri[t + e]];
                    var a1 = verts[tri[t + (e + 1) % 3]];
                    for (int k = 0; k < per; k++)
                    {
                        float f = k / (float)per;
                        xy[o++] = a0.x + (a1.x - a0.x) * f;
                        xy[o++] = a0.y + (a1.y - a0.y) * f;
                    }
                }

            const int n = 240;
            var r = CogRim.Outline(xy, n);
            _outlineR = r;
            var tip = CogRim.Tips(r);
            var v = new Il2CppStructArray<Vector3>((n + 1) * 2);
            var uv = new Il2CppStructArray<Vector2>((n + 1) * 2);
            for (int k = 0; k <= n; k++)
            {
                float a = 2f * Mathf.PI * (k + 0.5f) / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
                float rr = r[k % n];
                // a tooth's first and last bin: the band pinched to a sliver just outside the edge, so it ends softly
                bool end = tip[k % n] && (!tip[(k - 1 + n) % n] || !tip[(k + 1) % n]);
                float lo = end ? -0.04f : -0.14f, hi = end ? 0.02f : 0.06f; // 0.9.17 round 2: the whole tooth top (teeth are 0.14 high), like the buzzsaw's glowing teeth
                v[k * 2] = new Vector3(c * (rr + lo), s * (rr + lo), 0f);
                v[k * 2 + 1] = new Vector3(c * (rr + hi), s * (rr + hi), 0f);
                uv[k * 2] = new Vector2(k / (float)n * 4f, 0f);
                uv[k * 2 + 1] = new Vector2(k / (float)n * 4f, 1f);
            }

            var tl = new List<int>();
            int tipBins = 0;
            for (int k = 0; k < n; k++)
            {
                if (tip[k]) tipBins++;
                if (!tip[k] || !tip[(k + 1) % n]) continue; // 0.9.17: no band across a gap
                int i0 = k * 2; // inner k, inner k+1, outer k: clockwise seen from -Z, the front faces -Z like the Quad's
                tl.Add(i0);
                tl.Add(i0 + 2);
                tl.Add(i0 + 1);
                tl.Add(i0 + 1);
                tl.Add(i0 + 2);
                tl.Add(i0 + 3);
            }

            var tris = new Il2CppStructArray<int>(tl.Count);
            for (int i = 0; i < tl.Count; i++) tris[i] = tl[i];

            var m = MeshBuild.New("HourglassMage_CogTeethRim");
            m.vertices = v;
            m.uv = uv;
            m.triangles = tris;
            m.RecalculateNormals();
            m.RecalculateBounds();
            ModLog.Info(FormattableString.Invariant($"Borrowed Time: cog teeth rim from {verts.Length} vertices: outline {Min(r):0.00}-{Max(r):0.00} (cog radius 1), on the tooth tips only ({tipBins} of {n} bins)."));
            return m;
        }
        catch (Exception ex)
        {
            ModLog.Info($"Borrowed Time: no teeth rim on the cog ({ex.Message}).");
            return null;
        }
    }

    private static float Min(float[] a)
    {
        float m = float.MaxValue;
        foreach (var x in a) m = Math.Min(m, x);
        return m;
    }

    private static float Max(float[] a)
    {
        float m = 0f;
        foreach (var x in a) m = Math.Max(m, x);
        return m;
    }

    /// <summary>The rim's mask: white, alpha a soft band across v (brightest a little outside the teeth's edge), with bright patches along u.</summary>
    private static Texture2D EdgeTexture()
    {
        const int w = 128, h = 32;
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "HourglassMage_CogRimMask" };
        var px = new Il2CppStructArray<Color32>(w * h);
        for (int y = 0; y < h; y++)
        {
            float v = (y + 0.5f) / h; // 0 = 0.05 inside the edge, 1 = 0.09 outside
            // round 8 review: a soft band blended the tip colour with the brass (blue over orange read mauve): a solid
            // plateau over the tooth top, fading only at the band's ends
            float band = Mathf.Clamp01(Mathf.Min(v / 0.12f, (1f - v) / 0.2f));
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w;
                float patch = 0.9f + 0.1f * Mathf.Pow(0.5f + 0.5f * Mathf.Sin(u * 2f * Mathf.PI), 3f);
                px[y * w + x] = new Color32(255, 255, 255, (byte)(255f * Mathf.Clamp01(band * patch)));
            }
        }

        t.SetPixels32(px);
        t.wrapMode = TextureWrapMode.Repeat;
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }
}
