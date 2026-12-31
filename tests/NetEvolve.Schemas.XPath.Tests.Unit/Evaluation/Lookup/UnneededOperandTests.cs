namespace NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Lookup;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.Optimization;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;

/// <summary>
/// XPath 4.0 does not raise a dynamic error in an operand that the result does not need: the key of a lookup on the empty sequence
/// and the items of a sequence that follow the last position that a leading positional predicate keeps. XPath 3.1 is unchanged.
/// </summary>
public class UnneededOperandTests
{
    private const string Zero = "let $zero := year-from-date(current-date()) idiv 10000 return ";

    [Test]
    [Arguments("()?(1 idiv 0)", "()")]
    [Arguments("[]?*?(xs:integer('x'))", "()")]
    [Arguments("()?(xs:integer('x'))", "()")]
    [Arguments("[1, 2]?(1)", "integer:1")]
    [Arguments("[1, 2]?(2 - 1)", "integer:1")]
    public async Task TheKeyOfALookupOnTheEmptySequence_IsNotEvaluated_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("[1, 2]?(1 idiv 0)", "FOAR0001")]
    [Arguments("[]?(1 idiv 0)", "FOAR0001")]
    [Arguments("[[]?*, 1]?*?(xs:integer('x'))", "FORG0001")]
    [Arguments("()?(1 idiv 0)", "FOAR0001", XPathVersion.V31)]
    public async Task TheKeyOfALookupIsEvaluated_WhenTheOperandHasItems_OrBeforeVersion40(
        string expression,
        string expected,
        XPathVersion version = XPathVersion.V40,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression, version)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("(\"a\", \"b\", \"c\", 1 idiv $zero)[position() = 1]", "string:a")]
    [Arguments("(\"a\", \"b\", \"c\", 1 idiv $zero)[2]", "string:b")]
    [Arguments("count((\"a\", \"b\", \"c\", 1 idiv $zero)[position() le 3])", "integer:3")]
    [Arguments("(\"a\", (\"b\", \"c\"), 1 idiv $zero)[position() = 3]", "string:c")]
    public async Task ItemsAfterTheLastKeptPosition_AreNotEvaluated_InVersion40(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(Zero + expression, XPathVersion.V40)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("(\"a\", \"b\", \"c\", 1 idiv $zero)[4]", XPathVersion.V40)]
    [Arguments("(\"a\", \"b\", \"c\", 1 idiv $zero)[last()]", XPathVersion.V40)]
    [Arguments("(\"a\", \"b\", \"c\", 1 idiv $zero)[position() ge 2]", XPathVersion.V40)]
    [Arguments("(\"a\", \"b\", \"c\", 1 idiv $zero)[position() = 1]", XPathVersion.V31)]
    [Arguments("(\"a\", \"b\", \"c\", 1 idiv $zero)[position() = 1]", XPathVersion.V30)]
    public async Task AnOperandThatTheResultNeeds_OrAnEarlierVersion_StillRaisesTheError(
        string expression,
        XPathVersion version,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(Zero + expression, version)).IsEqualTo("FOAR0001");
    }

    // The engine compiles with every optimization by default, and the positional cutoff is one of them.
    private static string Run(string expression, XPathVersion version)
    {
        var compiled = MapFixture.TryCompile(expression, out var diagnostic, version, XPathOptimizations.All)
            ?? throw new System.InvalidOperationException($"'{expression}' does not compile: {diagnostic.Code}");
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled.Evaluate(context));
    }

    private static string Code(string expression, XPathVersion version)
    {
        var compiled = MapFixture.TryCompile(expression, out var diagnostic, version, XPathOptimizations.All);
        if (compiled is null)
        {
            return diagnostic.QName.LocalName;
        }

        using var context = new XPathEvaluationContext();
        try
        {
            _ = compiled.Evaluate(context);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }
}
