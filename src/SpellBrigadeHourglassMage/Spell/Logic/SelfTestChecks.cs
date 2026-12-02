namespace SpellBrigadeHourglassMage.Spell;

/// <summary>
/// 0.9.33 (self-test): the speed factors real enemy projectiles got while a Last Grain dial was open, inside it and
/// outside it. Pure, tested. A normal projectile's factor is its slowed step over its own unslowed step; a homing
/// projectile's is the game's GetSpeedFactor after our patch.
/// </summary>
public sealed class SpeedSamples
{
    public int Inside { get; private set; }
    public int Outside { get; private set; }
    private double _in, _out, _inRef;

    /// <summary>A sample. <paramref name="reference"/> = the same projectile's factor without the dial.</summary>
    public void Add(bool inside, float factor, float reference)
    {
        if (float.IsNaN(factor) || float.IsInfinity(factor) || float.IsNaN(reference) || float.IsInfinity(reference)) return;
        if (inside)
        {
            Inside++;
            _in += factor;
            _inRef += reference;
        }
        else
        {
            Outside++;
            _out += factor;
        }
    }

    public float InsideAverage => Inside > 0 ? (float)(_in / Inside) : float.NaN;

    /// <summary>The projectiles outside the dial; with none, the inside ones' own unslowed factor.</summary>
    public float OutsideAverage => Outside > 0 ? (float)(_out / Outside) : Inside > 0 ? (float)(_inRef / Inside) : float.NaN;

    public bool OutsideIsReference => Outside == 0 && Inside > 0;

    /// <summary>PASS: slower inside than outside; SKIP: no projectile inside the dial; FAIL otherwise.</summary>
    public string Verdict => Inside == 0 ? "SKIP" : InsideAverage < OutsideAverage ? "PASS" : "FAIL";

    public void Clear()
    {
        Inside = Outside = 0;
        _in = _out = _inRef = 0;
    }
}

/// <summary>
/// 0.9.33 (self-test): the test hotkeys' banner after a Ctrl+1 grant: on soon after, then off about 3 s after the last
/// message. Pure, tested (times in real seconds).
/// </summary>
public sealed class BannerCheck
{
    public const float Hold = 3f, Slack = 0.6f, GiveUp = 20f;

    private float _start = -1f, _onAt = -1f, _offAt = -1f, _lastSay;

    public bool Running => _start >= 0f && !Done;
    public bool Done { get; private set; }
    public bool SawOn => _onAt >= 0f;
    public bool SawOff => _offAt >= 0f;

    /// <summary>The time from the last message to the banner going off.</summary>
    public float OffAfter => SawOff ? _offAt - _lastSay : float.NaN;

    public void Start(float now)
    {
        _start = now;
        _onAt = _offAt = -1f;
        Done = false;
    }

    /// <summary>Once a frame: whether the banner component is on, and when the last message was set.</summary>
    public void Observe(float now, bool on, float lastSay)
    {
        if (!Running) return;
        _lastSay = lastSay;
        if (on && _onAt < 0f) _onAt = now;
        if (!on && _onAt >= 0f && _offAt < 0f)
        {
            _offAt = now;
            Done = true;
        }

        if (now - _start > GiveUp) Done = true;
    }

    public string Verdict => !Done ? "RUNNING"
        : SawOn && SawOff && System.Math.Abs(OffAfter - Hold) <= Slack ? "PASS" : "FAIL";
}
