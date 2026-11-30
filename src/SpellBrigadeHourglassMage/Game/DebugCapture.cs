namespace SpellBrigadeHourglassMage.Game;

using System;
using System.IO;
using System.Threading.Tasks;
using BepInEx;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Debug screenshots, so the model can be checked in the real game instead of only in Blender renders (0.7.1/0.7.2
/// looked clean in Blender and broke in game). With Debug.Hotkey on: Ctrl+F12 saves a screenshot (select screen,
/// menu, run), and Ctrl+G (Last Grain) also saves seven, 0.1, 0.4, 0.6, 2, 3, 5.5 and 6.1 s into the bubble. Borrowed
/// Time's Ctrl+B (pin watches on the nearest enemies) saves three, 0.2, 1.5 and 2.9 s after the pin (<see cref="Schedule"/>).
/// Files go to BepInEx\HourglassCaptures\. Each capture logs the skinning quality the game draws Horatio with.
/// </summary>
public static class DebugCapture
{
    // seconds after Ctrl+G (Last Grain) to shoot, only with Debug.CaptureOnHotkey: ONE shot (0.7.16 took seven, each a
    // full 4K camera re-render + PNG encode on the main thread: the game hitched every time)
    private static readonly float[] GrainTimes = { 2f };
    private static readonly float[] Due = new float[GrainTimes.Length];

    // seconds after Ctrl+B (Borrowed Time) to shoot: the watch popping in, banking, close to the burst
    public static readonly float[] WatchTimes = { 1.5f };

    /// <summary>Largest width a camera-rendered shot is made at (the game runs at up to 4K).</summary>
    private const int MaxWidth = 1920;
    private static readonly System.Collections.Generic.List<(float At, string Tag)> Queued = new();

    /// <summary>Queues shots <paramref name="times"/> seconds from now (real time), tagged <paramref name="prefix"/>_&lt;t&gt;s.</summary>
    public static void Schedule(string prefix, float[] times)
    {
        if (!ModConfig.CaptureOnHotkey.Value) return;
        float real = Time.realtimeSinceStartup;
        foreach (var t in times) Queued.Add((real + t, FormattableString.Invariant($"{prefix}_{t:0.0#}s")));
    }

    private static readonly System.Collections.Generic.List<(float at, string tag)> Pending = new();
    private static readonly System.Collections.Generic.HashSet<string> Seen = new();

    /// <summary>
    /// 0.8.12, Debug.SkinCaptures: a Horatio skin model appeared (or played its Select): queue screenshots of it, once
    /// per skin, scene and kind, into HourglassCaptures\skins. Stefan only has to open each screen.
    /// </summary>
    public static void SkinShown(string skin, bool menu, string what)
    {
        if (!ModConfig.SkinCaptures.Value) return;
        string scene;
        try { scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name; } catch { scene = "scene"; }
        string where = menu ? "select" : scene;
        string key = $"{skin}_{where}_{what}";
        if (!Seen.Add(key)) return;
        float now = Time.realtimeSinceStartup;
        if (what == "shown")
        {
            Pending.Add((now + 1.5f, key + "_a"));
            Pending.Add((now + 4f, key + "_b"));
        }
        else Pending.Add((now + 1f, key));
    }

    public static void Tick(float real)
    {
        for (int i = Queued.Count - 1; i >= 0; i--)
            if (real >= Queued[i].At)
            {
                var tag = Queued[i].Tag;
                Queued.RemoveAt(i);
                Shoot(tag);
            }

        for (int i = Pending.Count - 1; i >= 0; i--)
            if (real >= Pending[i].at)
            {
                var tag = Pending[i].tag;
                Pending.RemoveAt(i);
                Shoot(tag, "skins");
            }

        if (!ModConfig.DebugHotkey.Value) return;
        var k = Keyboard.current;
        if (k != null && (k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed))
        {
            if (k.f12Key.wasPressedThisFrame) Shoot("manual");
            if (k.gKey.wasPressedThisFrame && ModConfig.CaptureOnHotkey.Value)
                for (int i = 0; i < GrainTimes.Length; i++) Due[i] = real + GrainTimes[i];
        }
        for (int i = 0; i < GrainTimes.Length; i++)
            if (Due[i] > 0f && real >= Due[i])
            {
                Due[i] = -1f;
                Shoot($"lastgrain_{GrainTimes[i]:0.0#}s");
            }
    }

    /// <summary>Frame of the last shot (a shot re-renders the cameras: the self-test leaves that frame out of its timings).</summary>
    public static int LastShotFrame = -10;

    /// <summary>One shot now into HourglassCaptures\<paramref name="subdir"/> (the visual self-test).</summary>
    public static void ShootInto(string subdir, string tag) => Shoot(tag, subdir);

    internal static void Shoot(string tag, string? subdir = null)
    {
        LastShotFrame = Time.frameCount;
        var dir = Path.Combine(Paths.BepInExRootPath, "HourglassCaptures");
        if (!string.IsNullOrEmpty(subdir)) dir = Path.Combine(dir, subdir);
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"hg_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{tag}.png");
        string how;
        try
        {
            // the whole screen, UI included; written at the end of the frame. An engine call the game build may have
            // stripped: if so it throws here and the cameras are read back instead.
            ScreenCapture.CaptureScreenshot(file);
            how = "screen";
        }
        catch (Exception ex)
        {
            ModLog.InfoOnce("capture-fallback", $"Debug capture: ScreenCapture unavailable ({ex.GetType().Name}); rendering the cameras instead (no overlay UI).");
            how = CamerasToPng(file) ? "cameras" : "failed";
        }
        string skin;
        try { skin = QualitySettings.skinWeights.ToString(); } catch { skin = "unknown"; }
        ModLog.Info($"Debug capture ({how}) -> {file} (skin weights {skin}, {Screen.width}x{Screen.height}).");
    }

    /// <summary>
    /// 0.9.17: a close-up into HourglassCaptures\<paramref name="subdir"/>: the main camera, moved sideways to centre
    /// <paramref name="target"/> and narrowed to show <paramref name="halfHeight"/> above and below it, renders one frame
    /// into a texture (its own post-processing, no UI) and is put straight back. False when it couldn't.
    /// </summary>
    public static bool CloseUp(string subdir, string tag, Vector3 target, float halfHeight)
    {
        var cam = Camera.main;
        if (cam == null) return false;
        LastShotFrame = Time.frameCount;
        var dir = Path.Combine(Path.Combine(Paths.BepInExRootPath, "HourglassCaptures"), subdir);
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"hg_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{tag}.png");
        var tr = cam.transform;
        Vector3 pos = tr.position;
        float fov = cam.fieldOfView, ortho = cam.orthographicSize;
        int w = 1600, h = Mathf.Max(1, 1600 * Screen.height / Mathf.Max(1, Screen.width));
        var rt = RenderTexture.GetTemporary(w, h, 24);
        var prevActive = RenderTexture.active;
        try
        {
            Vector3 fwd = tr.forward;
            float d = Vector3.Dot(target - pos, fwd);
            if (d <= 0.1f) return false;
            tr.position = target - fwd * d;
            if (cam.orthographic) cam.orthographicSize = halfHeight;
            else cam.fieldOfView = 2f * Mathf.Atan(halfHeight / d) * Mathf.Rad2Deg;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            byte[] png = ImageConversion.EncodeToPNG(tex);
            Task.Run(() => File.WriteAllBytes(file, png));
            UnityEngine.Object.Destroy(tex);
            ModLog.Info($"Debug capture (close-up) -> {file}.");
            return true;
        }
        catch (Exception ex)
        {
            ModLog.Info($"Debug capture: close-up failed ({ex.Message}).");
            return false;
        }
        finally
        {
            cam.targetTexture = null;
            tr.position = pos;
            cam.fieldOfView = fov;
            cam.orthographicSize = ortho;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    /// <summary>
    /// 0.9.18 spin check: like <see cref="CloseUp"/>, but returns the frame as luminance (row 0 at the bottom), with the
    /// pixels per metre at the target and the camera's view of the ground (|forward.y|: a flat disc's height on screen
    /// over its width). Saves a PNG too when <paramref name="tag"/> is given. Null when it couldn't.
    /// </summary>
    public static (float[] Gray, int W, int H, float PxPerM, float Flat)? CloseUpGray(string subdir, string? tag, Vector3 target, float halfHeight)
    {
        var cam = Camera.main;
        if (cam == null) return null;
        LastShotFrame = Time.frameCount;
        var tr = cam.transform;
        Vector3 pos = tr.position;
        float fov = cam.fieldOfView, ortho = cam.orthographicSize;
        int w = 1200, h = Mathf.Max(1, 1200 * Screen.height / Mathf.Max(1, Screen.width)); // round 4: 800 left smooth layers untrackable
        var rt = RenderTexture.GetTemporary(w, h, 24);
        var prevActive = RenderTexture.active;
        try
        {
            Vector3 fwd = tr.forward;
            float d = Vector3.Dot(target - pos, fwd);
            if (d <= 0.1f) return null;
            tr.position = target - fwd * d;
            if (cam.orthographic) cam.orthographicSize = halfHeight;
            else cam.fieldOfView = 2f * Mathf.Atan(halfHeight / d) * Mathf.Rad2Deg;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            var px = tex.GetPixels32();
            var gray = new float[w * h];
            for (int i = 0; i < gray.Length; i++) gray[i] = 0.2126f * px[i].r + 0.7152f * px[i].g + 0.0722f * px[i].b;
            if (tag != null)
            {
                var dir = Path.Combine(Path.Combine(Paths.BepInExRootPath, "HourglassCaptures"), subdir);
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"hg_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{tag}.png");
                byte[] png = ImageConversion.EncodeToPNG(tex);
                Task.Run(() => File.WriteAllBytes(file, png));
            }

            UnityEngine.Object.Destroy(tex);
            return (gray, w, h, h / (2f * halfHeight), Mathf.Abs(fwd.y));
        }
        catch (Exception ex)
        {
            ModLog.Info($"Debug capture: gray close-up failed ({ex.Message}).");
            return null;
        }
        finally
        {
            cam.targetTexture = null;
            tr.position = pos;
            cam.fieldOfView = fov;
            cam.orthographicSize = ortho;
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
        }
    }

    /// <summary>
    /// 0.9.20: a screenshot WITH the UI (the outfit menu): at the end of the frame the back buffer is read whole, as the
    /// Test Kit does (ScreenCapture is stripped). Falls back to the camera shot without UI when there's no runner.
    /// </summary>
    /// <summary>The live runner, for the UI shots' coroutine (set every frame by HourglassRunner).</summary>
    public static HourglassRunner? Runner;

    public static void ShootUi(string subdir, string tag)
    {
        var runner = Runner;
        if (runner == null)
        {
            ShootInto(subdir, tag);
            return;
        }

        BepInEx.Unity.IL2CPP.Utils.MonoBehaviourExtensions.StartCoroutine(runner, UiShot(subdir, tag));
    }

    private static System.Collections.IEnumerator UiShot(string subdir, string tag)
    {
        yield return new WaitForEndOfFrame();
        try
        {
            int w = Screen.width, h = Screen.height;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            byte[] png = ImageConversion.EncodeToPNG(tex);
            UnityEngine.Object.Destroy(tex);
            var dir = Path.Combine(Path.Combine(Paths.BepInExRootPath, "HourglassCaptures"), subdir);
            Directory.CreateDirectory(dir);
            var file = Path.Combine(dir, $"hg_{DateTime.Now:yyyyMMdd_HHmmss_fff}_{tag}.png");
            Task.Run(() => File.WriteAllBytes(file, png));
            ModLog.Info($"Debug capture (screen with UI) -> {file}.");
        }
        catch (Exception ex)
        {
            ModLog.Info($"Debug capture: UI shot failed ({ex.Message}).");
        }
    }

    /// <summary>Renders every active camera, lowest depth first, into one texture and saves it as PNG.</summary>
    private static bool CamerasToPng(string file)
    {
        int w = Screen.width, h = Screen.height;
        if (w > MaxWidth)
        {
            h = Mathf.Max(1, h * MaxWidth / w);
            w = MaxWidth;
        }

        var rt = RenderTexture.GetTemporary(w, h, 24);
        var all = Camera.allCameras;            // an Il2Cpp array: copy it out to sort it
        var cams = new System.Collections.Generic.List<Camera>();
        foreach (var c in all) cams.Add(c);
        cams.Sort((a, b) => a.depth.CompareTo(b.depth));
        var prevActive = RenderTexture.active;
        try
        {
            foreach (var cam in cams)
            {
                if (cam == null || !cam.isActiveAndEnabled || cam.targetTexture != null) continue;
                cam.targetTexture = rt;
                try { cam.Render(); } finally { cam.targetTexture = null; }
            }
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            byte[] png = ImageConversion.EncodeToPNG(tex);
            Task.Run(() => File.WriteAllBytes(file, png)); // the disk write off the main thread
            UnityEngine.Object.Destroy(tex);
            return true;
        }
        catch (Exception ex)
        {
            ModLog.Info($"Debug capture failed: {ex.Message}");
            return false;
        }
        finally
        {
            RenderTexture.active = prevActive;
            RenderTexture.ReleaseTemporary(rt);
        }
    }
}
