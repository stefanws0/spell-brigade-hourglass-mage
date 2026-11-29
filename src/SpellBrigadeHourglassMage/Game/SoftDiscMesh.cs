namespace SpellBrigadeHourglassMage.Game;

using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

/// <summary>
/// A flat disc mesh (radius 0.5, in local XY, front facing -Z like Unity's Quad, UVs 0-1 across it) whose soft edge is
/// in the VERTEX colours: an inner ring at 1 - <c>feather</c> of the radius and the rim at the radius. Used for Last
/// Grain's ground layers instead of a textured quad: a quad's corners were drawn too (0.7.16: the multiply sepia tinted
/// a square, because the game build strips the URP particle shader's alpha-modulate variant, so the texture's round
/// alpha never reached a Multiply blend). A disc has no corners, and the rim colour (white for multiply, alpha 0 for
/// alpha or additive blends) leaves the ground outside R exactly as it was. Colours are only re-sent when they change;
/// nothing is allocated per frame.
/// </summary>
internal sealed class SoftDiscMesh
{
    private const int Segments = 96;
    public readonly Mesh Mesh;
    private readonly Il2CppStructArray<Color32> _colors;
    private Color32 _inner, _rim;
    private bool _set;

    public SoftDiscMesh(string name, float feather = 0.03f)
    {
        int n = Segments;
        int count = 1 + 2 * n;
        var pos = new Il2CppStructArray<Vector3>(count);
        var uv = new Il2CppStructArray<Vector2>(count);
        var tris = new Il2CppStructArray<int>(n * 3 + n * 6);
        pos[0] = Vector3.zero;
        uv[0] = new Vector2(0.5f, 0.5f);
        float ri = 0.5f * (1f - feather), ro = 0.5f;
        for (int k = 0; k < n; k++)
        {
            float a = 2f * Mathf.PI * k / n, c = Mathf.Cos(a), s = Mathf.Sin(a);
            pos[1 + k] = new Vector3(c * ri, s * ri, 0f);
            pos[1 + n + k] = new Vector3(c * ro, s * ro, 0f);
            uv[1 + k] = new Vector2(0.5f + c * ri, 0.5f + s * ri);
            uv[1 + n + k] = new Vector2(0.5f + c * ro, 0.5f + s * ro);
        }

        int t = 0;
        for (int k = 0; k < n; k++)
        {
            int k1 = (k + 1) % n;
            // counter-clockwise seen from +Z = clockwise seen from -Z: front faces -Z, as Unity's Quad
            tris[t++] = 0; tris[t++] = 1 + k; tris[t++] = 1 + k1;
            int i0 = 1 + k, i1 = 1 + k1, o0 = 1 + n + k, o1 = 1 + n + k1;
            tris[t++] = i0; tris[t++] = o0; tris[t++] = o1;
            tris[t++] = i0; tris[t++] = o1; tris[t++] = i1;
        }

        Mesh = new Mesh { name = name };
        Mesh.hideFlags = HideFlags.HideAndDontSave;
        Mesh.vertices = pos;
        Mesh.uv = uv;
        Mesh.triangles = tris;
        Mesh.RecalculateNormals();
        Mesh.RecalculateBounds();
        _colors = new Il2CppStructArray<Color32>(count);
        SetColors(Color.white, Color.white);
    }

    /// <summary>The colour inside (centre to the inner ring) and at the rim; the edge between blends linearly.</summary>
    public void SetColors(Color inner, Color rim)
    {
        Color32 i = inner, r = rim;
        if (_set && Same(i, _inner) && Same(r, _rim)) return;
        _set = true;
        _inner = i;
        _rim = r;
        int n = Segments;
        _colors[0] = i;
        for (int k = 0; k < n; k++)
        {
            _colors[1 + k] = i;
            _colors[1 + n + k] = r;
        }

        Mesh.colors32 = _colors;
    }

    private static bool Same(Color32 a, Color32 b) => a.r == b.r && a.g == b.g && a.b == b.b && a.a == b.a;
}
