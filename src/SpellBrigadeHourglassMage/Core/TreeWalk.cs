namespace SpellBrigadeHourglassMage.Core;

using System;

/// <summary>
/// Hand-written hierarchy searches. This game's Il2CppInterop throws a VerificationException from the generic
/// GetComponentInParent&lt;T&gt;(bool) (and, by the same Cast&lt;T&gt; path, GetComponentInChildren&lt;T&gt;), so the mod walks
/// the transforms itself and asks each one with the plain GetComponent. Kept free of Unity types so it can be tested.
/// </summary>
public static class TreeWalk
{
    /// <summary>The first non-null <paramref name="get"/> result on <paramref name="node"/> or one of its parents.</summary>
    public static TResult? Above<TNode, TResult>(TNode? node, Func<TNode, TNode?> parent, Func<TNode, TResult?> get)
        where TNode : class where TResult : class
    {
        for (var n = node; n != null; n = parent(n))
        {
            var r = get(n);
            if (r != null) return r;
        }

        return null;
    }

    /// <summary>Depth-first, the node itself first: the first non-null <paramref name="get"/> result.</summary>
    public static TResult? Below<TNode, TResult>(TNode node, Func<TNode, int> childCount, Func<TNode, int, TNode> child, Func<TNode, TResult?> get)
        where TNode : class where TResult : class
    {
        var r = get(node);
        if (r != null) return r;
        int count = childCount(node);
        for (int i = 0; i < count; i++)
        {
            r = Below(child(node, i), childCount, child, get);
            if (r != null) return r;
        }

        return null;
    }
}
