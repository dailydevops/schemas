namespace NetEvolve.Schemas.XQuery.Tests.Unit.Gaps;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed.ComputedTestSupport;

/// <summary>Gaps outside the constructors that surface when a query uses a direct constructor.</summary>
public class DirectConstructorGapTests
{
    // fn:id and fn:idref raise FODC0001 when the root of the node is not a document node.
    [Test]
    [Arguments("fn:id('id', <a/>)")]
    [Arguments("fn:idref('id', <a/>)")]
    public async Task IdOnATreeWithoutADocumentNode_RaisesFODC0001(string query) =>
        await Assert.That(Eval(query).Code).IsEqualTo("FODC0001");

    [Test]
    [Arguments("fn:id('id', document{<a/>})")]
    [Arguments("fn:idref('id', document{<a/>})")]
    public async Task IdOnATreeWithADocumentNode_GivesTheEmptySequence(string query) =>
        await Assert.That(Eval(query)).IsEqualTo((string.Empty, string.Empty));

    // A bad xml:base value is escaped and made absolute (QT3 XQST0046_01).
    [Test]
    public async Task BaseUri_OfABadXmlBase_IsEscapedAndMadeAbsolute()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithBaseUri(new Uri("file:///suite/misc/c.xml")).Build();
        var (value, code) = Eval("string(base-uri(<a xml:base=\"%gg\"/>))", context);
        await Assert.That((value, code)).IsEqualTo(("file:///suite/misc/%25gg", string.Empty));
    }
}
