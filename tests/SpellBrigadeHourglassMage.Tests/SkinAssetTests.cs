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
                                      s.FlameLayout, s.FlameTexture, s.BirdMesh, s.BirdTexture, s.BirdLayout })
            {
                if (string.IsNullOrEmpty(f)) continue;
                Assert.True(File.Exists(Path.Combine(HgmMeshTests.RepoRoot(), "assets", f)), $"{s.Key}: {f} missing in assets");
                Assert.Contains(f, packaged);
            }
    }
}
