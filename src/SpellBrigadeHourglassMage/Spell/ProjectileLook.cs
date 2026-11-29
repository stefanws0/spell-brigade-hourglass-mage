namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Borrowed Time's bolt looks like a small spinning cogwheel. A postfix on
/// <c>ProjectileSpell.GetProjectileInstance(Vector3, ElementType)</c> (where the host spell takes a projectile from
/// its pool) swaps the look of every projectile a Horatio fires: the projectile's own mesh renderers are hidden and a
/// procedural gear (<see cref="Shapes.Gear"/>) is drawn with the projectile's own material, so the element's colour,
/// glow and the original trails and particles stay the game's. Projectiles of other players are restored if the pool
/// hands them a gear-ified one. The gears spin from <see cref="Tick"/>.
/// </summary>
internal static class ProjectileLook
{
    private const string Label = "ProjectileSpell.GetProjectileInstance(Vector3, ElementType)";
    private const string GearName = "HourglassMage_Gear";
    private static readonly Dictionary<IntPtr, Transform> Gears = new();
    private static Mesh? _gearMesh;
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
            var existing = Gears.TryGetValue(__result.Pointer, out var g) && g != null ? g : null;
            if (!ours && existing == null) return;
            Set(__result.gameObject, existing, ours);
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-look", ex, Time.unscaledTime, 30f);
        }
    }

    private static void Set(GameObject projectile, Transform? gear, bool ours)
    {
        var renderers = projectile.GetComponentsInChildren<MeshRenderer>(true);
        Material? mat = null;
        float diameter = 0f;
        foreach (var r in renderers)
        {
            if (r == null || r.gameObject.name == GearName) continue;
            if (ours)
            {
                if (mat == null && r.sharedMaterial != null)
                {
                    mat = r.sharedMaterial;
                    var b = r.bounds.size;
                    diameter = Mathf.Max(b.x, b.z);
                }

                r.enabled = false;
            }
            else r.enabled = true;
        }

        if (!ours)
        {
            if (gear != null) gear.gameObject.SetActive(false);
            return;
        }

        if (gear == null)
        {
            var go = new GameObject(GearName);
            go.transform.SetParent(projectile.transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = GearMesh();
            var mr = go.AddComponent<MeshRenderer>();
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.sharedMaterial = mat ?? Fx.TexturedMaterial("HourglassMage_BT_GearFallback", null, OverheadClock.Yellow, 3000);
            float size = diameter > 0.05f ? Mathf.Clamp(diameter * 1.1f, 0.25f, 1.2f) : 0.45f;
            go.transform.localScale = Vector3.one * size / 2f / projectile.transform.lossyScale.x;
            gear = go.transform;
            Gears[projectile.GetComponent<ProjectileController>().Pointer] = gear;
            if (_logged++ < 3)
                ModLog.Info(FormattableString.Invariant(
                    $"Borrowed Time: cogwheel bolt on '{projectile.name}' ({renderers.Length} mesh renderer(s), material '{(mat != null ? mat.name : "fallback")}', {size:0.##} m)."));
        }

        gear.gameObject.SetActive(true);
    }

    /// <summary>Spins every active gear: flat to the ground, turning about the vertical axis like a thrown sawblade.</summary>
    public static void Tick(float dt)
    {
        if (Gears.Count == 0) return;
        List<IntPtr>? dead = null;
        foreach (var kv in Gears)
        {
            var t = kv.Value;
            if (t == null || t.WasCollected)
            {
                (dead ??= new List<IntPtr>()).Add(kv.Key);
                continue;
            }

            if (!t.gameObject.activeInHierarchy) continue;
            // gear lies flat (XY plane turned onto the ground), spins about world up
            t.rotation = Quaternion.Euler(90f, (t.rotation.eulerAngles.y + 540f * dt) % 360f, 0f);
        }

        if (dead != null)
            foreach (var k in dead)
                Gears.Remove(k);
    }

    private static Mesh GearMesh()
    {
        if (_gearMesh != null) return _gearMesh;
        var (pos, nor, tris) = Shapes.Gear(8, 0.74f, 1f, 0.32f, 0.35f);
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
