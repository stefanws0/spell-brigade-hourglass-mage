namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;
using SpellBrigadeHourglassMage.Game;
using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// Short host-side effects on enemies: the bolt-hit flash and the cog shrinking into the enemy (0.12 s / 0.25 s), the
/// burst's white-gold flash on the enemy, and the 50 ms hit-stop (the enemy's animators frozen) at the burst.
/// </summary>
internal static class ImpactFx
{
    private sealed class Shot
    {
        public Transform Flash = null!;
        public Transform? Cog;
        public Vector3 Pos;
        public float Start, FlashLife, FlashSize;
        public bool Busy;
    }

    private static readonly List<Shot> Pool = new();
    private static readonly List<(Animator A, float Speed, float Until)> Frozen = new();
    private static Material? _flashMat;
    private static GameObject? _holder;

    /// <summary>A bolt hit: a white-gold flash for 0.12 s and the cog shrinking into the enemy over 0.25 s, plus the click.</summary>
    public static void BoltHit(Vector3 at)
    {
        var s = Take();
        if (s == null) return;
        s.FlashLife = 0.12f;
        s.FlashSize = 0.7f;
        Start(s, at, withCog: true);
        SpellSound.Hit(at);
    }

    /// <summary>The burst's flash on the enemy (0.15 s).</summary>
    public static void BurstFlash(Vector3 at)
    {
        var s = Take();
        if (s == null) return;
        s.FlashLife = 0.15f;
        s.FlashSize = 1.4f;
        Start(s, at, withCog: false);
    }

    /// <summary>Freezes the enemy's animators for <see cref="WatchMath.HitStop"/> (that enemy only).</summary>
    public static void HitStop(Enemy? e)
    {
        if (e == null) return;
        try
        {
            foreach (var a in e.GetComponentsInChildren<Animator>(false))
            {
                if (a == null || a.speed == 0f) continue;
                Frozen.Add((a, a.speed, Time.time + WatchMath.HitStop));
                a.speed = 0f;
            }
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-hitstop", ex, Time.unscaledTime, 30f);
        }
    }

    public static void Tick(float now)
    {
        for (int i = Frozen.Count - 1; i >= 0; i--)
        {
            var (a, speed, until) = Frozen[i];
            if (now < until && a != null) continue;
            if (a != null) a.speed = speed;
            Frozen.RemoveAt(i);
        }

        var cam = Camera.main;
        foreach (var s in Pool)
        {
            if (!s.Busy) continue;
            float age = now - s.Start;
            float uf = age / s.FlashLife;
            bool flashOn = uf < 1f;
            s.Flash.gameObject.SetActive(flashOn);
            if (flashOn)
            {
                s.Flash.position = s.Pos;
                if (cam != null) s.Flash.rotation = cam.transform.rotation;
                float sz = s.FlashSize * (0.7f + 0.6f * uf);
                s.Flash.localScale = new Vector3(sz, sz, 1f);
                SetCol(_flashMat, new Color(1f, 0.95f, 0.75f, 1f - uf));
            }

            float uc = age / 0.25f;
            if (s.Cog != null)
            {
                bool cogOn = uc < 1f;
                s.Cog.gameObject.SetActive(cogOn);
                if (cogOn)
                {
                    s.Cog.position = s.Pos;
                    s.Cog.rotation = Quaternion.Euler(0f, now * SpellConfig.BoltSpin.Value, 0f) * Quaternion.Euler(90f, 0f, 0f);
                    s.Cog.localScale = Vector3.one * (SpellConfig.BoltSize.Value / 2f * (1f - uc * uc));
                }
            }

            if (!flashOn && (s.Cog == null || uc >= 1f)) s.Busy = false;
        }
    }

    private static void Start(Shot s, Vector3 at, bool withCog)
    {
        s.Busy = true;
        s.Pos = at;
        s.Start = Time.time;
        if (s.Cog != null) s.Cog.gameObject.SetActive(withCog);
        if (!withCog && s.Cog != null) s.Cog.gameObject.SetActive(false);
        Tick(Time.time);
        if (!withCog && s.Cog != null) s.Cog.gameObject.SetActive(false);
    }

    private static Shot? Take()
    {
        foreach (var s in Pool)
            if (!s.Busy && s.Flash != null)
                return s;
        if (Pool.Count >= 24) return null;
        try
        {
            if (_holder == null)
            {
                _holder = new GameObject("HourglassMage_ImpactFx");
                UObject.DontDestroyOnLoad(_holder);
            }

            _flashMat ??= Fx.TexturedMaterial("HourglassMage_ImpactFlash", GameVfx.Texture("ps_circle_soft") ?? TextureFiles.Texture("Grain.png"), Color.white, 3010);
            var shot = new Shot { Flash = Fx.Primitive(PrimitiveType.Quad, "Flash", _holder.transform, _flashMat).transform };
            var cog = FrameMeshes.Get(FrameMeshes.CogName);
            if (cog != null) shot.Cog = MeshBuild.Part(_holder.transform, "Cog", cog, FrameMeshes.Material(FrameMeshes.CogName), Vector3.zero);
            Pool.Add(shot);
            return shot;
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("bt-impact", ex, Time.unscaledTime, 30f);
            return null;
        }
    }

    private static void SetCol(Material? m, Color c)
    {
        if (m == null) return;
        if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
    }
}
