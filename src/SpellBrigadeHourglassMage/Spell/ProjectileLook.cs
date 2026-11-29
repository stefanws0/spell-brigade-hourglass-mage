namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UnityEngine.VFX;

/// <summary>
/// Borrowed Time's bolt is a spinning see-through yellow cogwheel. A postfix on
/// <c>ProjectileSpell.GetProjectileInstance(Vector3, ElementType)</c> (where the host spell takes a projectile from
/// its pool) marks every projectile a Horatio fires: all of the Orb's own visuals on it (mesh renderers, particle
/// renderers, VFX graphs) are hidden, and a procedural cogwheel (<see cref="Shapes.Gear"/>, drawn with the game's own
/// see-through yellow spell materials, no bundles) is shown in their place. The game's trail renderers stay. Because the projectile's
/// own setup can switch its visuals back on after we got it, <see cref="Tick"/> hides them again every frame while the
/// bolt is ours. A pooled projectile that later goes to another player's Orb gets its visuals back.
/// 0.7.0 drew the gear with the Orb's glow material at 1.2 m, which just looked like the Orb again.
/// </summary>
internal static class ProjectileLook
{
    private const string Label = "ProjectileSpell.GetProjectileInstance(Vector3, ElementType)";
    private const string GearName = "HourglassMage_Gear";

    private sealed class Look
    {
        public GameObject Projectile = null!;
        public Transform Gear = null!;
        public readonly List<Renderer> Renderers = new();
        public readonly List<Behaviour> Effects = new();
        public bool Ours;
        public float Spin;
    }

    private static readonly Dictionary<IntPtr, Look> Looks = new();
    private static Mesh? _gearMesh;
    private static Material? _body, _outline, _halo;
    private static int _logged;

    public static void Install(Harmony harmony)
    {
        try
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            var method = typeof(ProjectileSpell).GetMethod(nameof(ProjectileSpell.GetProjectileInstance), flags, null,
                new[] { typeof(Vector3), typeof(ElementType) }, null);
            if (method == null || !NativeCode.CanPatch(method, Label, out var why))
            {
                ModLog.Warn($"Borrowed Time: not patching {Label}; bolts keep the host spell's look.");
                return;
            }

            harmony.Patch(method, postfix: new HarmonyMethod(AccessTools.Method(typeof(ProjectileLook), nameof(Postfix))));
            ModLog.Step($"Borrowed Time: patched {Label} ({why})");
        }
        catch (Exception ex)
        {
            ModLog.Warn($"Borrowed Time: could not patch {Label}: {ex.Message}");
        }
    }

    private static void Postfix(ProjectileSpell __instance, ProjectileController __result)
    {
        if (__result == null || __instance == null) return;
        try
        {
            bool ours = __instance.SpellType == Horatios.Host && Horatios.IsHoratio(__instance.OwnerClientId);
            Looks.TryGetValue(__result.Pointer, out var look);
            if (look != null && (look.Gear == null || look.Gear.WasCollected)) look = null;
            if (!ours && look == null) return;
            look ??= Create(__result.gameObject, __result.Pointer);
            look.Ours = ours;
            if (ours) Hide(look);
            else Restore(look);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-look", ex, Time.unscaledTime, 30f);
        }
    }

    private static Look Create(GameObject projectile, IntPtr key)
    {
        var look = new Look { Projectile = projectile };
        foreach (var r in projectile.GetComponentsInChildren<Renderer>(true))
        {
            if (r == null || r.TryCast<TrailRenderer>() != null) continue; // trails stay: the game's own streak
            look.Renderers.Add(r);
        }

        try
        {
            foreach (var v in projectile.GetComponentsInChildren<VisualEffect>(true))
                if (v != null)
                    look.Effects.Add(v);
        }
        catch (Exception ex)
        {
            ModLog.WarnOnce("bt-vfx", $"Borrowed Time: couldn't look for VFX graphs on the bolt ({ex.Message}).");
        }

        // the gear: a holder we turn flat and spin: the Orb halo, a bright edge copy just under the body, the body
        var holder = new GameObject(GearName);
        holder.transform.SetParent(projectile.transform, false);
        float size = SpellConfig.BoltSize.Value;
        float lossy = Mathf.Max(0.0001f, projectile.transform.lossyScale.x);
        holder.transform.localScale = Vector3.one * (size / 2f / lossy);
        Halo(holder.transform);
        Part(holder.transform, "Edge", Edge(), 1.1f, 0.12f);
        Part(holder.transform, "Body", Body(), 1f, 0f);
        look.Gear = holder.transform;
        Looks[key] = look;
        if (_logged++ < 3)
        {
            var names = new List<string>();
            foreach (var r in look.Renderers) names.Add($"{r.gameObject.name}:{r.GetIl2CppType().Name}");
            ModLog.Info(FormattableString.Invariant(
                $"Borrowed Time: cogwheel bolt on '{projectile.name}' ({size:0.##} m); hiding {look.Renderers.Count} renderer(s) [{string.Join(", ", names)}] and {look.Effects.Count} VFX graph(s)."));
        }

        return look;
    }

    private static void Part(Transform holder, string name, Material? mat, float scale, float z)
    {
        var go = new GameObject(name);
        go.transform.SetParent(holder, false);
        go.transform.localScale = new Vector3(scale, scale, 1f);
        go.transform.localPosition = new Vector3(0f, 0f, z); // +Z of the flat holder points down: the outline sits under the body
        go.AddComponent<MeshFilter>().sharedMesh = GearMesh();
        var mr = go.AddComponent<MeshRenderer>();
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        if (mat != null) mr.sharedMaterial = mat;
    }

    private static void Hide(Look look)
    {
        foreach (var r in look.Renderers)
            if (r != null && r.enabled)
                r.enabled = false;
        foreach (var e in look.Effects)
            if (e != null && e.enabled)
                e.enabled = false;
        if (!look.Gear.gameObject.activeSelf) look.Gear.gameObject.SetActive(true);
    }

    private static void Restore(Look look)
    {
        foreach (var r in look.Renderers)
            if (r != null)
                r.enabled = true;
        foreach (var e in look.Effects)
            if (e != null)
                e.enabled = true;
        look.Gear.gameObject.SetActive(false);
    }

    /// <summary>
    /// Every frame: keeps the Orb's visuals off on our bolts and spins the gears (flat to the ground, turning about the
    /// vertical axis like a thrown sawblade, 2 turns a second).
    /// </summary>
    public static void Tick(float dt)
    {
        if (Looks.Count == 0) return;
        List<IntPtr>? dead = null;
        foreach (var kv in Looks)
        {
            var look = kv.Value;
            if (look.Projectile == null || look.Projectile.WasCollected || look.Gear == null || look.Gear.WasCollected)
            {
                (dead ??= new List<IntPtr>()).Add(kv.Key);
                continue;
            }

            if (!look.Ours || !look.Projectile.activeInHierarchy) continue;
            Hide(look);
            look.Spin = (look.Spin + 720f * dt) % 360f;
            look.Gear.rotation = Quaternion.Euler(0f, look.Spin, 0f) * Quaternion.Euler(90f, 0f, 0f);
        }

        if (dead != null)
            foreach (var k in dead)
                Looks.Remove(k);
    }

    // The game's own spell materials (SpellMaterials): a see-through yellow MagicGlow body (Bell armour), a brighter
    // glowing edge just outside it, and the Orb's own additive yellow halo under it all.
    private static Material? Body() => _body ??= SpellMaterials.Glow("BT_GearBody", new Color(1f, 0.88f, 0.25f, 0.55f), new Color(1.6f, 1.2f, 0.15f), 3002);

    private static Material? Edge() => _outline ??= SpellMaterials.Glow("BT_GearEdge", new Color(1f, 0.96f, 0.7f, 0.9f), new Color(2.4f, 2.1f, 0.9f), 3001);

    private static Material? HaloMat() => _halo ??= SpellMaterials.Halo("BT_GearHalo", new Color(1f, 0.91f, 0.17f, 0.4f), 3000);

    /// <summary>The Orb's soft additive glow as a flat disc under the gear, 1.9x its size.</summary>
    private static void Halo(Transform holder)
    {
        var go = Fx.Primitive(PrimitiveType.Quad, "Halo", holder, HaloMat());
        go.transform.localScale = new Vector3(3.8f, 3.8f, 1f); // the holder's unit is the gear radius
        go.transform.localPosition = new Vector3(0f, 0f, 0.2f);
    }

    private static Mesh GearMesh()
    {
        if (_gearMesh != null) return _gearMesh;
        var (pos, nor, tris) = Shapes.Gear(8, 0.72f, 1f, 0.3f, 0.3f);
        int n = pos.Length / 3;
        var v = new Il2CppStructArray<Vector3>(n);
        var nn = new Il2CppStructArray<Vector3>(n);
        var uv = new Il2CppStructArray<Vector2>(n);
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector3(pos[i * 3], pos[i * 3 + 1], pos[i * 3 + 2]);
            nn[i] = new Vector3(nor[i * 3], nor[i * 3 + 1], nor[i * 3 + 2]);
            uv[i] = new Vector2(0.5f + pos[i * 3] * 0.5f, 0.5f + pos[i * 3 + 1] * 0.5f);
        }

        var m = new Mesh { name = "HourglassMage_Gear" };
        m.hideFlags = HideFlags.HideAndDontSave;
        m.vertices = v;
        m.normals = nn;
        m.uv = uv;
        m.triangles = (Il2CppStructArray<int>)tris;
        m.RecalculateBounds();
        return _gearMesh = m;
    }
}
