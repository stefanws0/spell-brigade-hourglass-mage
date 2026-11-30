namespace SpellBrigadeHourglassMage.Game;

using System;
using System.IO;
using BepInEx;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Debug screenshots, so the model can be checked in the real game instead of only in Blender renders (0.7.1/0.7.2
/// looked clean in Blender and broke in game). With Debug.Hotkey on: Ctrl+F12 saves a screenshot (select screen,
/// menu, run), and Ctrl+G (Last Grain) also saves two, 0.6 s and 3 s into the bubble. Files go to
/// BepInEx\HourglassCaptures\. Each capture logs the skinning quality the game draws Horatio with.
/// </summary>
public static class DebugCapture
{
    private static float _shotAt1 = -1f, _shotAt2 = -1f;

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
            if (k.gKey.wasPressedThisFrame) { _shotAt1 = real + 0.6f; _shotAt2 = real + 3f; }
        }
        if (_shotAt1 > 0f && real >= _shotAt1) { _shotAt1 = -1f; Shoot("lastgrain_0.6s"); }
        if (_shotAt2 > 0f && real >= _shotAt2) { _shotAt2 = -1f; Shoot("lastgrain_3s"); }
    }

    private static void Shoot(string tag) => Shoot(tag, "");

    internal static void Shoot(string tag, string sub)
    {
        var dir = Path.Combine(Paths.BepInExRootPath, "HourglassCaptures", sub);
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

    /// <summary>Renders every active camera, lowest depth first, into one texture and saves it as PNG.</summary>
    private static bool CamerasToPng(string file)
    {
        int w = Screen.width, h = Screen.height;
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
            File.WriteAllBytes(file, ImageConversion.EncodeToPNG(tex));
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
