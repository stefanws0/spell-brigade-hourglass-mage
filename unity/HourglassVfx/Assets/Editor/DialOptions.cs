// Style options for the Last Grain dial (0.6.x review): renders each look from the game's camera, plus an empty-ground
// frame for measuring, and (only when the local reference textures exist in Assets/LocalRef, which is gitignored and
// never bundled) a stand-in of the game's Solarflare floor at the same camera and scale.
//   Unity.exe -batchmode -quit -projectPath unity/HourglassVfx -executeMethod DialOptions.Render -logFile -
// Frames go to Options/<look>/NNN.png (gitignored); tools/vfx_options.py measures them and makes the GIFs.
using System.Collections.Generic;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public static class DialOptions
{
    static Color C(float r, float g, float b) => new Color(r, g, b, 1f);

    public static List<DialLook> Looks()
    {
        var pale = C(1f, 0.93f, 0.72f);
        // Solarflare's floor (measured): saturated yellow at mean sat ~0.49, value ~0.58, its hottest pixels ~0.78
        // (no bloom blow-out), visible over ~2/3 of its disc. Every option keeps its glows low (no HDR blow-out) and its
        // tints about as saturated; they differ in hue and in how much of the dial they draw.
        return new List<DialLook>
        {
            DialLook.Current,
            new DialLook   // A: warm gold, a light warm face, white-gold marks: closest to Solarflare
            {
                Name = "A_sunlit_gold",
                FaceTint = C(1f, 0.84f, 0.38f), FaceGlow = C(0.22f, 0.16f, 0.04f), Face = 0.58f,
                RimTint = C(1f, 0.86f, 0.42f), RimGlow = C(0.38f, 0.3f, 0.1f), Rim = 0.75f,
                MarkTint = C(1f, 0.93f, 0.66f), MarkGlow = C(0.3f, 0.26f, 0.14f), Ticks = 0.75f,
                NumTint = C(1f, 0.93f, 0.66f), NumGlow = C(0.3f, 0.26f, 0.14f), Nums = 0.85f,
                HandTint = C(0.88f, 0.79f, 0.48f), HandGlow = C(0.4f, 0.32f, 0.14f), Hands = 0.95f, Gear = 0.95f,
                SmearTint = C(1f, 0.8f, 0.35f), SmearGlow = C(0.2f, 0.14f, 0.04f), Smears = 0.5f,
                Sparkle = 0.6f, Orbit = 0.6f, Particles = C(0.58f, 0.49f, 0.24f),
            },
            new DialLook   // B: sand / amber, softer and browner, more drifting sand
            {
                Name = "B_amber_sand",
                FaceTint = C(0.9f, 0.64f, 0.32f), FaceGlow = C(0.16f, 0.1f, 0.03f), Face = 0.55f,
                RimTint = C(0.95f, 0.7f, 0.36f), RimGlow = C(0.28f, 0.18f, 0.06f), Rim = 0.62f,
                MarkTint = C(0.98f, 0.8f, 0.5f), MarkGlow = C(0.22f, 0.16f, 0.07f), Ticks = 0.6f,
                NumTint = C(0.98f, 0.8f, 0.5f), NumGlow = C(0.22f, 0.16f, 0.07f), Nums = 0.65f,
                HandTint = C(0.88f, 0.72f, 0.42f), HandGlow = C(0.3f, 0.22f, 0.08f), Hands = 0.85f, Gear = 0.85f,
                SmearTint = C(0.9f, 0.66f, 0.34f), SmearGlow = C(0.14f, 0.09f, 0.03f), Smears = 0.4f,
                Sparkle = 0.35f, Orbit = 1.4f, Particles = C(0.56f, 0.43f, 0.24f),
            },
            new DialLook   // C: "frozen time": pale ice-blue face and rim, gold numerals and hands
            {
                Name = "C_frozen_time",
                FaceTint = C(0.5f, 0.82f, 1f), FaceGlow = C(0.06f, 0.14f, 0.2f), Face = 0.52f,
                RimTint = C(0.55f, 0.86f, 1f), RimGlow = C(0.14f, 0.26f, 0.34f), Rim = 0.7f,
                MarkTint = C(0.62f, 0.9f, 1f), MarkGlow = C(0.12f, 0.22f, 0.28f), Ticks = 0.65f,
                NumTint = C(1f, 0.84f, 0.42f), NumGlow = C(0.3f, 0.22f, 0.06f), Nums = 0.85f,
                HandTint = C(0.88f, 0.76f, 0.40f), HandGlow = C(0.36f, 0.26f, 0.08f), Hands = 0.9f, Gear = 0.9f,
                SmearTint = C(0.5f, 0.82f, 1f), SmearGlow = C(0.08f, 0.16f, 0.22f), Smears = 0.4f,
                Sparkle = 0.5f, Orbit = 0.5f, Particles = C(0.40f, 0.56f, 0.65f),
            },
            new DialLook   // D: minimal: only the rim and the hands (with the gear); no face, ticks or numerals
            {
                Name = "D_minimal",
                Face = 0f, Ticks = 0f, Nums = 0f,
                RimTint = C(1f, 0.84f, 0.38f), RimGlow = C(0.4f, 0.3f, 0.08f), Rim = 0.85f,
                HandTint = C(0.88f, 0.76f, 0.37f), HandGlow = C(0.42f, 0.32f, 0.1f), Hands = 1f, Gear = 1f,
                SmearTint = C(1f, 0.8f, 0.35f), SmearGlow = C(0.2f, 0.14f, 0.04f), Smears = 0.45f,
                Sparkle = 0.45f, Orbit = 0.3f, Particles = C(0.58f, 0.49f, 0.24f),
            },
            new DialLook   // E: a sand vortex; the dial only faint underneath
            {
                Name = "E_sand_vortex",
                FaceTint = C(0.95f, 0.72f, 0.34f), FaceGlow = C(0.1f, 0.06f, 0.02f), Face = 0.2f,
                RimTint = C(0.95f, 0.74f, 0.38f), RimGlow = C(0.2f, 0.14f, 0.05f), Rim = 0.3f,
                MarkTint = C(0.98f, 0.82f, 0.5f), MarkGlow = C(0.14f, 0.1f, 0.05f), Ticks = 0.2f, Nums = 0f,
                HandTint = C(0.88f, 0.74f, 0.40f), HandGlow = C(0.2f, 0.15f, 0.06f), Hands = 0.4f, Gear = 0.4f,
                SmearTint = C(0.95f, 0.74f, 0.38f), SmearGlow = C(0.1f, 0.07f, 0.02f), Smears = 0.25f,
                Sparkle = 0.9f, Orbit = 3.0f, Particles = C(0.61f, 0.46f, 0.23f),
            },
        };
    }

    const float Fps = 15f, Duration = 4f;
    static float Radius => float.TryParse(System.Environment.GetEnvironmentVariable("DIAL_RADIUS"), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var r) ? r : 6f;

    public static void Render()
    {
        HourglassVfxBuilder.Setup();
        var outRoot = Path.GetFullPath(System.Environment.GetEnvironmentVariable("OPTIONS_OUT") ?? "Options");
        if (Directory.Exists(outRoot)) Directory.Delete(outRoot, true);
        Directory.CreateDirectory(outRoot);
        var (cam, rt) = Scene();
        var dialPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(HourglassVfxBuilder.DialPrefab);
        int frames = Mathf.RoundToInt(Duration * Fps) + 4;

        // empty ground, for measuring (rendered a few times first: the first frames of a new scene are not settled)
        for (int i = 0; i < 4; i++) Save(cam, rt, Path.Combine(outRoot, "ground.png"));

        var only = System.Environment.GetEnvironmentVariable("OPTIONS_ONLY");
        foreach (var look in Looks())
        {
            if (!string.IsNullOrEmpty(only) && !only.Split(',').Contains(look.Name)) continue;
            var dial = (GameObject)PrefabUtility.InstantiatePrefab(dialPrefab);
            if (look.Orbit > 1f) { var m = dial.transform.Find("FX/SandOrbit").GetComponent<ParticleSystem>().main; m.maxParticles = 1200; }
            var driver = new PreviewDialDriver(dial, look);
            var dir = Path.Combine(outRoot, look.Name); Directory.CreateDirectory(dir);
            for (int f = 0; f < frames; f++)
            {
                float t = f / Fps;
                driver.Show(Vector3.zero, Radius, t, Mathf.Max(0f, Duration - t), t, 1f / Fps);
                Save(cam, rt, Path.Combine(dir, $"{f:000}.png"));
            }
            Object.DestroyImmediate(dial);
            Debug.Log("HGVFX option " + look.Name);
        }

        // the reference: the game's Solarflare floor texture drawn the way its material draws it (URP particle unlit,
        // alpha blended, base colour (1, 0.914, 0.169, 0.588), spinning), at the same radius; local only
        var floorTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LocalRef/SolarflareFloor.png");
        var introTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/LocalRef/SolarflareIntro.png");
        if (floorTex != null && string.IsNullOrEmpty(only))
        {
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            var floor = Disc("SolarflareFloor", sh, floorTex, new Color(1f, 0.914f, 0.169f, 0.588f), false);
            var intro = introTex != null ? Disc("SolarflareIntro", sh, introTex, new Color(2f, 1.29f, 0f, 0.588f), true) : null;
            var dir = Path.Combine(outRoot, "Z_solarflare_reference"); Directory.CreateDirectory(dir);
            for (int f = 0; f < frames; f++)
            {
                float t = f / Fps;
                float fade = Mathf.Clamp01(t / 0.15f) * Mathf.Clamp01((Duration - t) / 0.3f);
                floor.transform.rotation = Quaternion.Euler(90f, t * 40f, 0f);
                floor.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", new Color(1f, 0.914f, 0.169f, 0.588f * fade));
                if (intro != null)
                {
                    float k = Mathf.Clamp01(1f - t / 0.5f);
                    intro.transform.localScale = Vector3.one * Radius * 2f * (0.6f + 0.4f * (1f - k));
                    intro.GetComponent<Renderer>().sharedMaterial.SetColor("_BaseColor", new Color(2f, 1.29f, 0f, 0.588f * k));
                }
                Save(cam, rt, Path.Combine(dir, $"{f:000}.png"));
            }
        }
        Debug.Log("HGVFX options rendered -> " + outRoot);
    }

    static GameObject Disc(string name, Shader sh, Texture2D tex, Color c, bool additive)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
        go.name = name;
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.position = new Vector3(0f, 0.05f, 0f);
        go.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        go.transform.localScale = Vector3.one * Radius * 2f;
        var m = new Material(sh);
        m.SetTexture("_BaseMap", tex);
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Surface", 1f);
        m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        m.SetFloat("_DstBlend", (float)(additive ? BlendMode.One : BlendMode.OneMinusSrcAlpha));
        m.SetFloat("_ZWrite", 0f);
        m.SetOverrideTag("RenderType", "Transparent");
        m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        m.renderQueue = 3000;
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    static (Camera, RenderTexture) Scene()
    {
        UnityEditor.SceneManagement.EditorSceneManager.NewScene(UnityEditor.SceneManagement.NewSceneSetup.EmptyScene);
        var camGo = new GameObject("Cam");
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 34f; cam.allowHDR = true;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.16f, 0.2f, 0.15f);
        var target = new Vector3(0f, 0.4f, 0f); var el = 58f * Mathf.Deg2Rad;
        camGo.transform.position = target + new Vector3(0f, Mathf.Sin(el), -Mathf.Cos(el)) * 25f;
        camGo.transform.LookAt(target);
        camGo.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        var vol = new GameObject("Volume").AddComponent<Volume>(); vol.isGlobal = true;
        var profile = ScriptableObject.CreateInstance<VolumeProfile>();
        var bloom = profile.Add<Bloom>(true); bloom.intensity.Override(1.2f); bloom.threshold.Override(0.9f); bloom.scatter.Override(0.6f);
        vol.profile = profile;
        var sun = new GameObject("Sun").AddComponent<Light>(); sun.type = LightType.Directional; sun.intensity = 1.2f;
        sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);
        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane); ground.transform.localScale = new Vector3(4f, 1f, 4f);
        var gm = new Material(Shader.Find("Universal Render Pipeline/Lit")); gm.SetColor("_BaseColor", new Color(0.33f, 0.36f, 0.24f));
        ground.GetComponent<Renderer>().sharedMaterial = gm;
        var hero = GameObject.CreatePrimitive(PrimitiveType.Capsule); hero.transform.position = new Vector3(0f, 1f, 0f);
        hero.transform.localScale = new Vector3(0.7f, 1f, 0.7f);
        var hm = new Material(Shader.Find("Universal Render Pipeline/Lit")); hm.SetColor("_BaseColor", new Color(0.45f, 0.3f, 0.6f));
        hero.GetComponent<Renderer>().sharedMaterial = hm;
        var rt = new RenderTexture(720, 480, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
        cam.targetTexture = rt;
        return (cam, rt);
    }

    static void Save(Camera cam, RenderTexture rt, string path)
    {
        cam.Render();
        RenderTexture.active = rt;
        var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        RenderTexture.active = null;
    }
}
