namespace SpellBrigadeHourglassMage.Tests;

using System.Collections.Generic;
using SpellBrigadeHourglassMage.Core;
using Xunit;

public class TreeWalkTests
{
    private sealed class Node
    {
        public string Name = "";
        public Node? Parent;
        public string? Component;
        public readonly List<Node> Children = new();

        public Node Add(string name, string? component = null)
        {
            var c = new Node { Name = name, Parent = this, Component = component };
            Children.Add(c);
            return c;
        }
    }

    // the gameplay prefab's shape: the Animator sits on a parent of the body renderer
    private static (Node root, Node body, Node deep) Prefab()
    {
        var root = new Node { Name = "GameplayPlayer" };
        var visual = root.Add("Visual", "Animator");
        var model = visual.Add("Model");
        var body = model.Add("Body");
        var deep = visual.Add("HourglassModel").Add("Root").Add("Pelvis", "HourglassAnimator");
        return (root, body, deep);
    }

    private static string? Above(Node n, string what) =>
        TreeWalk.Above<Node, string>(n, x => x.Parent, x => x.Component == what ? x.Name : null);

    private static string? Below(Node n, string what) =>
        TreeWalk.Below<Node, string>(n, x => x.Children.Count, (x, i) => x.Children[i], x => x.Component == what ? x.Name : null);

    [Fact]
    public void FindsTheAnimatorOnAParent()
    {
        var (_, body, _) = Prefab();
        Assert.Equal("Visual", Above(body, "Animator"));
    }

    [Fact]
    public void ChecksTheNodeItselfFirst()
    {
        var (root, _, _) = Prefab();
        root.Component = "Animator";
        Assert.Equal("GameplayPlayer", Above(root, "Animator"));
        Assert.Equal("GameplayPlayer", Below(root, "Animator"));
    }

    [Fact]
    public void NullWhenNothingAboveOrBelow()
    {
        var (root, body, _) = Prefab();
        Assert.Null(Above(root, "Animator"));
        Assert.Null(Above(body, "Missing"));
        Assert.Null(Below(root, "Missing"));
        Assert.Null(TreeWalk.Above<Node, string>(null, x => x.Parent, x => x.Name));
    }

    [Fact]
    public void FindsAComponentDeepBelow()
    {
        var (root, _, _) = Prefab();
        Assert.Equal("Pelvis", Below(root, "HourglassAnimator"));
    }
}
