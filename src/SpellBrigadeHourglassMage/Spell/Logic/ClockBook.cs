namespace SpellBrigadeHourglassMage.Spell;

using System;
using System.Collections.Generic;

/// <summary>One clock pinned on one enemy by one Horatio.</summary>
public sealed class Clock<T>
{
    public long Enemy;
    public ulong Owner;
    public float Start;
    public float Duration;
    public float Bank;
    public float Cap;
    public T Payload = default!;

    /// <summary>Scales the bank share (Chain Reaction's planted clocks bank at 50 %).</summary>
    public float ShareScale = 1f;

    /// <summary>The original cast this clock comes from (a chained clock keeps its parent's), for "chained once per cast".</summary>
    public long CastId;

    /// <summary>Paused inside a Last Grain dial: its hand doesn't move (Start slides along), it still banks.</summary>
    public bool Frozen;

    public float DueAt => Start + Duration;
}

/// <summary>
/// Every live clock, host side. Rules (spec, step 1): one clock per enemy per Horatio, so a re-hit doesn't re-pin;
/// a clock banks <see cref="BorrowedTimeSettings.BankShare"/> of all damage its enemy takes up to its cap; it is due
/// when its hand reaches 12; an enemy that dies first simply loses its clocks.
/// </summary>
public sealed class ClockBook<T>
{
    private readonly Dictionary<(long, ulong), Clock<T>> _clocks = new();
    private readonly Dictionary<long, List<Clock<T>>> _byEnemy = new();

    public int Count => _clocks.Count;

    public IEnumerable<Clock<T>> All => _clocks.Values;

    public bool Has(long enemy, ulong owner) => _clocks.ContainsKey((enemy, owner));

    public bool HasEnemy(long enemy) => _byEnemy.ContainsKey(enemy);

    /// <summary>Pins a new clock; null if this owner already has one on this enemy.</summary>
    public Clock<T>? TryPin(long enemy, ulong owner, float now, float duration, float maxHealth, float capMultiplier, T payload)
    {
        if (_clocks.ContainsKey((enemy, owner))) return null;
        var c = new Clock<T>
        {
            Enemy = enemy, Owner = owner, Start = now, Duration = Math.Max(0.05f, duration),
            Cap = BorrowedTimeMath.Cap(maxHealth, capMultiplier), Payload = payload,
        };
        _clocks[(enemy, owner)] = c;
        if (!_byEnemy.TryGetValue(enemy, out var list)) _byEnemy[enemy] = list = new List<Clock<T>>(1);
        list.Add(c);
        return c;
    }

    /// <summary>Banks <paramref name="share"/> of <paramref name="damage"/> into every clock on the enemy. Returns how many clocks banked.</summary>
    public int Bank(long enemy, float damage, float share)
    {
        if (!_byEnemy.TryGetValue(enemy, out var list)) return 0;
        foreach (var c in list) c.Bank = BorrowedTimeMath.AddToBank(c.Bank, damage, share * c.ShareScale, c.Cap);
        return list.Count;
    }

    /// <summary>Removes and returns the clocks whose hand reached 12, earliest first.</summary>
    public List<Clock<T>> TakeDue(float now)
    {
        var due = new List<Clock<T>>();
        foreach (var c in _clocks.Values)
            if (!c.Frozen && now >= c.DueAt)
                due.Add(c);
        due.Sort((a, b) => a.DueAt.CompareTo(b.DueAt));
        foreach (var c in due) Remove(c);
        return due;
    }

    /// <summary>The enemy died or vanished: its clocks go without a burst. Returns them (for their visuals).</summary>
    public List<Clock<T>> RemoveEnemy(long enemy)
    {
        if (!_byEnemy.TryGetValue(enemy, out var list)) return new List<Clock<T>>();
        _byEnemy.Remove(enemy);
        foreach (var c in list) _clocks.Remove((c.Enemy, c.Owner));
        return list;
    }

    /// <summary>
    /// Inheritance: moves a clock (its time left and bank) to <paramref name="enemy"/>; false if this owner already has
    /// a clock there.
    /// </summary>
    public bool Move(Clock<T> c, long enemy, float newCap)
    {
        if (_clocks.ContainsKey((enemy, c.Owner))) return false;
        Remove(c);
        c.Enemy = enemy;
        c.Cap = Math.Max(c.Cap, newCap);
        _clocks[(enemy, c.Owner)] = c;
        if (!_byEnemy.TryGetValue(enemy, out var list)) _byEnemy[enemy] = list = new List<Clock<T>>(1);
        list.Add(c);
        return true;
    }

    public void Remove(Clock<T> c)
    {
        _clocks.Remove((c.Enemy, c.Owner));
        if (_byEnemy.TryGetValue(c.Enemy, out var list))
        {
            list.Remove(c);
            if (list.Count == 0) _byEnemy.Remove(c.Enemy);
        }
    }

    public List<Clock<T>> Clear()
    {
        var all = new List<Clock<T>>(_clocks.Values);
        _clocks.Clear();
        _byEnemy.Clear();
        return all;
    }
}
