namespace SpellBrigadeHourglassMage.Spell;

/// <summary>0.9.23: which end-of-run rows are a Horatio's, and which texts on them name the host spell (pure, tested).</summary>
public static class EndScreen
{
    /// <summary>
    /// A row is Horatio's when its player's character is Horatio, or (the save keeps a vanilla stand-in for the modded
    /// character) it is this machine's player and this machine's last run was played as Horatio. 0.8.20: a Horatio in
    /// his prestige skin starts with the Fist, not Borrowed Time, so his row is a plain one (an Orb he bought stays an Orb).
    /// </summary>
    public static bool IsHoratioRow(int character, int horatio, ulong client, ulong localClient, bool lastRunHoratio,
        int skin = Core.Ids.SkinId) =>
        character == horatio && Core.SkinUnlocks.HoldsBorrowedTime(skin) || client == localClient && lastRunHoratio;

    /// <summary>A text on the host spell's entry is renamed when it is the host spell's own title (any case/spacing).</summary>
    public static bool ShouldRename(string? text, string? hostTitle, string ourName)
    {
        if (string.IsNullOrWhiteSpace(text) || string.IsNullOrWhiteSpace(hostTitle)) return false;
        string a = text!.Trim(), b = hostTitle!.Trim();
        return a != ourName && string.Equals(a, b, System.StringComparison.OrdinalIgnoreCase);
    }
}
