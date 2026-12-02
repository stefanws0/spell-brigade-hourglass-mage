namespace SpellBrigadeHourglassMage.Core;

using System;
using System.Text.Json;

/// <summary>
/// The Candle Clock's flame: a restless flicker (height and width breathe on a few incommensurate sines, the tip sways)
/// and, when Last Grain fires (<see cref="Flare"/>), a bigger golden flame for as long as the slow lasts.
/// </summary>
public sealed class FlameMotion
{
    // 0.8.13: 1.4 read as a big pale cone over the head on the real select screen
    public const float FlareScale = 1.2f;
    public const float FlareIn = 0.2f, FlareOut = 0.5f;

    /// <summary>
    /// 0.8.18: the flame cards show one frame of FlameSheet.png (tools/make_flame_texture.py: Columns x Rows frames, one
    /// flicker loop) at a time, stepped at Fps; the smaller inner cards run InnerOffset frames ahead, so the two
    /// layers never show the same shape.
    /// </summary>
    public const int Columns = 4, Rows = 2, InnerOffset = 3;
    public const float Fps = 12f;

    private float _t, _flareLeft, _flareAge = -1f;

    /// <summary>0 = the normal flame, 1 = the full Last Grain flare (eased in and out).</summary>
    public float FlareAmount { get; private set; }
    public float ScaleX { get; private set; } = 1f;
    public float ScaleY { get; private set; } = 1f;

    /// <summary>Sideways lean of the tip in degrees, about two axes.</summary>
    public float SwayX { get; private set; }
    public float SwayZ { get; private set; }

    /// <summary>The sheet frame to show now (0 .. Columns*Rows-1), <paramref name="ahead"/> frames on.</summary>
    public int Frame(int ahead = 0)
    {
        int n = Columns * Rows;
        return (((int)(_t * Fps) + ahead) % n + n) % n;
    }

    /// <summary>Bottom-left UV of a sheet frame (Unity UVs: v up; frame 0 is the top-left one); a frame is 1/Columns x 1/Rows.</summary>
    public static (float U, float V) FrameOffset(int frame) =>
        (frame % Columns / (float)Columns, 1f - (frame / Columns + 1) / (float)Rows);

    /// <summary>The flame burns for <paramref name="seconds"/> as a flare, then settles.</summary>
    public void Flare(float seconds)
    {
        _flareLeft = Math.Max(seconds, FlareIn);
        _flareAge = 0f;
    }

    public void Update(float dt)
    {
        if (!(dt > 0f)) dt = 0f;
        _t += dt;
        if (_flareAge >= 0f)
        {
            _flareAge += dt;
            float up = Math.Min(1f, _flareAge / FlareIn);
            float down = _flareAge <= _flareLeft ? 1f : Math.Max(0f, 1f - (_flareAge - _flareLeft) / FlareOut);
            FlareAmount = Smooth(Math.Min(up, down));
            if (_flareAge > _flareLeft + FlareOut) _flareAge = -1f;
        }
        else FlareAmount = 0f;

        float n1 = MathF.Sin(_t * 11.3f) * 0.5f + MathF.Sin(_t * 17.9f + 1.3f) * 0.3f + MathF.Sin(_t * 5.1f + 0.4f) * 0.2f;
        float n2 = MathF.Sin(_t * 7.7f + 2.1f) * 0.6f + MathF.Sin(_t * 13.1f) * 0.4f;
        float big = 1f + (FlareScale - 1f) * FlareAmount;
        ScaleY = big * (1f + 0.12f * n1);
        ScaleX = big * (1f - 0.06f * n1);
        SwayX = 6f * n2;
        SwayZ = 5f * MathF.Sin(_t * 3.3f + 0.7f);
    }

    private static float Smooth(float x) => x * x * (3f - 2f * x);
}

/// <summary>
/// The Cuckoo's bird: hidden in the house until <see cref="Pop"/> (Last Grain, a level-up). It slides out of the door,
/// bobs three times as if calling, and slides back in. A pop during a visit starts the calls again from where it is.
/// </summary>
public sealed class CuckooMotion
{
    public const float SlideTime = 0.3f;
    public const float CallTime = 1.2f;
    public const int Calls = 3;

    private float _t = -1f, _callTime = CallTime;

    public bool Visible => _t >= 0f;

    /// <summary>0 = inside the house, 1 = all the way out.</summary>
    public float Out { get; private set; }

    /// <summary>Head-bob angle in degrees (the call), 0 when still.</summary>
    public float Bob { get; private set; }

    /// <summary>Out, call for <paramref name="callTime"/> seconds (one bob per <see cref="CallTime"/>/<see cref="Calls"/>
    /// s; the default is three), back in. The select screen uses a longer visit (the bird dance) and a short peek.</summary>
    public void Pop(float callTime = CallTime)
    {
        if (_t < 0f || _t > SlideTime + _callTime) _callTime = Math.Max(callTime, 0.2f);
        if (_t < 0f) _t = 0f;                                        // hidden: come out
        else if (_t >= SlideTime && _t <= SlideTime + _callTime) _t = SlideTime;   // calling: call again
        else if (_t > SlideTime + _callTime) _t = (1f - MathF.Sqrt(Math.Max(0f, 1f - Out))) * SlideTime; // going in: turn round where it is
        // still sliding out: carry on
    }

    public void Update(float dt)
    {
        if (_t < 0f)
        {
            Out = 0f;
            Bob = 0f;
            return;
        }

        if (dt > 0f) _t += dt;
        float total = SlideTime * 2f + _callTime;
        if (_t >= total)
        {
            _t = -1f;
            Out = 0f;
            Bob = 0f;
            return;
        }

        if (_t < SlideTime) Out = EaseOut(_t / SlideTime);
        else if (_t < SlideTime + _callTime) Out = 1f;
        else Out = 1f - EaseOut((_t - SlideTime - _callTime) / SlideTime);

        float c = _t - SlideTime;
        float calls = MathF.Max(1f, MathF.Round(_callTime / (CallTime / Calls)));
        Bob = c > 0f && c < _callTime ? 25f * MathF.Max(0f, MathF.Sin(c / _callTime * calls * MathF.PI)) : 0f;
    }

    private static float EaseOut(float x)
    {
        x = Math.Clamp(x, 0f, 1f);
        return 1f - (1f - x) * (1f - x);
    }
}

/// <summary>Where a skin's flame stands (Unity model space of its mesh).</summary>
public sealed class FlameLayout
{
    public float[] Pivot { get; set; } = new float[3];
    public float Height { get; set; } = 0.2f;

    public static FlameLayout? Parse(string json)
    {
        try
        {
            var l = JsonSerializer.Deserialize<FlameLayout>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return l != null && l.Pivot.Length == 3 && l.Height > 0f ? l : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>Where the cuckoo hides and how far it slides out (Unity model space of the skin mesh).</summary>
public sealed class BirdLayout
{
    public float[] Hidden { get; set; } = new float[3];
    public float[] Out { get; set; } = new float[3];

    public static BirdLayout? Parse(string json)
    {
        try
        {
            var l = JsonSerializer.Deserialize<BirdLayout>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return l != null && l.Hidden.Length == 3 && l.Out.Length == 3 ? l : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
