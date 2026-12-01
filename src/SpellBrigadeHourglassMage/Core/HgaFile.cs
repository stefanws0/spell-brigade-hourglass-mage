namespace SpellBrigadeHourglassMage.Core;

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

/// <summary>A rotation without Unity, for the animation sampler.</summary>
public readonly struct Q
{
    public readonly float X, Y, Z, W;

    public Q(float x, float y, float z, float w)
    {
        X = x;
        Y = y;
        Z = z;
        W = w;
    }

    public static Q Identity => new(0, 0, 0, 1);

    public static float Dot(Q a, Q b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z + a.W * b.W;

    public Q Normalized()
    {
        float n = MathF.Sqrt(X * X + Y * Y + Z * Z + W * W);
        return n < 1e-8f ? Identity : new Q(X / n, Y / n, Z / n, W / n);
    }

    /// <summary>Normalised lerp along the shortest arc (plenty for frames 1/30 s apart and short crossfades).</summary>
    public static Q Nlerp(Q a, Q b, float t)
    {
        if (Dot(a, b) < 0) b = new Q(-b.X, -b.Y, -b.Z, -b.W);
        return new Q(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Z + (b.Z - a.Z) * t, a.W + (b.W - a.W) * t).Normalized();
    }

    public static Q operator *(Q a, Q b) => new(
        a.W * b.X + a.X * b.W + a.Y * b.Z - a.Z * b.Y,
        a.W * b.Y - a.X * b.Z + a.Y * b.W + a.Z * b.X,
        a.W * b.Z + a.X * b.Y - a.Y * b.X + a.Z * b.W,
        a.W * b.W - a.X * b.X - a.Y * b.Y - a.Z * b.Z);

    public V3 Rotate(V3 v)
    {
        var p = this * new Q(v.X, v.Y, v.Z, 0) * new Q(-X, -Y, -Z, W);
        return new V3(p.X, p.Y, p.Z);
    }

    /// <summary>Angle between two rotations in degrees.</summary>
    public static float AngleDeg(Q a, Q b) => 2f * MathF.Acos(Math.Min(1f, MathF.Abs(Dot(a.Normalized(), b.Normalized())))) * 180f / MathF.PI;
}

/// <summary>One bone's local transform (relative to its parent).</summary>
public struct BonePose
{
    public V3 Pos;
    public Q Rot;

    public BonePose(V3 pos, Q rot)
    {
        Pos = pos;
        Rot = rot;
    }

    public static BonePose Lerp(BonePose a, BonePose b, float t) => new(
        new V3(a.Pos.X + (b.Pos.X - a.Pos.X) * t, a.Pos.Y + (b.Pos.Y - a.Pos.Y) * t, a.Pos.Z + (b.Pos.Z - a.Pos.Z) * t),
        Q.Nlerp(a.Rot, b.Rot, t));
}

public sealed class HgaBone
{
    public string Name = "";
    public int Parent = -1;
    public BonePose Rest;

    /// <summary>Row-major 4x4, mesh space → bone space.</summary>
    public float[] Bindpose = new float[16];
}

public sealed class HgaClip
{
    public string Name = "";
    public float Fps = 30f;
    public int Frames;
    public bool Loop;

    /// <summary>[frame * boneCount + bone]</summary>
    public BonePose[] Poses = Array.Empty<BonePose>();

    public float Length => Frames / Fps;
}

/// <summary>
/// The Hourglass Mage's own skeleton and baked clips (HGA1, written by tools/blender/export_hga.py, already in Unity
/// space), plus sampling and blending. Pure C#: the game side only copies poses onto Transforms.
/// </summary>
public sealed class HgaFile
{
    public readonly List<HgaBone> Bones = new();
    public readonly Dictionary<string, HgaClip> Clips = new(StringComparer.Ordinal);

    public int BoneCount => Bones.Count;

    public int IndexOf(string bone) => Bones.FindIndex(b => b.Name == bone);

    public static HgaFile Read(byte[] data)
    {
        using var r = new BinaryReader(new MemoryStream(data));
        var magic = Encoding.ASCII.GetString(r.ReadBytes(4));
        if (magic != "HGA1") throw new InvalidDataException($"Not an HGA1 file (magic '{magic}').");
        int version = r.ReadInt32(), nb = r.ReadInt32();
        if (version != 1) throw new InvalidDataException($"Unsupported HGA version {version}.");
        if (nb <= 0 || nb > 256) throw new InvalidDataException($"Bad bone count {nb}.");
        var f = new HgaFile();
        for (int i = 0; i < nb; i++)
        {
            var b = new HgaBone { Name = Str(r), Parent = r.ReadInt32() };
            if (b.Parent < -1 || b.Parent >= i) throw new InvalidDataException($"Bone {b.Name} has parent {b.Parent}; parents must come first.");
            b.Rest = Pose(r);
            for (int k = 0; k < 16; k++) b.Bindpose[k] = r.ReadSingle();
            f.Bones.Add(b);
        }

        int nc = r.ReadInt32();
        for (int c = 0; c < nc; c++)
        {
            var clip = new HgaClip { Name = Str(r), Fps = r.ReadSingle(), Frames = r.ReadInt32(), Loop = r.ReadByte() != 0 };
            if (clip.Frames <= 0 || clip.Fps <= 0) throw new InvalidDataException($"Clip {clip.Name} is empty.");
            clip.Poses = new BonePose[clip.Frames * nb];
            for (int k = 0; k < clip.Poses.Length; k++) clip.Poses[k] = Pose(r);
            f.Clips[clip.Name] = clip;
        }

        return f;
    }

    private static string Str(BinaryReader r) => Encoding.UTF8.GetString(r.ReadBytes(r.ReadInt32()));

    private static BonePose Pose(BinaryReader r) =>
        new(new V3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()), new Q(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), r.ReadSingle()).Normalized());

    /// <summary>
    /// Writes the clip's pose at <paramref name="time"/> seconds into <paramref name="into"/>. Looping clips wrap
    /// (the last frame blends back into the first); one-shot clips hold their last frame.
    /// </summary>
    public void Sample(HgaClip clip, float time, BonePose[] into)
    {
        int nb = Bones.Count;
        float f = time * clip.Fps;
        int a, b;
        float t;
        if (clip.Loop)
        {
            f %= clip.Frames;
            if (f < 0) f += clip.Frames;
            a = (int)f;
            t = f - a;
            b = (a + 1) % clip.Frames;
        }
        else
        {
            f = Math.Clamp(f, 0, clip.Frames - 1);
            a = (int)f;
            t = f - a;
            b = Math.Min(a + 1, clip.Frames - 1);
        }

        for (int i = 0; i < nb; i++) into[i] = BonePose.Lerp(clip.Poses[a * nb + i], clip.Poses[b * nb + i], t);
    }

    /// <summary>into = lerp(into, other, weight), per bone.</summary>
    public static void Blend(BonePose[] into, BonePose[] other, float weight)
    {
        if (weight <= 0) return;
        for (int i = 0; i < into.Length; i++) into[i] = weight >= 1 ? other[i] : BonePose.Lerp(into[i], other[i], weight);
    }

    /// <summary>Model-space position of each bone for a pose (for tests and checks).</summary>
    public V3[] WorldPositions(BonePose[] pose)
    {
        var rot = new Q[Bones.Count];
        var pos = new V3[Bones.Count];
        for (int i = 0; i < Bones.Count; i++)
        {
            int p = Bones[i].Parent;
            if (p < 0)
            {
                rot[i] = pose[i].Rot;
                pos[i] = pose[i].Pos;
            }
            else
            {
                rot[i] = rot[p] * pose[i].Rot;
                var d = rot[p].Rotate(pose[i].Pos);
                pos[i] = new V3(pos[p].X + d.X, pos[p].Y + d.Y, pos[p].Z + d.Z);
            }
        }

        return pos;
    }

    /// <summary>
    /// The transform from model space into one bone's space in the rest pose (what its bind pose does), as a rotation
    /// and an offset: boneLocal = Rot.Rotate(model) + Pos. A child of that bone with this local transform puts mesh
    /// coordinates exactly where the skinned mesh has them (used for the clock hands under the Head bone).
    /// </summary>
    public BonePose ModelToBone(int bone)
    {
        var rot = Q.Identity;
        var pos = new V3(0, 0, 0);
        var chain = new List<int>();
        for (int i = bone; i >= 0; i = Bones[i].Parent) chain.Insert(0, i);
        foreach (var i in chain)
        {
            var d = rot.Rotate(Bones[i].Rest.Pos);
            pos = new V3(pos.X + d.X, pos.Y + d.Y, pos.Z + d.Z);
            rot = rot * Bones[i].Rest.Rot;
        }

        var inv = new Q(-rot.X, -rot.Y, -rot.Z, rot.W).Normalized();
        var p = inv.Rotate(pos);
        return new BonePose(new V3(-p.X, -p.Y, -p.Z), inv);
    }

    public BonePose[] RestPose()
    {
        var r = new BonePose[Bones.Count];
        for (int i = 0; i < r.Length; i++) r[i] = Bones[i].Rest;
        return r;
    }
}

/// <summary>
/// Which clip plays and how they blend: Idle/Run crossfade on the "is moving" flag, Flip plays once over the top.
/// Pure state; the game side feeds it time and flags and applies the resulting weights.
/// </summary>
public sealed class ClipMixer
{
    public float CrossfadeTime = 0.12f;
    public float FlipBlend = 0.08f;

    /// <summary>0 = all Idle, 1 = all Run.</summary>
    public float RunWeight { get; private set; }

    public float IdleTime { get; private set; }
    public float RunTime { get; private set; }

    /// <summary>Seconds into the current one-shot (Flip or Select), or -1 when none is playing.</summary>
    public float FlipTime { get; private set; } = -1f;

    /// <summary>Starts (or restarts) the one-shot layer; the caller picks the clip (Flip in game, Select in the menu).</summary>
    public void PlayFlip() { FlipTime = 0f; FlipHeld = false; }

    /// <summary>0.8.16 capture aid: holds the one-shot at <paramref name="seconds"/> (it does not advance); a negative
    /// value releases it and ends the one-shot.</summary>
    public void HoldFlip(float seconds) { FlipHeld = seconds >= 0; FlipTime = seconds >= 0 ? seconds : -1f; }

    public bool FlipHeld { get; private set; }

    /// <param name="dt">frame time already scaled by the animator speed (0 while frozen)</param>
    /// <param name="runRate">extra speed for the Run clip (the game's SpeedMultiplier parameter)</param>
    public void Advance(float dt, bool moving, float runRate, float flipLength)
    {
        float step = CrossfadeTime <= 0 ? 1f : dt / CrossfadeTime;
        RunWeight = Math.Clamp(RunWeight + (moving ? step : -step), 0f, 1f);
        IdleTime += dt;
        RunTime += dt * Math.Max(0f, runRate);
        if (FlipTime >= 0 && !FlipHeld)
        {
            FlipTime += dt;
            if (FlipTime >= flipLength) FlipTime = -1f;
        }
    }

    /// <summary>Lets the run follow an external clock (the game's own Move state, so footstep sounds line up).</summary>
    public void SyncRun(float seconds) => RunTime = seconds;

    public void SyncIdle(float seconds) => IdleTime = seconds;

    /// <summary>Weight of the Flip pose over Idle/Run: fades in and out over <see cref="FlipBlend"/>.</summary>
    public float FlipWeight(float flipLength)
    {
        if (FlipTime < 0) return 0f;
        if (FlipBlend <= 0) return 1f;
        float x = Math.Clamp(Math.Min(FlipTime, flipLength - FlipTime) / FlipBlend, 0f, 1f);
        return x * x * (3f - 2f * x);   // eased (0.8.12): the select-screen blends are long enough to see a linear ramp
    }
}
