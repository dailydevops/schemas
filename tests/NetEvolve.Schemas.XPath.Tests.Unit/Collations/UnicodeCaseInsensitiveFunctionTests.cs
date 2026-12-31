namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The Unicode case-insensitive collation of XPath 4.0 (Functions and Operators 4.0, 5.3.4) as the functions that take a collation see it:
/// strings compare as their lower-cased forms, a match can start or end inside the code points of one lower-cased character, and the
/// collation is not known under XPath 3.1 and lower.
/// </summary>
public class UnicodeCaseInsensitiveFunctionTests
{
    private const string Uci = "http://www.w3.org/2005/xpath-functions/collation/unicode-case-insensitive";

    [Test]
    [Arguments("fn:contains('ALPHA', 'ph', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:contains('KÜCHE', 'ü', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:contains('KÜCHE', 'ue', '" + Uci + "')", "boolean:False")]
    [Arguments("fn:contains('ΣΑΣ', 'ΣΑς', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:contains('ΣΑΣΑ', 'ΣΑΣ', '" + Uci + "')", "boolean:False")]
    [Arguments("fn:contains('\u0130', 'i\u0307', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:contains('\u0130', 'i', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:starts-with('ΣΑΣ', 'σας', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:starts-with('\u0130x', 'i', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:ends-with('xABC', 'abc', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:ends-with('x\u0130', '\u0307', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:substring-before('x\u0130y', 'i', '" + Uci + "')", "string:x")]
    [Arguments("fn:substring-before('x\u0130y', '\u0307y', '" + Uci + "')", "string:x")]
    [Arguments("fn:substring-after('x\u0130y', 'i', '" + Uci + "')", "string:y")]
    [Arguments("fn:substring-after('ΣΑΣ x', 'ς', '" + Uci + "')", "string: x")]
    [Arguments("fn:substring-before-last('aXbxc', 'X', '" + Uci + "')", "string:aXb")]
    [Arguments("fn:substring-after-last('aXbxc', 'X', '" + Uci + "')", "string:c")]
    [Arguments("fn:substring-before-last('\u03A3\u03A3', '\u03C3', '" + Uci + "')", "string:")]
    [Arguments("fn:substring-after-last('\u03A3\u03A3', '\u03C3', '" + Uci + "')", "string:\u03A3")]
    [Arguments("fn:substring-before-last('\u03A3\u03A3', '\u03C2', '" + Uci + "')", "string:\u03A3")]
    [Arguments("fn:substring-before-last('a\u0130b\u0130c', 'i', '" + Uci + "')", "string:a\u0130b")]
    [Arguments("fn:substring-after-last('a\u0130b\u0130c', '\u0307', '" + Uci + "')", "string:c")]
    [Arguments("fn:substring-before-last('abc', 'x', '" + Uci + "')", "string:")]
    [Arguments("fn:compare('a', 'B', '" + Uci + "')", "integer:-1")]
    [Arguments("fn:compare('b', 'A', '" + Uci + "')", "integer:1")]
    [Arguments("fn:compare('ä', 'Ä', '" + Uci + "')", "integer:0")]
    [Arguments("fn:compare('bää', 'BÄÄB', '" + Uci + "')", "integer:-1")]
    [Arguments("fn:collation-key('ALPHA', '" + Uci + "') eq fn:collation-key('alpha', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:collation-key('KÜCHE', '" + Uci + "') eq fn:collation-key('Küche', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:collation-key('ΣΔΛ', '" + Uci + "') eq fn:collation-key('σδλ', '" + Uci + "')", "boolean:True")]
    [Arguments(
        "fn:collation-key('ALPHA', '" + Uci + "') lt fn:collation-key('alphabet', '" + Uci + "')",
        "boolean:True"
    )]
    [Arguments(
        "fn:collation-key('alpha', '" + Uci + "') lt fn:collation-key('Alphabet', '" + Uci + "')",
        "boolean:True"
    )]
    [Arguments("fn:collation-key('dünn', '" + Uci + "') lt fn:collation-key('DÜNNER', '" + Uci + "')", "boolean:True")]
    [Arguments("fn:collation-available('" + Uci + "')", "boolean:True")]
    public async Task Function_UnderXPath40_UsesTheCollation(string expression, string expected) =>
        await Assert.That(Run(expression, XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    [Arguments(XPathVersion.V31)]
    [Arguments(XPathVersion.V30)]
    public async Task Function_UnderXPath31AndLower_StaysUnknown(XPathVersion version)
    {
        await Assert.That(Code($"fn:contains('ALPHA', 'ph', '{Uci}')", version)).IsEqualTo("FOCH0002");
        await Assert.That(Code($"fn:compare('a', 'B', '{Uci}')", version)).IsEqualTo("FOCH0002");
        await Assert.That(StaticsFor(version).TryGetCollation(Uci, out _)).IsFalse();
    }

    [Test]
    public async Task Function_ContextCopiedFromXPath40AndSwitchedToXPath31_DoesNotKeepTheCollation()
    {
        var copied = StaticsFor(XPathVersion.V40).ToBuilder().WithVersion(XPathVersion.V31).Build();

        await Assert.That(copied.TryGetCollation(Uci, out _)).IsFalse();
    }

    [Test]
    public async Task Function_CollationAddedBeforeTheVersionIsSet_KeepsTheCollationOfTheVersion()
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithCollation(new HostCollations.CaseBlind())
            .WithVersion(XPathVersion.V40)
            .Build();

        await Assert.That(statics.TryGetCollation(Uci, out var collation)).IsTrue();
        await Assert.That(collation!.Uri).IsEqualTo(Uci);
        await Assert.That(statics.TryGetCollation(HostCollations.CaseBlindUri, out _)).IsTrue();
    }

    [Test]
    public async Task Function_HostCollationWithTheSameUri_Wins()
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(XPathVersion.V40)
            .WithCollation(new UpperHost())
            .Build();

        await Assert.That(statics.TryGetCollation(Uci, out var collation)).IsTrue();
        await Assert.That(collation).IsTypeOf<UpperHost>();
    }

    [Test]
    public async Task Function_DefaultCollationDeclaredAsTheCollation_AppliesToCallsWithoutAnArgument()
    {
        var statics = StaticsFor(XPathVersion.V40).ToBuilder().WithDefaultCollation(Uci).Build();

        await Assert.That(Describe(statics, "fn:contains('ALPHA', 'ph')", XPathVersion.V40)).IsEqualTo("boolean:True");
        await Assert.That(Describe(statics, "fn:default-collation()", XPathVersion.V40)).IsEqualTo($"string:{Uci}");
    }

    private static XPathStaticContext StaticsFor(XPathVersion version) =>
        XPathStaticContext.Default.ToBuilder().WithVersion(version).Build();

    private static string Run(string expression, XPathVersion version) =>
        Describe(StaticsFor(version), expression, version);

    private static string Describe(XPathStaticContext statics, string expression, XPathVersion version) =>
        ArithmeticFixture.Describe(Evaluate(statics, expression, version));

    private static string Code(string expression, XPathVersion version)
    {
        try
        {
            _ = Evaluate(StaticsFor(version), expression, version);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static XdmSequence Evaluate(XPathStaticContext statics, string expression, XPathVersion version)
    {
        var context = statics
            .ToBuilder()
            .WithVersion(version)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException($"The test expression does not parse: {diagnostic.Code}");
        }

        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            context,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        using var evaluation = new XPathEvaluationContext();
        return (compiled ?? throw new XPathException(diagnostic)).Evaluate(evaluation);
    }

    /// <summary>A host collation under the URI of the built-in one.</summary>
    private sealed class UpperHost() : XPathCollation(Uci)
    {
        public override int Compare(string first, string second) =>
            string.CompareOrdinal(first.ToUpperInvariant(), second.ToUpperInvariant());

        public override bool StartsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) => false;

        public override bool EndsWith(ReadOnlySpan<char> text, ReadOnlySpan<char> value) => false;

        public override bool TryFind(ReadOnlySpan<char> text, ReadOnlySpan<char> value, out int index, out int length)
        {
            index = -1;
            length = 0;
            return false;
        }
    }
}
