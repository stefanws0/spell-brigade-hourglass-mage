namespace SpellBrigadeHourglassMage.Game;

using UnityEngine;
using UObject = UnityEngine.Object;

/// <summary>
/// The Last Grain bubble: a glowing clock ring on the ground turning slowly, an hourglass sigil turning the other way,
/// a soft dome brightest at the ground line (a fake fresnel rim for the top-down camera), golden sand falling inside
/// and violet motes rising. Pops in with a small overshoot and fades out over the last half second.
/// </summary>
internal sealed class BubbleVisual
{
    private const float ExpandTime = 0.3f;
    private const float FadeTime = 0.5f;

    private readonly GameObject _root;
    private readonly Transform _ring, _rune, _dome;
    private readonly Material? _ringMat, _runeMat, _domeMat;
    private readonly ParticleSystem _sand, _motes;
    private bool _playing;

    public BubbleVisual()
    {
        _root = new GameObject("HourglassMage_LastGrainBubble");
        _ringMat = Fx.TexturedMaterial("HourglassMage_BubbleRing", TextureFiles.Texture("BubbleRing.png"), Color.white, 3001);
        _runeMat = Fx.TexturedMaterial("HourglassMage_BubbleRune", TextureFiles.Texture("BubbleRune.png"), Color.white, 3002);
        _domeMat = Fx.TexturedMaterial("HourglassMage_BubbleDome", TextureFiles.Texture("BubbleDome.png", false), Color.white, 3003);

        _ring = Fx.Primitive(PrimitiveType.Quad, "Ring", _root.transform, _ringMat).transform;
        _rune = Fx.Primitive(PrimitiveType.Quad, "Rune", _root.transform, _runeMat).transform;
        _dome = Fx.Primitive(PrimitiveType.Sphere, "Dome", _root.transform, _domeMat).transform;
        _sand = Fx.Sand(_root.transform, "Sand", 1f, 70f, 0.35f, 0.09f, Fx.Gold, ParticleSystemShapeType.Circle, 1.4f);
        _motes = Fx.Sand(_root.transform, "Motes", 1f, 25f, -0.08f, 0.14f, Fx.Violet, ParticleSystemShapeType.Circle, 2f);
        _root.SetActive(false);
    }

    public bool Alive => _root != null;

    /// <param name="elapsed">seconds since the bubble opened</param>
    /// <param name="remaining">seconds until it closes</param>
    public void Show(Vector3 pos, float radius, float elapsed, float remaining, float now)
    {
        if (!_root.activeSelf) _root.SetActive(true);
        if (!_playing)
        {
            _sand.Play();
            _motes.Play();
            _playing = true;
        }

        float grow = Fx.EaseOutBack(elapsed / ExpandTime);
        float fade = Mathf.Clamp01(remaining / FadeTime) * Mathf.Clamp01(elapsed / 0.1f);
        float intensity = ModConfig.BubbleIntensity.Value;
        float r = radius * Mathf.Max(0.01f, grow) * (1f + 0.06f * (1f - Mathf.Clamp01(remaining / FadeTime)));

        _root.transform.position = pos;
        _ring.localPosition = new Vector3(0, 0.06f, 0);
        _ring.localRotation = Quaternion.Euler(90f, now * 12f, 0f);
        _ring.localScale = new Vector3(r * 2f, r * 2f, 1f);
        _rune.localPosition = new Vector3(0, 0.07f, 0);
        _rune.localRotation = Quaternion.Euler(90f, -now * 30f, 0f);
        float pulse = 0.85f + 0.15f * Mathf.Sin(now * 5f);
        _rune.localScale = new Vector3(r * 0.9f * pulse, r * 0.9f * pulse, 1f);
        _dome.localPosition = Vector3.zero;
        _dome.localScale = new Vector3(r * 2f, r * 1.3f, r * 2f);

        Fx.SetColor(_ringMat, new Color(1, 1, 1, fade * intensity));
        Fx.SetColor(_runeMat, new Color(1, 1, 1, 0.9f * fade * intensity));
        Fx.SetColor(_domeMat, new Color(1, 1, 1, Mathf.Min(1f, fade * intensity * (0.9f + 0.1f * Mathf.Sin(now * 3f)))));

        var sh = _sand.shape;
        sh.radius = r * 0.85f;
        _sand.transform.localPosition = new Vector3(0, r * 0.9f, 0);
        var em = _sand.emission;
        em.rateOverTime = 70f * radius / 6f * fade * intensity;
        var sh2 = _motes.shape;
        sh2.radius = r * 0.8f;
        _motes.transform.localPosition = new Vector3(0, 0.2f, 0);
        var em2 = _motes.emission;
        em2.rateOverTime = 25f * radius / 6f * fade * intensity;
    }

    public void Hide()
    {
        if (_root == null) return;
        if (_playing)
        {
            _sand.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _motes.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            _playing = false;
        }

        if (_root.activeSelf) _root.SetActive(false);
    }

    public void Destroy()
    {
        if (_root != null) UObject.Destroy(_root);
    }
}
