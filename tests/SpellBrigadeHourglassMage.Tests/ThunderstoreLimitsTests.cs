using System;
using System.IO;
using System.Text.Json;
using Xunit;

/// <summary>
/// 0.9.33: Thunderstore refused the 0.9.32 zip (CHANGELOG.md over 100,000 characters). The packaged texts must stay
/// within its limits; tools/trim_changelog.py moves old versions to docs/CHANGELOG-archive.md.
/// </summary>
public class ThunderstoreLimitsTests
{
    private static string Repo()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "thunderstore", "manifest.json"))) d = d.Parent;
        return d?.FullName ?? throw new InvalidOperationException("repo root not found");
    }

    [Fact]
    public void TheChangelogFitsWithRoomToSpare()
    {
        int n = File.ReadAllText(Path.Combine(Repo(), "CHANGELOG.md")).Length;
        Assert.True(n < 100_000, $"CHANGELOG.md is {n} characters (Thunderstore's limit is 100,000): run tools/trim_changelog.py.");
        Assert.True(n < 40_000, $"CHANGELOG.md is {n} characters (aim: under 40,000): run tools/trim_changelog.py.");
    }

    [Fact]
    public void TheReadmeFits()
    {
        int n = File.ReadAllText(Path.Combine(Repo(), "thunderstore", "README.md")).Length;
        Assert.True(n < 100_000, $"thunderstore/README.md is {n} characters (limit 100,000).");
    }

    /// <summary>Change notes say what changed and why; they name no requester.</summary>
    [Theory]
    [InlineData("CHANGELOG.md")]
    [InlineData("docs/CHANGELOG-archive.md")]
    [InlineData("README.md")]
    [InlineData("thunderstore/README.md")]
    [InlineData("tools/blender/skin_pocket_watch/README.md")]
    public void NotesNameNoRequester(string rel)
    {
        var path = Path.Combine(Repo(), rel);
        if (!File.Exists(path)) return;
        var text = File.ReadAllText(path).Replace("stefanws0", "");
        Assert.DoesNotContain("Stefan", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void TheManifestFits()
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(Repo(), "thunderstore", "manifest.json")));
        var m = doc.RootElement;
        Assert.True(m.GetProperty("description").GetString()!.Length <= 250, "manifest description over 250 characters");
        Assert.Matches("^[A-Za-z0-9_]+$", m.GetProperty("name").GetString()!);
        Assert.Matches(@"^\d+\.\d+\.\d+$", m.GetProperty("version_number").GetString()!);
    }
}
