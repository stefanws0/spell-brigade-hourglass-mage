// Builds the Hourglass Mage's VFX bundle from code, so every material, particle system and prefab is reviewable in
// git and rebuilt the same way each time. Run in batch mode:
//   Unity.exe -batchmode -quit -projectPath unity/HourglassVfx -executeMethod HourglassVfxBuilder.All -logFile -
// Steps: Setup (URP asset, materials, prefabs) -> Build (AssetBundle "hourglassvfx" for StandaloneWindows64, copied to
// the mod's assets/) -> Preview (frames from the game's camera angle into Preview/, made into GIF/JPG by
// tools/vfx_preview.py). Everything here is the mod's own art; the game's shaders are stand-ins with the same names
// and properties, swapped at runtime by the mod.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using SpellBrigadeHourglassMage.Core;

public static class HourglassVfxBuilder
{
    const string Tex = "Assets/Textures/";
    const string Mat = "Assets/Materials/";
    const string Pre = "Assets/Prefabs/";
    public const string BundleName = "hourglassvfx";
    public const string DialPrefab = Pre + "HourglassVfx_Dial.prefab";
    public const string SlowedPrefab = Pre + "HourglassVfx_Slowed.prefab";

    static readonly Color VioletTint = new Color(0.62f, 0.35f, 1f, 1f);
    static readonly Color VioletGlow = new Color(1.1f, 0.35f, 3.2f, 1f);
    static readonly Color GoldTint = new Color(1f, 0.8f, 0.35f, 1f);
    static readonly Color GoldGlow = new Color(2.6f, 1.5f, 0.35f, 1f);

    public static void All()
    {
        Setup();
        Build();
        Preview();
    }

    // ---------------------------------------------------------------- setup
    public static void Setup()
    {
        foreach (var d in new[] { "Assets/Materials", "Assets/Prefabs", "Assets/Settings" })
            if (!AssetDatabase.IsValidFolder(d)) AssetDatabase.CreateFolder("Assets", d.Substring(7));
        ImportTextures();
        EnsureUrp();
        // compile the bundle's shaders for every API the game may run on (it ships D3D12 next to D3D11)
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneWindows64, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneWindows64,
            new[] { GraphicsDeviceType.Direct3D11, GraphicsDeviceType.Direct3D12, GraphicsDeviceType.Vulkan });
        BuildDial();
        BuildSlowed();
        AssetDatabase.SaveAssets();
        Debug.Log("HGVFX setup done");
    }

    static void ImportTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Textures" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = (TextureImporter)AssetImporter.GetAtPath(path);
            ti.textureType = TextureImporterType.Default;
            ti.alphaIsTransparency = true;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.mipmapEnabled = true;
            ti.sRGBTexture = true;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;
            ti.SaveAndReimport();
        }
    }

    static void EnsureUrp()
    {
        const string assetPath = "Assets/Settings/HourglassVfx_URP.asset";
        var rp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(assetPath);
        if (rp == null)
        {
            var renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
            AssetDatabase.CreateAsset(renderer, "Assets/Settings/HourglassVfx_Renderer.asset");
            rp = UniversalRenderPipelineAsset.Create(renderer);
            AssetDatabase.CreateAsset(rp, assetPath);
        }
        rp.supportsHDR = true;
        GraphicsSettings.defaultRenderPipeline = rp;
        QualitySettings.renderPipeline = rp;
        EditorUtility.SetDirty(rp);
    }

    static Texture2D T(string name) => AssetDatabase.LoadAssetAtPath<Texture2D>(Tex + name + ".png");

    /// <summary>A material with the stand-in "Shader Graphs/MagicGlow" (same property names as the game's).</summary>
    static Material Glow(string name, Texture2D mask, Color tint, Color glow, int queue)
    {
        var path = Mat + name + ".mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(Shader.Find("Shader Graphs/MagicGlow")); AssetDatabase.CreateAsset(m, path); }
        m.shader = Shader.Find("Shader Graphs/MagicGlow");
        m.SetTexture("_diffuse", mask);
        m.SetTexture("_Emmision", mask);
        m.SetColor("_Color", tint);
        m.SetColor("_BaseColor", tint);
        m.SetColor("_EmmisionColor", glow);
        m.SetFloat("_alpha", 1f);
        m.SetFloat("_Contrast", 1f);
        m.renderQueue = queue;
        EditorUtility.SetDirty(m);
        return m;
    }

    /// <summary>URP Particles/Unlit, transparent; additive for glints, alpha-blended for sand.</summary>
    static Material Particles(string name, Texture2D tex, bool additive)
    {
        var path = Mat + name + ".mat";
        var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        var m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
        m.shader = sh;
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", Color.white);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_Blend", additive ? 2f : 0f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        if (additive) m.EnableKeyword("_BLENDMODE_ADD"); else m.DisableKeyword("_BLENDMODE_ADD");
        m.renderQueue = 3100;
        EditorUtility.SetDirty(m);
        return m;
    }

    static GameObject Quad(string name, Transform parent, Material m)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var r = go.GetComponent<MeshRenderer>();
        r.sharedMaterial = m;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        return go;
    }

    static Transform Hand(string name, Transform parent, Material m)
    {
        var pivot = new GameObject(name + "Pivot").transform;
        pivot.SetParent(parent, false);
        Quad(name, pivot, m);
        return pivot;
    }

    // Same part names and order as the mod's DialVisual (0.5.0), which drives their transforms every frame.
    static void BuildDial()
    {
        var root = new GameObject("HourglassVfx_Dial");
        var t = root.transform;
        Quad("Ground", t, Glow("DialGround", T("SoftGround"), VioletTint, VioletGlow, 3001));
        Quad("Rim", t, Glow("DialRim", T("RimRing"), VioletTint, VioletGlow, 3002));
        Quad("Ticks", t, Glow("DialTicks", T("DialTicks"), GoldTint, GoldGlow, 3003));
        for (int i = 0; i < 12; i++)
            Quad($"Num{i}", t, Glow($"DialNum{i}", T($"DialNum{(i == 0 ? 12 : i):00}"), GoldTint, GoldGlow, 3004));
        for (int k = 1; k <= 3; k++)
        {
            Hand($"MinuteSmear{k}", t, Glow($"DialMinuteSmear{k}", T("DialHandMinute"), VioletTint, VioletGlow, 3005));
            Hand($"HourSmear{k}", t, Glow($"DialHourSmear{k}", T("DialHandHour"), VioletTint, VioletGlow, 3005));
        }
        Hand("Hour", t, Glow("DialHour", T("DialHandHour"), GoldTint, GoldGlow, 3006));
        Hand("Minute", t, Glow("DialMinute", T("DialHandMinute"), GoldTint, GoldGlow, 3007));
        Quad("Gear", t, Glow("DialGear", T("DialGear"), GoldTint, GoldGlow, 3008));

        // particles in world units, laid out for the default 6 m dial; the mod sets each emitter's radius to the live
        // dial radius (sizes stay in metres: the game's camera is far away and small grains vanish)
        var fx = new GameObject("FX").transform;
        fx.SetParent(t, false);
        var sparkle = Particles("FxSparkle", T("Sparkle"), true);
        var sand = Particles("FxSand", T("SandFlipbook"), false);
        var grain = Particles("FxGrain", T("Grain"), true);
        var sandGlow = Particles("FxSandGlow", T("SandFlipbook"), true);

        // gold twinkles riding the rim: star flipbook, pop in, shrink out
        var rim = PS("RimSparkles", fx, sparkle, loop: true, prewarm: false, max: 120);
        Main(rim, life: (0.5f, 0.9f), speed: (0f, 0.2f), size: (0.45f, 0.85f),
            color: Grad((GoldTint, 0f), (new Color(1f, 0.95f, 0.7f), 1f)));
        Emit(rim, 22f);
        ShapeCircle(rim, 0.97f * 6f, arc: 360f, thickness: 0.02f);
        SizeOverLife(rim, Curve((0f, 0.2f), (0.15f, 1f), (1f, 0f)));
        ColorOverLife(rim, Grad((Color.white, 0f), (Color.white, 1f)), Alphas((0f, 0f), (0.1f, 1f), (0.7f, 1f), (1f, 0f)));
        Flipbook(rim, 2, 2, animated: true);

        // violet sand orbiting backwards inside the dial, like time running back
        var orbit = PS("SandOrbit", fx, sandGlow, loop: true, prewarm: true, max: 260);
        Main(orbit, life: (0.9f, 1.4f), speed: (0f, 0f), size: (0.18f, 0.32f),
            color: Grad((new Color(1f, 0.8f, 0.45f), 0f), (new Color(0.85f, 0.6f, 1f), 1f)));
        Emit(orbit, 130f);
        ShapeCircle(orbit, 0.85f * 6f, arc: 360f, thickness: 0.8f);
        var vel = orbit.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.Local;
        // 0.9.32 (a friend's log: ~370 pairs of "Particle (Orbital) Velocity curves must all be in the same mode" per
        // session): the three axes of a velocity and of an orbital velocity must share one curve mode. Y is random
        // between two constants, so X and Z are too (0..0: unchanged look).
        vel.orbitalX = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.orbitalY = new ParticleSystem.MinMaxCurve(-1.4f, -0.8f);   // counter-clockwise from above: backwards
        vel.orbitalZ = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.radial = new ParticleSystem.MinMaxCurve(-0.3f);
        vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.5f);
        vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        SizeOverLife(orbit, Curve((0f, 0f), (0.2f, 1f), (0.8f, 1f), (1f, 0f)));
        ColorOverLife(orbit, Grad((Color.white, 0f), (Color.white, 1f)), Alphas((0f, 0f), (0.15f, 0.9f), (0.85f, 0.9f), (1f, 0f)));
        Flipbook(orbit, 4, 4, animated: false);

        // one burst of grains thrown out as the dial unfolds (the mod plays it)
        var burst = PS("UnfoldBurst", fx, sand, loop: false, prewarm: false, max: 80);
        Main(burst, life: (0.4f, 0.7f), speed: (10f, 18f), size: (0.22f, 0.4f),
            color: Grad((GoldTint, 0f), (VioletTint, 1f)));
        Bursts(burst, 60);
        ShapeCircle(burst, 0.15f * 6f, arc: 360f, thickness: 1f);
        var drag = burst.limitVelocityOverLifetime;
        drag.enabled = true; drag.drag = new ParticleSystem.MinMaxCurve(4f); drag.multiplyDragByParticleSize = false;
        SizeOverLife(burst, Curve((0f, 1f), (1f, 0.2f)));
        ColorOverLife(burst, Grad((Color.white, 0f), (Color.white, 1f)), Alphas((0f, 1f), (0.7f, 0.8f), (1f, 0f)));
        Flipbook(burst, 4, 4, animated: false);

        // a ring of glints flashing round the rim when the dial locks in (the mod plays it on the tick pulse)
        var tick = PS("TickFlash", fx, grain, loop: false, prewarm: false, max: 60);
        Main(tick, life: (0.25f, 0.4f), speed: (1f, 2.5f), size: (0.7f, 1.1f), color: Grad((GoldTint, 0f), (GoldTint, 1f)));
        Bursts(tick, 48);
        ShapeCircle(tick, 6f, arc: 360f, thickness: 0f);
        SizeOverLife(tick, Curve((0f, 1f), (1f, 0f)));

        // in the last second the sand is sucked back into the centre (the mod starts it)
        var suck = PS("OutroSuck", fx, sand, loop: true, prewarm: false, max: 200);
        Main(suck, life: (0.45f, 0.6f), speed: (-12f, -9f), size: (0.2f, 0.35f),
            color: Grad((VioletTint, 0f), (GoldTint, 1f)));
        Emit(suck, 160f);
        ShapeCircle(suck, 6f, arc: 360f, thickness: 0.05f);
        SizeOverLife(suck, Curve((0f, 1f), (1f, 0.3f)));
        Flipbook(suck, 4, 4, animated: false);
        var suckEm = suck.emission; suckEm.enabled = true;
        suck.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var sm = suck.main; sm.playOnAwake = false;

        Save(root, DialPrefab);
    }

    // Slowed enemy: sand falling slowly round it and grains frozen in the air above, plus a tiny clock face at its
    // feet. Root holds a particle system so Play/Stop on the root drive all of it.
    static void BuildSlowed()
    {
        var sand = Particles("FxSand", T("SandFlipbook"), false);
        var grain = Particles("FxGrain", T("Grain"), true);
        var root = new GameObject("HourglassVfx_Slowed");
        var fall = root.AddComponent<ParticleSystem>();
        var fallR = root.GetComponent<ParticleSystemRenderer>();
        fallR.sharedMaterial = sand;
        Setup(fall, loop: true, prewarm: true, max: 60);
        Main(fall, life: (1.2f, 1.8f), speed: (0f, 0f), size: (0.16f, 0.26f),
            color: Grad((new Color(0.78f, 0.55f, 1f), 0f), (new Color(1f, 0.85f, 0.5f), 1f)));
        var fm = fall.main; fm.gravityModifier = new ParticleSystem.MinMaxCurve(0.08f);
        Emit(fall, 22f);
        var sh = fall.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.55f;
        sh.rotation = new Vector3(90f, 0f, 0f); sh.position = new Vector3(0f, 1.6f, 0f);
        SizeOverLife(fall, Curve((0f, 0f), (0.15f, 1f), (1f, 0.6f)));
        ColorOverLife(fall, Grad((Color.white, 0f), (Color.white, 1f)), Alphas((0f, 0f), (0.15f, 1f), (0.85f, 1f), (1f, 0f)));
        Flipbook(fall, 4, 4, animated: false);

        var frozen = PS("Frozen", root.transform, grain, loop: true, prewarm: true, max: 30);
        frozen.transform.localPosition = new Vector3(0f, 1.0f, 0f);
        Main(frozen, life: (1.5f, 2.5f), speed: (0f, 0.02f), size: (0.25f, 0.4f), color: Grad((GoldTint, 0f), (GoldTint, 1f)));
        Emit(frozen, 12f);
        var fsh = frozen.shape; fsh.enabled = true; fsh.shapeType = ParticleSystemShapeType.Sphere; fsh.radius = 0.7f;
        var noise = frozen.noise; noise.enabled = true; noise.strength = new ParticleSystem.MinMaxCurve(0.05f); noise.frequency = 0.6f;
        SizeOverLife(frozen, Curve((0f, 0f), (0.2f, 1f), (0.5f, 0.75f), (0.8f, 1f), (1f, 0f)));

        Quad("MiniDial", root.transform, Glow("SlowedDial", T("DialTicks"), VioletTint, VioletGlow, 3001))
            .transform.localPosition = new Vector3(0f, 0.04f, 0f);
        Save(root, SlowedPrefab);
    }

    static void Save(GameObject root, string path)
    {
        PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        var imp = AssetImporter.GetAtPath(path);
        imp.assetBundleName = BundleName;
        Debug.Log("HGVFX prefab " + path);
    }

    // ---------------------------------------------------------------- particle helpers
    static ParticleSystem PS(string name, Transform parent, Material m, bool loop, bool prewarm, int max)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        go.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
        Setup(ps, loop, prewarm, max);
        return ps;
    }

    static void Setup(ParticleSystem ps, bool loop, bool prewarm, int max)
    {
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.loop = loop;
        m.prewarm = prewarm && loop;
        m.duration = loop ? 2f : 1f;
        m.maxParticles = max;
        m.playOnAwake = true;
        m.simulationSpace = ParticleSystemSimulationSpace.Local;
        m.scalingMode = ParticleSystemScalingMode.Local;
        var sh = ps.shape; sh.enabled = false;
        var em = ps.emission; em.rateOverTime = 0f;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sortingFudge = -10f;
    }

    static void Main(ParticleSystem ps, (float, float) life, (float, float) speed, (float, float) size, Gradient color)
    {
        var m = ps.main;
        m.startLifetime = new ParticleSystem.MinMaxCurve(life.Item1, life.Item2);
        m.startSpeed = new ParticleSystem.MinMaxCurve(speed.Item1, speed.Item2);
        m.startSize = new ParticleSystem.MinMaxCurve(size.Item1, size.Item2);
        m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        m.startColor = new ParticleSystem.MinMaxGradient(color) { mode = ParticleSystemGradientMode.RandomColor };
    }

    static void Emit(ParticleSystem ps, float rate)
    {
        var em = ps.emission; em.enabled = true; em.rateOverTime = rate;
    }

    static void Bursts(ParticleSystem ps, int count)
    {
        var em = ps.emission; em.enabled = true; em.rateOverTime = 0f;
        em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });
        var m = ps.main; m.playOnAwake = false;
    }

    static void ShapeCircle(ParticleSystem ps, float radius, float arc, float thickness)
    {
        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Circle;
        sh.radius = radius;
        sh.arc = arc;
        sh.radiusThickness = thickness;
        sh.rotation = new Vector3(90f, 0f, 0f);   // flat on the ground
    }

    static void SizeOverLife(ParticleSystem ps, AnimationCurve c)
    {
        var s = ps.sizeOverLifetime; s.enabled = true; s.size = new ParticleSystem.MinMaxCurve(1f, c);
    }

    static void ColorOverLife(ParticleSystem ps, Gradient colors, GradientAlphaKey[] alphas)
    {
        var g = new Gradient();
        g.SetKeys(colors.colorKeys, alphas);
        var c = ps.colorOverLifetime; c.enabled = true; c.color = new ParticleSystem.MinMaxGradient(g);
    }

    static void Flipbook(ParticleSystem ps, int x, int y, bool animated)
    {
        var tsa = ps.textureSheetAnimation;
        tsa.enabled = true;
        tsa.mode = ParticleSystemAnimationMode.Grid;
        tsa.numTilesX = x; tsa.numTilesY = y;
        tsa.animation = ParticleSystemAnimationType.WholeSheet;
        if (animated)
        {
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, Curve((0f, 0f), (1f, 1f)));
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f);
            tsa.cycleCount = 1;
        }
        else
        {
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, x * y - 0.01f);   // a random grain shape each
        }
    }

    static AnimationCurve Curve(params (float t, float v)[] keys)
    {
        var c = new AnimationCurve();
        foreach (var (t, v) in keys) c.AddKey(new Keyframe(t, v));
        for (int i = 0; i < c.length; i++) c.SmoothTangents(i, 0f);
        return c;
    }

    static Gradient Grad(params (Color c, float t)[] keys)
    {
        var g = new Gradient();
        var ck = new List<GradientColorKey>();
        foreach (var (c, t) in keys) ck.Add(new GradientColorKey(c, t));
        g.SetKeys(ck.ToArray(), new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    static GradientAlphaKey[] Alphas(params (float t, float a)[] keys)
    {
        var a = new List<GradientAlphaKey>();
        foreach (var (t, v) in keys) a.Add(new GradientAlphaKey(v, t));
        return a.ToArray();
    }

    // ---------------------------------------------------------------- bundle
    public static void Build()
    {
        var outDir = "Build";
        Directory.CreateDirectory(outDir);
        var manifest = BuildPipeline.BuildAssetBundles(outDir, BuildAssetBundleOptions.ChunkBasedCompression | BuildAssetBundleOptions.StrictMode,
            BuildTarget.StandaloneWindows64);
        if (manifest == null) throw new System.Exception("bundle build failed");
        var src = Path.Combine(outDir, BundleName);
        var dst = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../assets/HourglassVfx.bundle"));
        File.Copy(src, dst, true);
        Debug.Log($"HGVFX bundle {new FileInfo(dst).Length} bytes -> {dst}");
        foreach (var n in AssetDatabase.GetAssetPathsFromAssetBundle(BundleName)) Debug.Log("HGVFX in bundle: " + n);
    }

    // ---------------------------------------------------------------- preview
    // Renders the dial driven exactly like the mod (DialTiming), from the game's camera (58 degrees down), on a plain
    // painted ground, with a few slowed "enemies" (simple capsules) inside. Frames go to Preview/frames.
    public static void Preview()
    {
        var scene = UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 34f;
        cam.allowHDR = true;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.16f, 0.2f, 0.15f);
        var target = new Vector3(0f, 0.4f, 0f);
        var el = 58f * Mathf.Deg2Rad;
        camGo.transform.position = target + new Vector3(0f, Mathf.Sin(el), -Mathf.Cos(el)) * 25f;
        camGo.transform.LookAt(target);
        var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
        camData.renderPostProcessing = true;

        var volGo = new GameObject("Volume");
        var vol = volGo.AddComponent<Volume>();
        vol.isGlobal = true;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var bloom = profile.Add<UnityEngine.Rendering.Universal.Bloom>(true);
        bloom.intensity.Override(1.2f);
        bloom.threshold.Override(0.9f);
        bloom.scatter.Override(0.6f);
        vol.profile = profile;

        var sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.2f;
        sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.transform.localScale = new Vector3(4f, 1f, 4f);
        var gm = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        gm.SetColor("_BaseColor", new Color(0.28f, 0.36f, 0.22f));
        ground.GetComponent<Renderer>().sharedMaterial = gm;

        var hero = GameObject.CreatePrimitive(PrimitiveType.Capsule);   // stand-in for Horatio
        hero.transform.position = new Vector3(0f, 1f, 0f);
        hero.transform.localScale = new Vector3(0.7f, 1f, 0.7f);
        var hm = new Material(Shader.Find("Universal Render Pipeline/Lit")); hm.SetColor("_BaseColor", new Color(0.45f, 0.3f, 0.6f));
        hero.GetComponent<Renderer>().sharedMaterial = hm;

        var dial = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(DialPrefab));
        var slowedPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(SlowedPrefab);
        var em = new Material(Shader.Find("Universal Render Pipeline/Lit")); em.SetColor("_BaseColor", new Color(0.55f, 0.25f, 0.2f));
        var enemies = new List<ParticleSystem>();
        for (int i = 0; i < 5; i++)
        {
            float a = i * 72f * Mathf.Deg2Rad + 0.4f, d = 2.6f + (i % 2) * 1.6f;
            var e = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            e.transform.position = new Vector3(Mathf.Cos(a) * d, 0.6f, Mathf.Sin(a) * d);
            e.transform.localScale = new Vector3(0.9f, 0.6f, 0.9f);
            e.GetComponent<Renderer>().sharedMaterial = em;
            var s = (GameObject)PrefabUtility.InstantiatePrefab(slowedPrefab);
            s.transform.position = new Vector3(e.transform.position.x, 0f, e.transform.position.z);
            enemies.Add(s.GetComponent<ParticleSystem>());
        }

        var driver = new PreviewDialDriver(dial);
        var rt = new RenderTexture(960, 640, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        var outDir = Path.GetFullPath("Preview/frames");
        if (Directory.Exists(outDir)) Directory.Delete(outDir, true);
        Directory.CreateDirectory(outDir);
        const float fps = 30f, duration = 4f, radius = 6f;
        int frames = Mathf.RoundToInt((duration + 0.4f) * fps);
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        foreach (var ps in enemies) { ps.Simulate(1.5f, true, true); }
        for (int f = 0; f < frames; f++)
        {
            float elapsed = f / fps, remaining = Mathf.Max(0f, duration - elapsed);
            driver.Show(Vector3.zero, radius, elapsed, remaining, elapsed, 1f / fps);
            foreach (var ps in enemies) ps.Simulate(1f / fps, true, false, false);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(outDir, $"{f:000}.png"), tex.EncodeToPNG());
        }
        RenderTexture.active = null;
        Debug.Log($"HGVFX preview {frames} frames -> {outDir}");
    }
}

/// <summary>
/// Drives the dial prefab for the preview the same way the mod's DialVisual drives it (same timing code, same
/// placement), plus the particle bursts.
/// </summary>
/// <summary>How the dial is coloured: tint and HDR glow per part family, and an opacity per part (the mod's 0.6.x
/// colours are <see cref="Current"/>). Used by the preview and the style options.</summary>
public class DialLook
{
    public string Name = "current";
    public Color FaceTint = new Color(0.62f, 0.35f, 1f, 1f), FaceGlow = new Color(1.1f, 0.35f, 3.2f, 1f) * 0.6f;
    public Color RimTint = new Color(0.62f, 0.35f, 1f, 1f), RimGlow = new Color(1.1f, 0.35f, 3.2f, 1f);
    public Color MarkTint = new Color(1f, 0.8f, 0.35f, 1f), MarkGlow = new Color(2.6f, 1.5f, 0.35f, 1f);   // ticks
    public Color NumTint = new Color(1f, 0.8f, 0.35f, 1f), NumGlow = new Color(2.6f, 1.5f, 0.35f, 1f);
    public Color HandTint = new Color(1f, 0.8f, 0.35f, 1f), HandGlow = new Color(2.6f, 1.5f, 0.35f, 1f);
    public Color SmearTint = new Color(0.62f, 0.35f, 1f, 1f), SmearGlow = new Color(1.1f, 0.35f, 3.2f, 1f);
    public float Face = 0.49f, Rim = 1f, Ticks = 1f, Nums = 1f, Hands = 1f, Smears = 1f, Gear = 1f;
    public float Sparkle = 1f, Orbit = 1f;            // particle rate multipliers
    public Color Particles = Color.white;             // particle tint
    public static DialLook Current => new DialLook();
}

class PreviewDialDriver
{
    readonly DialLook L;
    readonly Transform root;
    readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
    readonly ParticleSystem rim, orbit, burst, tick, suck;
    bool burstDone, tickDone, suckOn;
    readonly float rimRate, orbitRate, suckRate;   // for a constant rate the multiplier IS the rate: scale the base

    public PreviewDialDriver(GameObject dial, DialLook look = null)
    {
        L = look ?? DialLook.Current;
        root = dial.transform;
        foreach (var r in dial.GetComponentsInChildren<MeshRenderer>(true))
        {
            var m = new Material(r.sharedMaterial);
            r.sharedMaterial = m;
            mats[r.name] = m;
        }
        var fx = root.Find("FX");
        rim = fx.Find("RimSparkles").GetComponent<ParticleSystem>();
        orbit = fx.Find("SandOrbit").GetComponent<ParticleSystem>();
        burst = fx.Find("UnfoldBurst").GetComponent<ParticleSystem>();
        tick = fx.Find("TickFlash").GetComponent<ParticleSystem>();
        suck = fx.Find("OutroSuck").GetComponent<ParticleSystem>();
        foreach (var ps in new[] { rim, orbit, burst, tick, suck }) ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        rimRate = rim.emission.rateOverTimeMultiplier; orbitRate = orbit.emission.rateOverTimeMultiplier; suckRate = suck.emission.rateOverTimeMultiplier;
        foreach (var ps in new[] { rim, orbit, burst, tick, suck })
        {
            var pr = ps.GetComponent<ParticleSystemRenderer>();
            bool sand = ps == burst || ps == suck;   // alpha-blended sand: brighter tint than the additive glints
            var tint = sand ? new Color(Mathf.Min(1f, L.Particles.r * 1.6f), Mathf.Min(1f, L.Particles.g * 1.6f), Mathf.Min(1f, L.Particles.b * 1.6f), 1f) : L.Particles;
            var pm = new Material(pr.sharedMaterial); pm.SetColor("_BaseColor", tint); pr.sharedMaterial = pm;
        }
    }

    static void SetRadius(ParticleSystem ps, float radius) { var sh = ps.shape; sh.radius = Mathf.Max(0.01f, radius); }

    static void SetGlow(Material m, Color tint, Color glow, float alpha)
    {
        alpha = Mathf.Clamp01(alpha);
        m.SetColor("_Color", new Color(tint.r, tint.g, tint.b, tint.a * alpha));
        m.SetColor("_EmmisionColor", new Color(glow.r * alpha, glow.g * alpha, glow.b * alpha, alpha));
        m.SetFloat("_alpha", alpha);
    }

    void Place(string name, float y, float size, float yaw)
    {
        var t = root.Find(name);
        t.localPosition = new Vector3(0, y, 0);
        t.localScale = new Vector3(size, size, 1f);
        t.localRotation = Quaternion.Euler(90f, yaw, 0f);
    }

    void SizeHand(string pivot, float length, float aspect, float pivotFromBottom, float y)
    {
        var q = root.Find(pivot).GetChild(0);
        q.localScale = new Vector3(length * aspect, length, 1f);
        q.localPosition = new Vector3(0f, y, (0.5f - pivotFromBottom) * length);
    }

    public void Show(Vector3 pos, float radius, float elapsed, float remaining, float now, float dt)
    {
        float fade = DialTiming.Fade(elapsed, remaining);
        float u = DialTiming.UnfoldProgress(elapsed);
        float outro = DialTiming.OutroProgress(remaining);
        float r = DialTiming.Radius(radius, elapsed, remaining);
        float tickP = DialTiming.TickPulse(elapsed);
        float hands = Mathf.Clamp01(u * 2f) * fade;
        root.position = pos;
        Place("Ground", 0.05f, r * 2.05f, 0f);
        SetGlow(mats["Ground"], L.FaceTint, L.FaceGlow, L.Face * fade);
        float pulse = 0.7f + 0.2f * Mathf.Sin(now * 4f) + 0.6f * tickP;
        Place("Rim", 0.06f, r * 2.12f * (1f + 0.03f * tickP), 0f);
        SetGlow(mats["Rim"], L.RimTint, L.RimGlow * pulse, Mathf.Clamp01(pulse) * fade * L.Rim);
        Place("Ticks", 0.07f, r * 2f, 0f);
        SetGlow(mats["Ticks"], L.MarkTint, L.MarkGlow, Mathf.Clamp01(u * 1.5f) * fade * L.Ticks);
        float nh = r * 0.17f;
        for (int i = 0; i < 12; i++)
        {
            float a = i * 30f * Mathf.Deg2Rad;
            var n = root.Find($"Num{i}");
            n.localPosition = new Vector3(Mathf.Sin(a) * r * 0.66f, 0.08f, Mathf.Cos(a) * r * 0.66f);
            n.localScale = new Vector3(nh, nh, 1f);
            SetGlow(mats[$"Num{i}"], L.NumTint, L.NumGlow, DialTiming.NumeralAlpha(i, elapsed) * fade * L.Nums);
        }
        float minute = DialTiming.MinuteAngle(elapsed, remaining), hour = DialTiming.HourAngle(elapsed, remaining);
        SizeHand("MinutePivot", r * 0.84f, 96f / 640f, 48f / 640f, 0.11f);
        SizeHand("HourPivot", r * 0.56f, 128f / 512f, 64f / 512f, 0.12f);
        root.Find("MinutePivot").localRotation = Quaternion.Euler(0f, minute, 0f);
        root.Find("HourPivot").localRotation = Quaternion.Euler(0f, hour, 0f);
        SetGlow(mats["Minute"], L.HandTint, L.HandGlow, hands * L.Hands);
        SetGlow(mats["Hour"], L.HandTint, L.HandGlow, hands * L.Hands);
        for (int k = 1; k <= 3; k++)
        {
            SizeHand($"MinuteSmear{k}Pivot", r * 0.84f, 96f / 640f, 48f / 640f, 0.10f);
            SizeHand($"HourSmear{k}Pivot", r * 0.56f, 128f / 512f, 64f / 512f, 0.10f);
            root.Find($"MinuteSmear{k}Pivot").localRotation = Quaternion.Euler(0f, minute + k * 8f * (1f + 2f * outro), 0f);
            root.Find($"HourSmear{k}Pivot").localRotation = Quaternion.Euler(0f, hour + k * 6f * (1f + 2f * outro), 0f);
            SetGlow(mats[$"MinuteSmear{k}"], L.SmearTint, L.SmearGlow, (0.45f - 0.12f * k) * hands * L.Smears);
            SetGlow(mats[$"HourSmear{k}"], L.SmearTint, L.SmearGlow, (0.45f - 0.12f * k) * hands * L.Smears);
        }
        Place("Gear", 0.13f, r * 0.15f, -now * 90f);
        SetGlow(mats["Gear"], L.HandTint, L.HandGlow, hands * L.Gear);

        var fx = root.Find("FX");
        fx.localPosition = new Vector3(0f, 0.12f, 0f);
        SetRadius(rim, 0.97f * r); SetRadius(orbit, 0.85f * r); SetRadius(burst, 0.15f * r); SetRadius(tick, r); SetRadius(suck, r);
        var rimEm = rim.emission; rimEm.rateOverTimeMultiplier = rimRate * fade * L.Sparkle;
        var orbEm = orbit.emission; orbEm.rateOverTimeMultiplier = orbitRate * fade * Mathf.Pow(1f - outro, 3f) * L.Orbit;
        // edit mode: a restart-simulate of 0 s is what starts a system (Play does nothing without the player loop)
        if (!burstDone) { foreach (var ps in new[] { rim, orbit, burst }) ps.Simulate(0f, false, true); burstDone = true; }
        if (!tickDone && elapsed > DialTiming.Unfold) { tick.Simulate(0f, false, true); tickDone = true; }
        if (!suckOn && outro > 0f) { suck.Simulate(0f, false, true); suckOn = true; }
        var sEm = suck.emission; sEm.rateOverTimeMultiplier = outro < 0.95f ? suckRate : 0f;
        foreach (var ps in new[] { rim, orbit, burst, tick, suck }) ps.Simulate(dt, false, false, false);
    }
}
