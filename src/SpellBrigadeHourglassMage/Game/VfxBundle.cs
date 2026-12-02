namespace SpellBrigadeHourglassMage.Game;

using System;
using System.IO;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The mod's own Unity AssetBundle (unity/HourglassVfx, 0.6.0): the clock dial and the slowed-enemy effect as prefabs
/// with real particle systems (curves, flipbooks, prewarm) authored in Unity. Loaded once, asynchronously (the
/// synchronous LoadFromFile/LoadAsset are stripped from this game build), polled from HourglassRunner. Until it is
/// ready, or if anything fails, the callers fall back to the 0.5.0 dial (game shader built in code) and then 0.4.1.
/// </summary>
internal static class VfxBundle
{
    public const string FileName = "HourglassVfx.bundle";
    public const string DialName = "HourglassVfx_Dial";
    public const string SlowedName = "HourglassVfx_Slowed";

    private enum Stage { Idle, LoadingBundle, LoadingDial, LoadingSlowed, Ready, Failed }

    private static Stage _stage = Stage.Idle;
    private static AssetBundleCreateRequest? _bundleReq;
    private static AssetBundleRequest? _assetReq;
    private static AssetBundle? _bundle;
    private static float _started;

    public static GameObject? Dial { get; private set; }
    public static GameObject? Slowed { get; private set; }

    /// <summary>
    /// Ready and still loaded. 0.6.0 lost the prefabs at the first scene change: Unity's UnloadUnusedAssets frees
    /// bundle assets nothing native references (our managed wrapper doesn't count), so the dial quietly fell back to
    /// the code-built one. They are now marked DontUnloadUnusedAsset; if they vanish anyway, the bundle loads again.
    /// </summary>
    public static bool Ready
    {
        get
        {
            if (_stage != Stage.Ready) return false;
            if (Dial != null) return true;
            ModLog.Warn("VFX bundle prefab was unloaded by the game; loading the bundle again.");
            if (_bundle != null) _bundle.Unload(false);
            _bundle = null;
            Dial = Slowed = null;
            _stage = Stage.Idle;
            return false;
        }
    }

    /// <summary>Called every frame; starts the load on the first call and advances it.</summary>
    public static void Tick()
    {
        if (_stage is Stage.Ready or Stage.Failed) return;
        if (!ModConfig.UseVfxBundle.Value) return;
        switch (_stage)
        {
            case Stage.Idle:
                var path = Path.Combine(TextureFiles.Folder, FileName);
                if (!File.Exists(path))
                {
                    Fail($"{FileName} not found next to the mod");
                    return;
                }

                ModLog.Step("VfxBundle: LoadFromFileAsync");
                _started = Time.realtimeSinceStartup;
                _bundleReq = AssetBundle.LoadFromFileAsync(path);
                _stage = Stage.LoadingBundle;
                return;
            case Stage.LoadingBundle:
                if (_bundleReq == null || !_bundleReq.isDone) return;
                _bundle = _bundleReq.assetBundle;
                if (_bundle == null)
                {
                    Fail("the bundle did not load (built for another Unity version?)");
                    return;
                }

                _assetReq = _bundle.LoadAssetAsync(DialName, Il2CppInterop.Runtime.Il2CppType.Of<GameObject>());
                _stage = Stage.LoadingDial;
                return;
            case Stage.LoadingDial:
                if (_assetReq == null || !_assetReq.isDone) return;
                Dial = _assetReq.asset?.TryCast<GameObject>();
                if (Dial != null) Dial.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                if (Dial == null)
                {
                    Fail($"{DialName} missing from the bundle");
                    return;
                }

                _assetReq = _bundle!.LoadAssetAsync(SlowedName, Il2CppInterop.Runtime.Il2CppType.Of<GameObject>());
                _stage = Stage.LoadingSlowed;
                return;
            case Stage.LoadingSlowed:
                if (_assetReq == null || !_assetReq.isDone) return;
                Slowed = _assetReq.asset?.TryCast<GameObject>();
                if (Slowed != null) Slowed.hideFlags |= HideFlags.DontUnloadUnusedAsset;
                _stage = Stage.Ready;
                ModLog.Info($"VFX bundle loaded in {(Time.realtimeSinceStartup - _started) * 1000f:0} ms: {DialName}" +
                            (Slowed != null ? $", {SlowedName}" : $" ({SlowedName} missing: slowed enemies use the code effect)") + ".");
                return;
        }
    }

    private static void Fail(string why)
    {
        _stage = Stage.Failed;
        ModLog.Warn($"VFX bundle not used: {why}. The dial falls back to the game-shader dial (0.5.0) or the painted dial.");
    }

    /// <summary>
    /// A material for a bundle renderer: rebuilt from one of the game's MagicGlow materials when the game's shader is
    /// in memory (its noise textures come along), with the bundle material's mask and colours; else a copy of the
    /// bundle material, whose stand-in shader renders on its own.
    /// </summary>
    public static Material Instance(Material source, string name, Texture? maskOverride = null)
    {
        Texture? mask = maskOverride;
        if (mask == null && source.HasProperty(Props.Id("_diffuse"))) mask = source.GetTexture(Props.Id("_diffuse"));
        Color tint = source.HasProperty(Props.Id("_Color")) ? source.GetColor(Props.Id("_Color")) : Color.white;
        Color glow = source.HasProperty(Props.Id("_EmmisionColor")) ? source.GetColor(Props.Id("_EmmisionColor")) : Color.white;
        if (source.shader != null && source.shader.name == GameVfx.GlowShader && GameVfx.Available)
        {
            var g = GameVfx.Glow(name, mask, tint, glow, source.renderQueue);
            if (g != null) return g;
        }

        var m = new Material(source) { name = "HourglassMage_" + name };
        m.hideFlags = HideFlags.HideAndDontSave;
        if (maskOverride != null && m.HasProperty(Props.Id("_diffuse")))
        {
            m.SetTexture(Props.Id("_diffuse"), maskOverride);
            m.SetTexture(Props.Id("_Emmision"), maskOverride);
        }

        return m;
    }

    /// <summary>Instantiates a bundle prefab and gives every mesh renderer its own (game-shader) material.</summary>
    public static GameObject Spawn(GameObject prefab, Transform? parent, Func<string, Texture?>? maskFor = null)
    {
        var go = parent != null ? UObject.Instantiate(prefab, parent) : UObject.Instantiate(prefab);
        go.name = prefab.name;
        foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
        {
            var src = r.sharedMaterial;
            if (src == null) continue;
            r.sharedMaterial = Instance(src, prefab.name + "_" + r.gameObject.name, maskFor?.Invoke(r.gameObject.name));
        }

        return go;
    }
}
