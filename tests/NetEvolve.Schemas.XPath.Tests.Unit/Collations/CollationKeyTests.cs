namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations;

using System;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:collation-key</c> (Functions and Operators 3.1, 5.3.3) and <see cref="XPathCollation.TryGetCollationKey"/>: equal strings give equal
/// keys, the key order of the built-in collations follows <see cref="XPathCollation.Compare"/>, a collation without keys is FOCH0004,
/// and an unknown collation is FOCH0002.
/// </summary>
public class CollationKeyTests
{
    private const string Codepoint = "http://www.w3.org/2005/xpath-functions/collation/codepoint";
    private const string Uca = "http://www.w3.org/2013/collation/UCA";
    private const string Html = "http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive";

    [Test]
    [Arguments(Codepoint)]
    [Arguments(Html)]
    public async Task TryGetCollationKey_BuiltInCollation_GivesEqualKeysForEqualStrings(string name)
    {
        var collation = Builtin(name);

        await Assert.That(collation.TryGetCollationKey("abc", out var first)).IsTrue();
        await Assert.That(collation.TryGetCollationKey("abc", out var second)).IsTrue();
        await Assert.That(collation.TryGetCollationKey("abd", out var other)).IsTrue();
        await Assert.That(first.AsSpan().SequenceEqual(second)).IsTrue();
        await Assert.That(first.AsSpan().SequenceEqual(other)).IsFalse();
        await Assert.That(ReferenceEquals(first, second)).IsFalse();
    }

    [Test]
    [Arguments("", "a")]
    [Arguments("a", "b")]
    [Arguments("abc", "abd")]
    [Arguments("ab", "abc")]
    [Arguments("A", "a")]
    [Arguments("%ￜ%", "%\U000186A0%")]
    [Arguments("￿", "\U00010000")]
    [Arguments("\uD800", "𐀀")]
    public async Task TryGetCollationKey_Codepoint_KeyOrderMatchesCompare(string first, string second)
    {
        var collation = Builtin(Codepoint);
        _ = collation.TryGetCollationKey(first, out var left);
        _ = collation.TryGetCollationKey(second, out var right);

        await Assert
            .That(Math.Sign(left.AsSpan().SequenceCompareTo(right)))
            .IsEqualTo(Math.Sign(collation.Compare(first, second)));
        await Assert
            .That(Math.Sign(right.AsSpan().SequenceCompareTo(left)))
            .IsEqualTo(Math.Sign(collation.Compare(second, first)));
    }

    [Test]
    [Arguments("abc", "ABC")]
    [Arguments("abc", "abd")]
    [Arguments("abc123", "ABC 123")]
    [Arguments("a", "B")]
    [Arguments("Z", "a")]
    [Arguments("é", "É")]
    [Arguments("￿", "\U00010000")]
    public async Task TryGetCollationKey_Html_EqualityAndOrderMatchCompare(string first, string second)
    {
        var collation = Builtin(Html);
        _ = collation.TryGetCollationKey(first, out var left);
        _ = collation.TryGetCollationKey(second, out var right);

        await Assert.That(left.AsSpan().SequenceEqual(right)).IsEqualTo(collation.AreEqual(first, second));
        await Assert
            .That(Math.Sign(left.AsSpan().SequenceCompareTo(right)))
            .IsEqualTo(Math.Sign(collation.Compare(first, second)));
    }

    [Test]
    public async Task TryGetCollationKey_NullValue_IsRejectedByTheBuiltInCollations()
    {
        await Assert.That(() => Builtin(Codepoint).TryGetCollationKey(null!, out _)).Throws<ArgumentNullException>();
        await Assert.That(() => Builtin(Html).TryGetCollationKey(null!, out _)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task TryGetCollationKey_HostCollationWithoutAnOverride_HasNoKey()
    {
        var host = new HostCollations.CaseBlind();

        await Assert.That(host.TryGetCollationKey("a", out var key)).IsFalse();
        await Assert.That(key).IsNull();
    }

    [Test]
    [Arguments("collation-key('abc') eq collation-key('abc')", "boolean:True")]
    [Arguments("collation-key('abc') eq collation-key('123')", "boolean:False")]
    [Arguments("collation-key('abc') eq collation-key('ABC')", "boolean:False")]
    [Arguments("collation-key('abc', '" + Codepoint + "') eq collation-key('abc')", "boolean:True")]
    [Arguments("collation-key('abc', default-collation()) eq collation-key('abc')", "boolean:True")]
    [Arguments("collation-key('abc', '" + Html + "') eq collation-key('ABC', '" + Html + "')", "boolean:True")]
    [Arguments("collation-key('abc123', '" + Html + "') eq collation-key('ABC 123', '" + Html + "')", "boolean:False")]
    [Arguments(
        "collation-key('a', '" + Uca + "?strength=primary') eq collation-key('A', '" + Uca + "?strength=primary')",
        "boolean:True"
    )]
    [Arguments("collation-key('a', '" + Uca + "') eq collation-key('A', '" + Uca + "')", "boolean:False")]
    [Arguments(
        "collation-key('e', '" + Uca + "?strength=secondary') eq collation-key('é', '" + Uca + "?strength=secondary')",
        "boolean:False"
    )]
    [Arguments("collation-key('a', '" + Uca + "') instance of xs:base64Binary", "boolean:True")]
    [Arguments("collation-key('abc') instance of xs:base64Binary", "boolean:True")]
    [Arguments("collation-key('abc', '" + Html + "') instance of xs:base64Binary", "boolean:True")]
    [Arguments("collation-key('') instance of xs:base64Binary", "boolean:True")]
    [Arguments("collation-key(xs:anyURI('http://www.w3.org/')) eq collation-key('http://www.w3.org/')", "boolean:True")]
    public async Task Function_ReturnsABase64BinaryThatIsEqualForEqualStrings(string expression, string expected) =>
        await Assert.That(Run(XPathStaticContext.Default, expression)).IsEqualTo(expected);

    [Test]
    public async Task Function_HostCollationWithKeys_UsesTheKeyOfTheHost()
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithCollation(new KeyedCaseBlind()).Build();
        const string uri = HostCollations.CaseBlindUri;

        await Assert
            .That(Run(statics, $"collation-key('abc', '{uri}') eq collation-key('ABC', '{uri}')"))
            .IsEqualTo("boolean:True");
        await Assert
            .That(Run(statics, $"collation-key('abc', '{uri}') eq collation-key('abd', '{uri}')"))
            .IsEqualTo("boolean:False");
    }

    [Test]
    public async Task Function_CollationWithoutKeys_IsFOCH0004()
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithCollation(new HostCollations.CaseBlind()).Build();

        await Assert.That(Code(statics, $"collation-key('a', '{HostCollations.CaseBlindUri}')")).IsEqualTo("FOCH0004");
    }

    [Test]
    public async Task Function_CollationThatAnswersTrueWithoutAKey_IsFOCH0004()
    {
        var statics = XPathStaticContext.Default.ToBuilder().WithCollation(new NullKey()).Build();

        await Assert.That(Code(statics, $"collation-key('a', '{HostCollations.CaseBlindUri}')")).IsEqualTo("FOCH0004");
    }

    [Test]
    public async Task Function_DefaultCollationWithoutKeys_IsFOCH0004()
    {
        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithCollation(new HostCollations.CaseBlind())
            .WithDefaultCollation(HostCollations.CaseBlindUri)
            .Build();

        await Assert.That(Code(statics, "collation-key('a')")).IsEqualTo("FOCH0004");
    }

    [Test]
    [Arguments("collation-key('a', 'http://example.com/collations/unknown')", "FOCH0002")]
    [Arguments("collation-key(123)", "XPTY0004")]
    [Arguments("collation-key(())", "XPTY0004")]
    [Arguments("collation-key('a', ())", "XPTY0004")]
    [Arguments("collation-key('a', 'b', 'c')", "XPST0017")]
    [Arguments("collation-key()", "XPST0017")]
    public async Task Function_Errors_UseTheSpecifiedCodes(string expression, string code) =>
        await Assert.That(Code(XPathStaticContext.Default, expression)).IsEqualTo(code);

    [Test]
    public async Task Function_InXPath20_IsXPST0017(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Code(XPathStaticContext.Default, "collation-key('a')", XPathVersion.V20))
            .IsEqualTo("XPST0017");
    }

    private static XPathCollation Builtin(string name)
    {
        _ = XPathStaticContext.Default.TryGetCollation(name, out var collation);
        return collation!;
    }

    private static string Run(XPathStaticContext statics, string expression) =>
        ArithmeticFixture.Describe(Evaluate(statics, expression, XPathVersion.V31));

    private static string Code(XPathStaticContext statics, string expression, XPathVersion version = XPathVersion.V31)
    {
        try
        {
            _ = Evaluate(statics, expression, version);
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

    /// <summary>A host collation that claims a key and gives none.</summary>
    private sealed class NullKey() : HostCollations.CaseBlind
    {
        public override bool TryGetCollationKey(string value, out byte[]? key)
        {
            key = null;
            return true;
        }
    }

    /// <summary>The case-blind collation of a host that also gives keys: the UTF-8 octets of the upper-cased string.</summary>
    private sealed class KeyedCaseBlind() : HostCollations.CaseBlind
    {
        public override bool TryGetCollationKey(string value, out byte[]? key)
        {
            key = System.Text.Encoding.UTF8.GetBytes(value.ToUpperInvariant());
            return true;
        }
    }
}
