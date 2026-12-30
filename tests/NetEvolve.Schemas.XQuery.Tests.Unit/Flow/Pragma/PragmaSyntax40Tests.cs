namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Pragma;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>XQuery 4.0 requires white space after <c>(#</c> of a pragma; below 4.0 the old form stays.</summary>
public class PragmaSyntax40Tests
{
    private static (string Value, string Code) Run(string query, XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        using var context = new XPathEvaluationContext();
        return (compiled.Program!.Evaluate(context).ToString()!, string.Empty);
    }

    [Test]
    [Arguments("(# local:a #) { 3 }")]
    [Arguments("(#\tlocal:a #) { 3 }")]
    [Arguments("(#\nlocal:a content #) { 3 }")]
    [Arguments("(# local:a#) { 3 }")]
    public async Task Pragma_WithWhiteSpaceAfterTheOpening_IsAcceptedAtEveryLevel(string query)
    {
        foreach (var level in new[] { XQueryVersion.V10, XQueryVersion.V30, XQueryVersion.V31, XQueryVersion.V40 })
        {
            await Assert.That(Run(query, level).Code).IsEqualTo(string.Empty);
        }
    }

    [Test]
    [Arguments("(#local:a #) { 3 }")]
    [Arguments("(#local:a#) { 3 }")]
    [Arguments("(#Q{urn:x}a #) { 3 }")]
    public async Task Pragma_WithoutWhiteSpaceAfterTheOpening_UnderV40_IsXPST0003(string query) =>
        await Assert.That(Run(query, XQueryVersion.V40).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("(#local:a #) { 3 }")]
    [Arguments("(#local:a#) { 3 }")]
    public async Task Pragma_WithoutWhiteSpaceAfterTheOpening_BelowV40_IsStillAccepted(string query)
    {
        await Assert.That(Run(query, XQueryVersion.V10).Code).IsEqualTo(string.Empty);
        await Assert.That(Run(query, XQueryVersion.V30).Code).IsEqualTo(string.Empty);
        await Assert.That(Run(query, XQueryVersion.V31).Code).IsEqualTo(string.Empty);
    }

    // ordered and unordered stay accepted; they have no effect.
    [Test]
    [Arguments("ordered { (2, 1) }")]
    [Arguments("unordered { 5 }")]
    public async Task OrderedAndUnordered_UnderV40_StayAccepted(string query) =>
        await Assert.That(Run(query, XQueryVersion.V40).Code).IsEqualTo(string.Empty);
}
