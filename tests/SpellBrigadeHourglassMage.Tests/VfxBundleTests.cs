namespace SpellBrigadeHourglassMage.Tests;

using System.IO;
using System.Text;
using Xunit;

public class VfxBundleTests
{
    /// <summary>The shipped VFX bundle is a Unity bundle built by the same editor version the game runs (6000.0.74f1).</summary>
    [Fact]
    public void ShippedBundleIsAUnity6000_0_74Bundle()
    {
        var path = Path.Combine(HgmMeshTests.RepoRoot(), "assets", "HourglassVfx.bundle");
        Assert.True(File.Exists(path), "assets/HourglassVfx.bundle missing: run HourglassVfxBuilder.All in unity/HourglassVfx");
        var head = new byte[64];
        using (var f = File.OpenRead(path)) f.ReadExactly(head);
        var text = Encoding.ASCII.GetString(head);
        Assert.StartsWith("UnityFS", text);
        Assert.Contains("6000.0.74f1", text);
    }
}
