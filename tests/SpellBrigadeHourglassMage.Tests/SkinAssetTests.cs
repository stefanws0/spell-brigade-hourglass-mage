using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SpellBrigadeHourglassMage.Core;
using Xunit;

namespace SpellBrigadeHourglassMage.Tests;

/// <summary>0.8.11: every file a skin names (mesh, clip, texture, hands, flame, bird and their layout json) exists and
/// is one of the csproj's ModAsset files, so it lands next to the DLL in the deploy and in the Thunderstore zip.</summary>
public class SkinAssetTests
{
    private static string[] Packaged()
    {
        string root = HgmMeshTests.RepoRoot();
        string csproj = File.ReadAllText(Path.Combine(root, "src", "SpellBrigadeHourglassMage", "SpellBrigadeHourglassMage.csproj"));
        var files = new System.Collections.Generic.List<string>();
        foreach (Match m in Regex.Matches(csproj, "<ModAsset Include=\"([^\"]+)\""))
            foreach (var part in m.Groups[1].Value.Split(';'))
            {
                string name = part.Replace(@"$(MSBuildThisFileDirectory)..\..\assets\", "");
                files.AddRange(Directory.GetFiles(Path.Combine(root, "assets"), name).Select(Path.GetFileName)!);
            }
        return files.ToArray();
    }

    [Fact]
    public void EverySkinFileIsPackaged()
    {
        var packaged = Packaged();
        foreach (var s in Skins.All)
            foreach (var f in new[] { s.MeshFile, s.AnimFile, s.TextureFile, s.HandsMesh, s.HandsTexture, s.HandsLayout,
                                      s.FlameLayout, s.FlameTexture, s.FlameGlowTexture, s.BirdMesh, s.BirdTexture, s.BirdLayout,
                                      s.PortraitFile, s.PortraitLockedFile, s.PortraitGameplayFile })
            {
                if (string.IsNullOrEmpty(f)) continue;
                Assert.True(File.Exists(Path.Combine(HgmMeshTests.RepoRoot(), "assets", f)), $"{s.Key}: {f} missing in assets");
                Assert.Contains(f, packaged);
            }
    }

    /// <summary>0.8.15: the outfit buttons showed the Sandglass four times; every skin now has portraits of its own.</summary>
    [Fact]
    public void EverySkinHasItsOwnPortraits()
    {
        var files = Skins.All.Select(s => s.PortraitFile).ToArray();
        Assert.Equal(files.Length, files.Distinct().Count());
        foreach (var s in Skins.All)
        {
            var im = System.IO.File.ReadAllBytes(Path.Combine(HgmMeshTests.RepoRoot(), "assets", s.PortraitFile));
            // PNG header: width and height at bytes 16..23, the game's portrait size 416x386
            Assert.Equal(416, (im[16] << 24) | (im[17] << 16) | (im[18] << 8) | im[19]);
            Assert.Equal(386, (im[20] << 24) | (im[21] << 16) | (im[22] << 8) | im[23]);
        }
    }

    /// <summary>0.8.17: the repainted thumbnails keep the game's sprite sizes: locked 416x386, in-run 256x256.</summary>
    [Fact]
    public void LockedAndInRunPortraitsHaveTheGamesSizes()
    {
        foreach (var s in Skins.All)
        {
            foreach (var (file, w, h) in new[] { (s.PortraitLockedFile, 416, 386), (s.PortraitGameplayFile, 256, 256) })
            {
                var im = File.ReadAllBytes(Path.Combine(HgmMeshTests.RepoRoot(), "assets", file));
                Assert.Equal(w, (im[16] << 24) | (im[17] << 16) | (im[18] << 8) | im[19]);
                Assert.Equal(h, (im[20] << 24) | (im[21] << 16) | (im[22] << 8) | im[23]);
            }
        }
    }
}
