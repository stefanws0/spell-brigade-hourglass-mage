namespace SpellBrigadeHourglassMage.Game;

using System;
using SpellBrigadeHourglassMage.Core;
using UnityEngine;
using UnityEngine.UI;
using UObject = UnityEngine.Object;

/// <summary>
/// A copy of Spud's Frenzy marker on the health bar (HUD/HealthDisplay_Panel/Bar/Frenzy), moved to the Last Grain
/// threshold, tinted violet and driven by the local player's perk state.
/// </summary>
internal static class HudMarker
{
    private static GameObject? _marker;
    private static GameObject? _display;
    private static Image? _fill;
    private static Animator? _animator;
    private static float _nextSearch;
    private static GrainState? _shown;
    private static readonly Color Tint = new(0.75f, 0.55f, 1f, 1f);

    public static void Tick(float now)
    {
        var state = LastGrainSystem.LocalState;
        if (state == null || !ModConfig.ShowHudMarker.Value)
        {
            if (_marker != null && _marker.activeSelf) _marker.SetActive(false);
            _shown = null;
            return;
        }

        if (_marker == null)
        {
            if (now < _nextSearch) return;
            _nextSearch = now + 1f;
            Create();
            if (_marker == null) return;
        }

        if (!_marker.activeSelf) _marker.SetActive(true);
        if (_display != null && !_display.activeSelf) _display.SetActive(true);
        if (_fill != null) _fill.fillAmount = state.CooldownFill(now);
        if (_animator != null && _shown != state.State)
        {
            _animator.SetBool(FrenzyMarker.FrenzyActiveHash, state.State == GrainState.Active);
            _animator.SetBool(FrenzyMarker.FrenzyReadyHash, state.State == GrainState.Available);
            _shown = state.State;
        }
    }

    private static void Create()
    {
        try
        {
            var src = UObject.FindObjectOfType<FrenzyMarker>();
            if (src == null) return;
            ModLog.Step("HudMarker: cloning the Frenzy marker");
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
            clone.name = "HourglassMage_LastGrain";
            clone.transform.SetParent(bar, false);
            UObject.Destroy(holder);

            var rt = clone.GetComponent<RectTransform>();
            var barRt = bar.GetComponent<RectTransform>();
            float width = barRt != null && barRt.rect.width > 1f ? barRt.rect.width : 1100f;
            var p = rt.anchoredPosition;
            rt.anchoredPosition = new Vector2(BubbleMath.MarkerX(ModConfig.HpThreshold.Value, width), p.y);
            foreach (var img in clone.GetComponentsInChildren<Image>(true)) img.color = img.color * Tint;

            _marker = clone;
            _display = display;
            _fill = fill;
            _animator = animator;
            _shown = null;
            ModLog.Info($"HUD: Last Grain marker added at x = {rt.anchoredPosition.x:0} on a {width:0} px bar.");
        }
        catch (Exception ex)
        {
            ModLog.ErrorThrottled("hud", ex, Time.realtimeSinceStartup, 30f);
        }
    }
}
