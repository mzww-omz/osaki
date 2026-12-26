using osaki.Game.Core;

namespace osaki.Tests;

[TestFixture]
public class AngularTests
{
    [Test]
    public void Wrap360_KeepsPositiveAngles()
    {
        Assert.That(Angular.Wrap360(0f), Is.EqualTo(0f));
        Assert.That(Angular.Wrap360(90f), Is.EqualTo(90f));
        Assert.That(Angular.Wrap360(359.9f), Is.EqualTo(359.9f));
    }

    [Test]
    public void Wrap360_WrapsAt360Boundary()
    {
        Assert.That(Angular.Wrap360(360f), Is.EqualTo(0f));
        Assert.That(Angular.Wrap360(370f), Is.EqualTo(10f));
        Assert.That(Angular.Wrap360(720f + 45f), Is.EqualTo(45f));
        Assert.That(Angular.Wrap360(-10f), Is.EqualTo(350f));
        Assert.That(Angular.Wrap360(-370f), Is.EqualTo(350f));
    }

    [Test]
    public void Delta_UsesShortestPathAcrossZero()
    {
        Assert.That(Angular.Delta(350f, 10f), Is.EqualTo(20f).Within(1e-4));
        Assert.That(Angular.Delta(10f, 350f), Is.EqualTo(-20f).Within(1e-4));
        Assert.That(Angular.Delta(0f, 180f), Is.EqualTo(180f).Within(1e-4));
        Assert.That(Angular.Delta(90f, 90f), Is.EqualTo(0f));
    }

    [Test]
    public void Distance_IsSymmetricAndBounded()
    {
        Assert.That(Angular.Distance(350f, 10f), Is.EqualTo(20f).Within(1e-4));
        Assert.That(Angular.Distance(10f, 350f), Is.EqualTo(20f).Within(1e-4));
        Assert.That(Angular.Distance(0f, 180f), Is.EqualTo(180f).Within(1e-4));
    }

    [Test]
    public void MoveTowards_ClampsToMaxDelta()
    {
        Assert.That(Angular.MoveTowards(0f, 90f, 30f), Is.EqualTo(30f));
        Assert.That(Angular.MoveTowards(0f, 90f, 200f), Is.EqualTo(90f));
        // Within maxDelta of the target: arrives exactly at the target, across the 0/360 wrap.
        Assert.That(Angular.MoveTowards(350f, 10f, 30f), Is.EqualTo(10f).Within(1e-4));
        Assert.That(Angular.MoveTowards(10f, 350f, 30f), Is.EqualTo(350f).Within(1e-4));
        // Beyond maxDelta: moves along the shortest path across the wrap.
        Assert.That(Angular.MoveTowards(350f, 90f, 30f), Is.EqualTo(20f).Within(1e-4));
        Assert.That(Angular.MoveTowards(10f, 270f, 30f), Is.EqualTo(340f).Within(1e-4));
    }

    [Test]
    public void Lerp_FollowsShortestPath()
    {
        Assert.That(Angular.Lerp(350f, 10f, 0.5f), Is.EqualTo(0f).Within(1e-4));
        Assert.That(Angular.Lerp(0f, 90f, 0.5f), Is.EqualTo(45f).Within(1e-4));
        Assert.That(Angular.Lerp(10f, 350f, 0.5f), Is.EqualTo(0f).Within(1e-4));
    }

    [Test]
    public void Mean_HandlesWraparound()
    {
        Assert.That(Angular.Mean(new[] { 350f, 10f }), Is.EqualTo(0f).Within(1e-4));
        Assert.That(Angular.Mean(new[] { 0f, 90f, 180f }), Is.EqualTo(90f).Within(1e-4));
    }

    [Test]
    public void VectorRoundTrip()
    {
        for (float angle = 0; angle < 360; angle += 15f)
        {
            var v = Angular.ToVector(angle, 100f);
            Assert.That(v.Length, Is.EqualTo(100f).Within(1e-3));
            Assert.That(Angular.FromVector(v), Is.EqualTo(angle).Within(1e-3), $"angle {angle}");
        }
    }
}
