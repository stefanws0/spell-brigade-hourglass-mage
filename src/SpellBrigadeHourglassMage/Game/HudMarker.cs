namespace SpellBrigadeHourglassMage.Game;

using System;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;
using UnityEngine.UI;
using UObject = UnityEngine.Object;

/// <summary>
/// Copies of Spud's Frenzy marker on the health bar (HUD/HealthDisplay_Panel/Bar/Frenzy), driven by the local
/// player's perk state: the violet Last Grain marker at its threshold and (0.9.29) a gold cheat-death marker at the
/// bar's left end, its fill the save's cooldown.
/// </summary>
internal static class HudMarker
{
    private sealed class Marker
    {
        public GameObject? Go;
        public GameObject? Display;
        public Image? Fill;
        public Animator? Animator;
        public int Shown = -1;
        public readonly string Name;
        public readonly Color Tint;

        public Marker(string name, Color tint)
        {
            Name = name;
            Tint = tint;
        }
    }

    private static readonly Marker Grain = new("HourglassMage_LastGrain", new Color(0.75f, 0.55f, 1f, 1f));
    private static readonly Marker Save = new("HourglassMage_CheatDeath", new Color(1f, 0.82f, 0.35f, 1f));
    private static float _nextSearch;

    /// <summary>Where the cheat-death marker sits: this fraction along the bar (near its left end).</summary>
    private const float SaveAt = 0.04f;

    public static void Tick(float now)
    {
        var state = LastGrainSystem.LocalState;
        if (state == null || !ModConfig.ShowHudMarker.Value)
        {
            Hide(Grain);
            Hide(Save);
            return;
        }

        bool showSave = ModConfig.CheatDeath.Value && CheatDeathHook.Installed;
        if (Grain.Go == null || showSave && Save.Go == null)
        {
            if (now < _nextSearch) return;
            _nextSearch = now + 1f;
            if (Grain.Go == null) Create(Grain, ModConfig.HpThreshold.Value);
            if (showSave && Save.Go == null) Create(Save, SaveAt);
            if (Grain.Go == null) return;
        }

        Drive(Grain, state.CooldownFill(now), state.State == GrainState.Active, state.State == GrainState.Available);
        if (!showSave) Hide(Save);
        else if (Save.Go != null)
        {
            float fill = CheatDeathHook.Save.CooldownFill(now);
            Drive(Save, fill, CheatDeathHook.Save.Immune(now), fill >= 1f);
        }
    }

    private static void Hide(Marker m)
    {
        if (m.Go != null && m.Go.activeSelf) m.Go.SetActive(false);
        m.Shown = -1;
    }

    private static void Drive(Marker m, float fill, bool active, bool ready)
    {
        if (m.Go == null) return;
        if (!m.Go.activeSelf) m.Go.SetActive(true);
        if (m.Display != null && !m.Display.activeSelf) m.Display.SetActive(true);
        if (m.Fill != null) m.Fill.fillAmount = fill;
        int key = (active ? 1 : 0) | (ready ? 2 : 0);
        if (m.Animator != null && m.Shown != key)
        {
            m.Animator.SetBool(FrenzyMarker.FrenzyActiveHash, active);
            m.Animator.SetBool(FrenzyMarker.FrenzyReadyHash, ready);
            m.Shown = key;
        }
    }

    private static void Create(Marker m, float at)
    {
        try
        {
            var src = UObject.FindObjectOfType<FrenzyMarker>();
            if (src == null) return;
            ModLog.Step($"HudMarker: cloning the Frenzy marker for {m.Name}");
            var bar = src.transform.parent;
            // clone under an inactive holder so the copied FrenzyMarker never wakes up (it would miss its injected services)
            var holder = new GameObject("HourglassMage_HudHolder");
            holder.SetActive(false);
            var clone = UObject.Instantiate(src.gameObject, holder.transform);
            var copy = clone.GetComponent<FrenzyMarker>();
            GameObject? display = copy.frenzyUIDisplay;
            Image? fill = copy.frenzyCooldownIndicator;
            Animator? animator = copy.animator;
            UObject.DestroyImmediate(copy);
            clone.name = m.Name;
            clone.transform.SetParent(bar, false);
            UObject.Destroy(holder);

            var rt = clone.GetComponent<RectTransform>();
            var barRt = bar.GetComponent<RectTransform>();
            float width = barRt != null && barRt.rect.width > 1f ? barRt.rect.width : 1100f;
            var p = rt.anchoredPosition;
            rt.anchoredPosition = new Vector2(BubbleMath.MarkerX(at, width), p.y);
            foreach (var img in clone.GetComponentsInChildren<Image>(true)) img.color = img.color * m.Tint;

            m.Go = clone;
            m.Display = display;
            m.Fill = fill;
            m.Animator = animator;
            m.Shown = -1;
            ModLog.Info($"HUD: {m.Name} marker added at x = {rt.anchoredPosition.x:0} on a {width:0} px bar.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("hud", ex, Time.realtimeSinceStartup, 30f);
        }
    }
}
