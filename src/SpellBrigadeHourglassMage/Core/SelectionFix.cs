namespace SpellBrigadeHourglassMage.Core;

/// <summary>0.8.14: the answers LocalPlayer's selection getters must give while the Hourglass Mage is selected.</summary>
public static class SelectionFix
{

    /// <summary>
    /// 0.8.14: what LocalPlayer.GetSelectedCharacter must answer. The game's getter checks the stored id against its
    /// own enum (compiled into the getter, so the IsValidCharacter patch never sees it) and answers Reginald (0) for
    /// the Hourglass Mage; the outfit menu then listed Reginald's skins and a click selected Reginald. While the stored
    /// field is the Hourglass Mage (and he exists), the answer is him; any other answer stands.
    /// </summary>
    public static int Character(int field, int answered, bool characterReady) =>
        field == Ids.CharacterId && characterReady ? Ids.CharacterId : answered;

    /// <summary>
    /// 0.8.14: what LocalPlayer.GetSelectedSkin must answer for the Hourglass Mage: his stored skin when it is one of
    /// his and enabled, else his first skin (never the 0 the game falls back to, which is Reginald's).
    /// </summary>
    public static int Skin(int field, int answered, int storedSkin, System.Func<int, bool> usable) =>
        field != Ids.CharacterId ? answered : (Skins.IsOurs(storedSkin) && usable(storedSkin) ? storedSkin : Ids.SkinId);
}
