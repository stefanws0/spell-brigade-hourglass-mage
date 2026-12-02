namespace SpellBrigadeHourglassMage.Spell;

/// <summary>
/// 0.9.32 (Stefan: the cogs' small hits are soft and rate-limited): many cogs tick at once, so their hit sounds are
/// thinned to at most <c>maxPerSecond</c> over all cogs. Between two allowed sounds the hits on offer compete: the one
/// closest to the listener wins, the most recent on a tie; an offer older than <see cref="MaxAge"/> is dropped (a late
/// sound for an old hit reads wrong). Pure, tested.
/// </summary>
public sealed class HitSoundLimiter
{
    /// <summary>How long an offered hit may wait for its turn, in seconds.</summary>
    public const float MaxAge = 0.2f;

    private float _last = -10f;
    private bool _has;
    private float _x, _y, _z, _dist, _at;

    public bool HasPending => _has;

    /// <summary>A hit at (x, y, z), <paramref name="distSq"/> from the listener, at <paramref name="now"/>.</summary>
    public void Offer(float x, float y, float z, float distSq, float now)
    {
        if (_has && now - _at > MaxAge) _has = false;
        if (_has && distSq > _dist) return;
        _has = true;
        _x = x;
        _y = y;
        _z = z;
        _dist = distSq;
        _at = now;
    }

    /// <summary>True (with the winning hit's place) when a sound may play now; the offer is used up.</summary>
    public bool TryTake(float now, float maxPerSecond, out float x, out float y, out float z)
    {
        x = _x;
        y = _y;
        z = _z;
        if (!_has) return false;
        if (now - _at > MaxAge || maxPerSecond <= 0f)
        {
            _has = false;
            return false;
        }

        if (now >= _last && now - _last < 1f / maxPerSecond) return false;
        _last = now;
        _has = false;
        return true;
    }
}
