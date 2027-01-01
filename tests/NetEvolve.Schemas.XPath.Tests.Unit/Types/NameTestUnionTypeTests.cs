namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The XPath 4.0 name test union in <c>element()</c>, <c>attribute()</c>, and <c>document-node(element())</c> as a sequence type.</summary>
public class NameTestUnionTypeTests
{
    private static readonly XPathStaticContext V40 = TypeFixture
        .Statics.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .Build();

    [Test]
    [Arguments("element(a|b)", "a", true)]
    [Arguments("element(a|b)", "b1", true)]
    [Arguments("element(b|c)", "a", false)]
    [Arguments("element(*|zz)", "a", true)]
    [Arguments("element(p:*|b)", "b1", true)]
    [Arguments("element(p:*|zz)", "b1", false)]
    [Arguments("element(*:e|zz)", "e", true)]
    [Arguments("element(a|b)", "id", false)]
    [Arguments("element(a|b)", "t1", false)]
    [Arguments("attribute(id|zz)", "id", true)]
    [Arguments("attribute(zz|yy)", "id", false)]
    [Arguments("attribute(id|zz)", "a", false)]
    [Arguments("document-node(element(a|b))", "doc", true)]
    [Arguments("document-node(element(b|c))", "doc", false)]
    [Arguments("document-node(element(a|b))", "a", false)]
    [Arguments("element(a|b, xs:untyped)", "a", true)]
    [Arguments("element(a|b, xs:string)", "a", false)]
    [Arguments("attribute(id|zz, xs:untypedAtomic)", "id", true)]
    [Arguments("element(a|b)+", "a", true)]
    public async Task Matches_ANameTestUnion_AcceptsTheNodesOfAnyMember(string type, string node, bool expected)
    {
        var matcher = SequenceTypeMatcher.Create(Parse(type), V40);

        await Assert
            .That(matcher.Matches(TypeFixture.Seq(XdmItem.FromNode(PathFixture.Node(node)))))
            .IsEqualTo(expected);
    }

    [Test]
    [Arguments("element(a|b)", "element(a|b)", true)]
    [Arguments("element(a|b)", "element(*)", true)]
    [Arguments("element(a|b)", "node()", true)]
    [Arguments("element(*)", "element(a|b)", false)]
    [Arguments("element(a)", "element(a|b)", true)]
    [Arguments("element(a|b)", "element(a|c)", false)]
    [Arguments("attribute(a|b)", "attribute(a|b)", true)]
    [Arguments("attribute(a|b)", "attribute(*)", true)]
    [Arguments("attribute(a|b)", "element(a|b)", false)]
    [Arguments("document-node(element(a|b))", "document-node()", true)]
    [Arguments("document-node(element(a|b))", "document-node(element(a|b))", true)]
    public async Task IsSubtypeOf_ANameTestUnion_IsCoveredByTheNamesOfTheOtherTest(
        string sub,
        string super,
        bool expected
    ) =>
        await Assert
            .That(SequenceTypeInfo.Bind(Parse(sub), V40).IsSubtypeOf(SequenceTypeInfo.Bind(Parse(super), V40)))
            .IsEqualTo(expected);

    private static SequenceType Parse(string type)
    {
        var text = $"() instance of {type}";
        return XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out var expression, out var diagnostic)
            ? ((InstanceOfExpression)expression!).Type
            : throw new InvalidOperationException($"The test type does not parse: {diagnostic.Code}");
    }
}
