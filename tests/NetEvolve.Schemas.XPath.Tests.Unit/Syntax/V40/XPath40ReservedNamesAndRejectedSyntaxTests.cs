namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;

/// <summary>
/// XPath 4.0 no longer reserves the names of the sequence type and node kind keywords as function names, and it rejects keyword
/// arguments and the placeholder on a method call, keyword arguments on a function reference, and a hexadecimal arity.
/// </summary>
public class XPath40ReservedNamesAndRejectedSyntaxTests
{
    [Test]
    [Arguments("empty-sequence()", "XPST0017")]
    [Arguments("fn:exists(empty-sequence#0)", "XPST0017")]
    [Arguments("empty-sequence#0", "XPST0017")]
    [Arguments("fn:empty-sequence()", "XPST0017")]
    public async Task AFunctionNamedLikeAKeyword_IsAnUnknownFunction_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(CodeOf(expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("empty-sequence()")]
    [Arguments("empty-sequence#0")]
    public async Task AFunctionNamedLikeAKeyword_IsAStaticSyntaxError_InVersion31(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(CodeOf(expression, XPathVersion.V31)).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("let $f := substring#2 return $f(value := 'abc', start := 2)")]
    [Arguments("substring#2(value := 'abc', start := 2)")]
    [Arguments("let $f := substring#2 return 'abc' => $f(start := 2)")]
    [Arguments("{ 'f': fn($map, $x) { $x } } =?> f(x := 1)")]
    [Arguments("{ 'f': fn($map, $x) { $x } } =?> f(?)")]
    [Arguments("fn:true#0x0()")]
    public async Task TheProposedSyntax_IsAStaticSyntaxError_InVersion40(
        string expression,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(CodeOf(expression, XPathVersion.V40)).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments("let $f := substring#2 return $f('abc', 2)", "string:bc")]
    [Arguments("substring#2('abc', 2)", "string:bc")]
    [Arguments("{ 'f': fn($map, $x) { $x } } =?> f(1)", "integer:1")]
    [Arguments("let $f := fn($a, $b) { $a - $b } return $f(10, b := 4)", "integer:6")]
    [Arguments("fn:true#0()", "boolean:True")]
    public async Task TheAcceptedForms_KeepWorking_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);
    }

    /// <summary>The local name of the error code that parsing, compiling, or evaluating raises, empty when none.</summary>
    private static string CodeOf(string expression, XPathVersion version) =>
        XPathParser.TryParse(expression.AsSpan(), version, out _, out var diagnostic)
            ? FunctionItemFixture.Code(expression, version: version)
            : diagnostic.QName.LocalName;
}
