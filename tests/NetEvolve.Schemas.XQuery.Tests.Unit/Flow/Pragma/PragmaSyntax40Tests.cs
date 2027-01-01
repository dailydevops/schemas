namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Pragma;

using System.Globalization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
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
        return (Render(compiled.Program!.Evaluate(context)), string.Empty);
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
    [Arguments("(#")]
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

    // Under XQuery 4.0 a pragma needs white space after "(#", so "(#" followed by a name opens a parenthesized QName literal.
    [Test]
    [Arguments("count((#a, #b))", "2")]
    [Arguments("count((#xml:space))", "1")]
    [Arguments("max((#xml:space, #xml:id, #fn:min)) eq #xml:space", "true")]
    [Arguments("min((#xml:space, #xml:id, #fn:min)) eq #fn:min", "true")]
    [Arguments("{#xml:space: true(), #xml:base: false()}//(#xml:base, #xml:space) ! jkey() => count()", "2")]
    public async Task ParenthesizedQNameLiteral_UnderV40_IsNotAPragma(string query, string expected)
    {
        var (value, code) = Run(query, XQueryVersion.V40);

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    public async Task ParenthesizedQNameLiteral_BelowV40_IsStillAPragma() =>
        await Assert.That(Run("count((#a, #b))", XQueryVersion.V31).Code).IsEqualTo("XPST0003");

    // ordered and unordered stay accepted; they have no effect.
    [Test]
    [Arguments("ordered { (2, 1) }")]
    [Arguments("unordered { 5 }")]
    public async Task OrderedAndUnordered_UnderV40_StayAccepted(string query) =>
        await Assert.That(Run(query, XQueryVersion.V40).Code).IsEqualTo(string.Empty);

    private static string Render(XdmSequence value)
    {
        var parts = new string[value.Count];
        for (var i = 0; i < parts.Length; i++)
        {
            var item = value[i];
            parts[i] =
                item.TryGetString(out var text) ? text!
                : item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
                : item.TryGetBoolean(out var boolean) ? (boolean ? "true" : "false")
                : item.ToString()!;
        }

        return string.Join(" ", parts);
    }
}
