namespace SpellBrigadeHourglassMage.Core;

using System;
using System.IO;
using System.Text.Json;

/// <summary>
/// What the mod keeps out of the game's save file (BepInEx/config/SpellBrigadeHourglassMage/save.json): the game's save
/// never contains the modded CharacterId or SkinId, so removing the mod can't leave the save in a state the game
/// doesn't understand.
/// </summary>
public sealed class ModSave
{
    public int Version { get; set; } = 1;

    /// <summary>The player had the Hourglass Mage selected when the game last saved.</summary>
    public bool Selected { get; set; }

    /// <summary>The character that is written to the game's save instead (IllusionMage by default).</summary>
    public int VanillaFallbackCharacter { get; set; } = Ids.DonorCharacterId;

    public int SelectedSkin { get; set; } = Ids.SkinId;
    public int Rank { get; set; } = 1;
    public float RankProgress { get; set; }
    public int Prestige { get; set; }
    public bool HasRank { get; set; }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    public string ToJson() => JsonSerializer.Serialize(this, Options);

    public static ModSave FromJson(string json)
    {
        try
        {
            return JsonSerializer.Deserialize<ModSave>(json) ?? new ModSave();
        }
        catch (JsonException)
        {
            return new ModSave();
        }
    }

    public static ModSave Load(string path) => File.Exists(path) ? FromJson(File.ReadAllText(path)) : new ModSave();

    public void Save(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var tmp = path + ".tmp";
        File.WriteAllText(tmp, ToJson());
        if (File.Exists(path)) File.Replace(tmp, path, null);
        else File.Move(tmp, path);
    }

    /// <summary>The SelectedCharacter to write into the game's save.</summary>
    public static int VanillaSelection(int selected, int fallback) =>
        selected == Ids.CharacterId ? (fallback is >= 0 and <= 16 ? fallback : Ids.DonorCharacterId) : selected;
}
