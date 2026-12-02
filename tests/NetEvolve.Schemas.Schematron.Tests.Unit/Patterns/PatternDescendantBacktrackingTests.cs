namespace NetEvolve.Schemas.Schematron.Tests.Unit.Patterns;

using System;
using System.Linq;
using NetEvolve.Schemas.Schematron.Patterns;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using static PatternFixture;

/// <summary>A pattern with several <c>//</c> steps tests every (step, ancestor) pair at most once per candidate (#1913).</summary>
public class PatternDescendantBacktrackingTests
{
    private const int Depth = 60;

    // The deepest node of <a><a>...<z/>...</a></a>.
    private static XPathNode Deepest(int depth)
    {
        var xml =
            string.Concat(Enumerable.Repeat("<a>", depth)) + "<z/>" + string.Concat(Enumerable.Repeat("</a>", depth));
        var node = XmlDocumentLoader.Load(xml.AsSpan()).Document;
        while (!node.FirstChild.IsEmpty)
        {
            node = node.FirstChild;
        }

        return new XPathNode(node);
    }

    [Test]
    public async Task Matches_ManyDescendantSteps_WithoutAMatchingStart_TestsEachPairOnce()
    {
        var binding = new PatternTestBinding();
        var matcher = new PatternMatcher(binding);
        var compiled = Compile(matcher, "x//a[true()]//a[true()]//a[true()]//a[true()]//a[true()]//z");
        using var run = binding.BeginRun(null!, default);

        var status = matcher.Matches(compiled, run, Deepest(Depth), out var matched);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(matched).IsFalse();
        await Assert.That(binding.EvaluateCalls).IsLessThan(Depth * 6);
    }

    [Test]
    public async Task Matches_ManyDescendantSteps_WithAMatchingStart_Matches()
    {
        var binding = new PatternTestBinding();
        var matcher = new PatternMatcher(binding);
        var compiled = Compile(matcher, "//a[true()]//a[true()]//a[true()]//z");
        using var run = binding.BeginRun(null!, default);

        var status = matcher.Matches(compiled, run, Deepest(Depth), out var matched);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(matched).IsTrue();
    }

    [Test]
    public async Task Matches_DescendantStepWithAFailingPredicate_ReportsTheProblem()
    {
        var binding = new PatternTestBinding();
        var matcher = new PatternMatcher(binding);
        var compiled = Compile(matcher, "//a[bad]//z");
        using var run = binding.BeginRun(null!, default);

        var status = matcher.Matches(compiled, run, Deepest(3), out var matched);

        await Assert.That(status).IsEqualTo(QueryStatus.Problem);
        await Assert.That(matched).IsFalse();
    }

    [Test]
    public async Task Matches_ChildStepThatMatchesTheDocumentNode_HasNoParentToContinueWith()
    {
        var binding = new PatternTestBinding();
        var matcher = new PatternMatcher(binding);
        var compiled = Compile(matcher, "a/document-node()");
        using var run = binding.BeginRun(null!, default);

        var status = matcher.Matches(compiled, run, Node("doc"), out var matched);

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(matched).IsFalse();
    }
}
