namespace SpellBrigadeHourglassMage.Tests;

using SpellBrigadeHourglassMage.Core;
using Xunit;

/// <summary>
/// 0.8.14: the game's GetSelectedCharacter/GetSelectedSkin answer Reginald (0) for the Hourglass Mage; the outfit menu
/// then listed Reginald's skins and a click selected Reginald. The patches answer from the stored selection instead.
/// </summary>
public class SelectionFixTests
{
    private const int Reginald = 0, Eugenie = 15;

    [Fact]
    public void HoratioStoredMeansHoratioAnswered()
    {
        Assert.Equal(Ids.CharacterId, SelectionFix.Character(Ids.CharacterId, Reginald, characterReady: true));
    }

    [Fact]
    public void OtherWizardsAreLeftAlone()
    {
        Assert.Equal(Reginald, SelectionFix.Character(Reginald, Reginald, true));
        Assert.Equal(Eugenie, SelectionFix.Character(Eugenie, Eugenie, true));
    }

    [Fact]
    public void BeforeHoratioExistsTheGameAnswerStands()
    {
        Assert.Equal(Reginald, SelectionFix.Character(Ids.CharacterId, Reginald, characterReady: false));
    }

    [Theory]
    [InlineData(1000)]
    [InlineData(1001)]
    [InlineData(1002)]
    [InlineData(1003)]
    public void HisStoredSkinIsAnsweredNeverReginalds(int stored)
    {
        Assert.Equal(stored, SelectionFix.Skin(Ids.CharacterId, 0, stored, _ => true));
    }

    [Fact]
    public void ASwitchedOffOrForeignSkinFallsBackToTheSandglass()
    {
        Assert.Equal(Ids.SkinId, SelectionFix.Skin(Ids.CharacterId, 0, 1002, s => s != 1002));
        Assert.Equal(Ids.SkinId, SelectionFix.Skin(Ids.CharacterId, 0, 1, _ => true));   // Reginald_1 is not his
    }

    [Fact]
    public void OtherWizardsSkinAnswerStands()
    {
        Assert.Equal(2, SelectionFix.Skin(Reginald, 2, 1003, _ => true));
    }
}
