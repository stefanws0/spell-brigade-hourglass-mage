namespace SpellBrigadeHourglassMage.Spell;

using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

/// <summary>Unity meshes from the pure-C# shapes in <see cref="Solids"/> and <see cref="Shapes"/>.</summary>
internal static class MeshBuild
{
    public static Mesh New(string name)
    {
        var m = new Mesh { name = name };
        m.hideFlags = HideFlags.HideAndDontSave;
        return m;
    }

    /// <summary>
    /// A painted solid: UVs onto the Sawblade texture's gold bar (<see cref="Shapes.GearUv"/>), with the bar's bevel
    /// across <paramref name="inner"/>..<paramref name="outer"/> (radius) on the faces.
    /// </summary>
    public static Mesh Painted(string name, Solids.Mesh s, float inner, float outer, float halfThickness)
    {
        var pos = s.Pos.ToArray();
        var uvs = Shapes.GearUv(pos, inner, outer, halfThickness);
        int n = s.VertexCount;
        var v = new Il2CppStructArray<Vector3>(n);
        var nn = new Il2CppStructArray<Vector3>(n);
        var uv = new Il2CppStructArray<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
            nn[i] = new Vector3(s.Nor[i * 3], s.Nor[i * 3 + 1], s.Nor[i * 3 + 2]);
            uv[i] = new Vector2(uvs[i * 2], uvs[i * 2 + 1]);
        }

        var m = New(name);
        m.vertices = v;
        m.normals = nn;
        m.uv = uv;
        m.triangles = (Il2CppStructArray<int>)s.Tris.ToArray();
        m.RecalculateBounds();
        return m;
    }

    /// <summary>Sets a flat swirl field (<see cref="Solids.Swirl"/>) into <paramref name="m"/>.</summary>
    public static void Swirl(Mesh m, (float[] Xy, float[] Uv, int[] Tris) s)
    {
        m.Clear();
        int n = s.Xy.Length / 2;
        if (n == 0) return;
        var v = new Il2CppStructArray<Vector3>(n);
        var uv = new Il2CppStructArray<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector3(s.Xy[i * 2], s.Xy[i * 2 + 1], 0f);
            uv[i] = new Vector2(s.Uv[i * 2], s.Uv[i * 2 + 1]);
        }

        m.vertices = v;
        m.uv = uv;
        m.triangles = (Il2CppStructArray<int>)s.Tris;
        m.RecalculateBounds();
    }

    public static Transform Part(Transform parent, string name, Mesh mesh, Material? mat, Vector3 localPos)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        var mr = go.AddComponent<MeshRenderer>();
        if (mat != null) mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return go.transform;
    }

    /// <summary>Sets a flat XY mesh from <see cref="Shapes"/> output; UV = 0.5 + position x <paramref name="uvScale"/>.</summary>
    public static void Fill(Mesh mesh, (float[] Xy, int[] Tris) shape, float uvScale = 1f)
    {
        mesh.Clear();
        int n = shape.Xy.Length / 2;
        if (n == 0) return;
        var v = new Il2CppStructArray<Vector3>(n);
        var uv = new Il2CppStructArray<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            float x = shape.Xy[i * 2], y = shape.Xy[i * 2 + 1];
            v[i] = new Vector3(x, y, 0f);
            uv[i] = new Vector2(0.5f + x * uvScale, 0.5f + y * uvScale);
        }

        mesh.vertices = v;
        mesh.uv = uv;
        mesh.triangles = (Il2CppStructArray<int>)shape.Tris;
    }
}
