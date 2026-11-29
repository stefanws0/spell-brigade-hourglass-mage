namespace SpellBrigadeHourglassMage.Game;

using System.Collections.Generic;
using System.IO;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

/// <summary>PNG files shipped next to the DLL, loaded once as textures or sprites.</summary>
internal static class TextureFiles
{
    private static readonly Dictionary<string, Texture2D?> Textures = new();
    private static readonly Dictionary<string, Sprite?> Sprites = new();

    public static string Folder => Path.GetDirectoryName(typeof(TextureFiles).Assembly.Location) ?? ".";

    public static Texture2D? Texture(string file, bool mipmaps = true, TextureWrapMode wrap = TextureWrapMode.Clamp)
    {
        if (Textures.TryGetValue(file, out var cached)) return cached;
        Texture2D? tex = null;
        var path = Path.Combine(Folder, file);
        if (!File.Exists(path)) ModLog.Warn($"{file} not found next to the DLL ({Folder}).");
        else
        {
            ModLog.Step($"TextureFiles: LoadImage {file}");
            tex = new Texture2D(2, 2, TextureFormat.RGBA32, mipmaps);
            if (!ImageConversion.LoadImage(tex, (Il2CppStructArray<byte>)File.ReadAllBytes(path)))
            {
                ModLog.Error($"{file} could not be decoded.");
                tex = null;
            }
            else
            {
                tex.name = Path.GetFileNameWithoutExtension(file);
                tex.hideFlags = HideFlags.HideAndDontSave;
                tex.wrapMode = wrap;
            }
        }

        Textures[file] = tex;
        return tex;
    }

    /// <summary>A sprite covering the whole PNG, pivot in the middle, 100 pixels per unit (like the game's portraits).</summary>
    public static Sprite? Sprite(string file)
    {
        if (Sprites.TryGetValue(file, out var cached)) return cached;
        var tex = Texture(file, false);
        Sprite? s = null;
        if (tex != null)
        {
            s = UnityEngine.Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            s.hideFlags = HideFlags.HideAndDontSave;
        }

        Sprites[file] = s;
        return s;
    }
}
