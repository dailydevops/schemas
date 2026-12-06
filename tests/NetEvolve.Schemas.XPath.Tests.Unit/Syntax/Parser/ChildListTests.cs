namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Parser;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;

public class ChildListTests
{
    [Test]
    [Arguments("a", null, "a", null)]
    [Arguments("p:a", "p", "a", null)]
    [Arguments("Q{urn:x}a", null, "a", "urn:x")]
    public async Task Parse_NameTest_SplitsPrefixLocalNameAndNamespace(
        string text,
        string? prefix,
        string local,
        string? namespaceName
    )
    {
        var step = (AxisStep)Parse(text, XPathVersion.V30);
        var test = (NameTest)step.Test;

        await Assert.That(test.Kind).IsEqualTo(NameTestKind.QualifiedName);
        await Assert.That(test.Prefix).IsEqualTo(prefix);
        await Assert.That(test.LocalName).IsEqualTo(local);
        await Assert.That(test.NamespaceUri).IsEqualTo(namespaceName);
        await Assert.That(test.Location.Length).IsEqualTo(step.Location.Length);
    }

    [Test]
    public async Task Parse_StepWithoutPredicates_HasEmptyPredicates()
    {
        var step = (AxisStep)Parse("a");

        await Assert.That(step.Predicates.Count).IsEqualTo(0);
    }

    [Test]
    public async Task Parse_CallsAndPredicates_KeepTheirChildLists()
    {
        var call = (FunctionCall)Parse("f()");
        var dynamic = (DynamicFunctionCall)Parse("f()()", XPathVersion.V30);
        var path = (PathExpression)Parse("a[1][2]/b/c");
        var step = (AxisStep)path.Steps[0];

        await Assert.That(call.Arguments.Count).IsEqualTo(0);
        await Assert.That(dynamic.Arguments.Count).IsEqualTo(0);
        await Assert.That(path.Steps.Count).IsEqualTo(3);
        await Assert.That(step.Predicates.Count).IsEqualTo(2);
        await Assert.That(((FunctionCall)Parse("f(1, 2)")).Arguments.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Parse_NestedLists_KeepOrderAndContent()
    {
        var path = (PathExpression)Parse("/a[f(b/c, 2)[1]]//d[e][g(h)]/i");
        var first = (AxisStep)path.Steps[0];
        var last = (AxisStep)path.Steps[^1];
        var outer = (FilterExpression)first.Predicates[0];
        var call = (FunctionCall)outer.Primary;

        await Assert.That(path.Root).IsEqualTo(PathRoot.Root);
        await Assert.That(path.Steps.Count).IsEqualTo(4);
        await Assert.That(call.Arguments.Count).IsEqualTo(2);
        await Assert.That(((PathExpression)call.Arguments[0]).Steps.Count).IsEqualTo(2);
        await Assert.That(((AxisStep)path.Steps[2]).Predicates.Count).IsEqualTo(2);
        await Assert.That(((NameTest)last.Test).LocalName).IsEqualTo("i");
    }

    [Test]
    public async Task Parse_PathWithPredicates_AllocatesNoMoreThanTheBudget()
    {
        const string text = "/a[b = 1]/c[d]//e[f(g, h)]/i/j";
        var checksum = 0;
        for (var i = 0; i < 200; i++)
        {
            checksum += ((PathExpression)Parse(text)).Steps.Count;
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1000; i++)
        {
            checksum += ((PathExpression)Parse(text)).Steps.Count;
        }

        // Budget: 2216 B per parse before the scratch stack, 1872 B after.
        var perParse = (GC.GetAllocatedBytesForCurrentThread() - before) / 1000;

        await Assert.That(perParse).IsLessThanOrEqualTo(2000L);
        await Assert.That(checksum).IsGreaterThan(0);
    }

    private static Expression Parse(string text, XPathVersion version = XPathVersion.V20) =>
        XPathParser.TryParse(text.AsSpan(), version, out var expression, out _)
            ? expression!
            : throw new InvalidOperationException(text);
}
