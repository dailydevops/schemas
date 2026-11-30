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
/// A host collation registered on the static context (#752): every function that takes a collation argument resolves it through the
/// registry of the compiled expression, with the static base URI, and an unknown collation stays FOCH0002.
/// </summary>
public class CollationWiringTests
{
    private const string Uri = HostCollations.CaseBlindUri;
    private const string CodepointUri = "http://www.w3.org/2005/xpath-functions/collation/codepoint";

    private static readonly Uri BaseUri = new("http://example.com/collations/doc.xml");

    [Test]
    [Arguments("contains('Hello', 'ELL', '{0}')", "boolean:True")]
    [Arguments("contains('Hello', 'ELX', '{0}')", "boolean:False")]
    [Arguments("starts-with('Hello', 'HE', '{0}')", "boolean:True")]
    [Arguments("ends-with('Hello', 'LO', '{0}')", "boolean:True")]
    [Arguments("ends-with('Hello', 'LX', '{0}')", "boolean:False")]
    [Arguments("substring-before('abCDef', 'cd', '{0}')", "string:ab")]
    [Arguments("substring-after('abCDef', 'cd', '{0}')", "string:ef")]
    [Arguments("compare('a', 'A', '{0}')", "integer:0")]
    [Arguments("index-of(('a', 'B', 'b', 'c'), 'b', '{0}')", "integer:2, integer:3")]
    [Arguments("distinct-values(('a', 'A', 'b', 'B', 'c'), '{0}')", "string:a, string:b, string:c")]
    [Arguments("deep-equal(('a', 'b'), ('A', 'B'), '{0}')", "boolean:True")]
    [Arguments("deep-equal(('a', 'b'), ('A', 'C'), '{0}')", "boolean:False")]
    [Arguments("max(('b', 'A', 'C'), '{0}')", "string:C")]
    [Arguments("min(('b', 'a', 'C'), '{0}')", "string:a")]
    [Arguments("contains-token('x Foo y', 'foo', '{0}')", "boolean:True")]
    [Arguments("array:flatten(array:sort(['b', 'C', 'a'], '{0}'))", "string:a, string:b, string:C")]
    public async Task HostCollation_IsUsedByEveryFunctionThatTakesOne(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(Host(), string.Format(null, expression, Uri))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("contains('Hello', 'ell', '{0}')")]
    [Arguments("starts-with('Hello', 'he', '{0}')")]
    [Arguments("ends-with('Hello', 'LO', '{0}')")]
    [Arguments("substring-before('abc', 'b', '{0}')")]
    [Arguments("substring-after('abc', 'b', '{0}')")]
    [Arguments("compare('a', 'A', '{0}')")]
    [Arguments("index-of(('a'), 'a', '{0}')")]
    [Arguments("distinct-values(('a', 'A'), '{0}')")]
    [Arguments("deep-equal(('a'), ('a'), '{0}')")]
    [Arguments("max(('a', 'b'), '{0}')")]
    [Arguments("min(('a', 'b'), '{0}')")]
    [Arguments("contains-token('a', 'a', '{0}')")]
    [Arguments("array:sort(['a'], '{0}')")]
    public async Task UnknownCollation_IsFOCH0002_AlsoWhenTheHostCollationIsNotRegistered(string expression)
    {
        const string unknown = "http://example.com/collations/unknown";

        await Assert.That(Code(Host(), string.Format(null, expression, unknown))).IsEqualTo("FOCH0002");
        await Assert.That(Code(XPathStaticContext.Default, string.Format(null, expression, Uri))).IsEqualTo("FOCH0002");
    }

    [Test]
    [Arguments("contains('Hello', 'ELL', 'case-blind')", "boolean:True")]
    [Arguments("max(('b', 'A', 'C'), '../collations/case-blind')", "string:C")]
    [Arguments("array:flatten(array:sort(['b', 'C', 'a'], 'case-blind'))", "string:a, string:b, string:C")]
    public async Task RelativeCollation_IsResolvedAgainstTheStaticBaseUri(string expression, string expected)
    {
        await Assert.That(Run(Host().WithBaseUri(BaseUri), expression)).IsEqualTo(expected);
        await Assert.That(Code(Host(), expression)).IsEqualTo("FOCH0002");
    }

    [Test]
    public async Task CodepointUri_StillWorksWithAHostCollationRegistered()
    {
        await Assert.That(Run(Host(), $"compare('a', 'A', '{CodepointUri}')")).IsEqualTo("integer:1");
        await Assert.That(Run(Host(), $"contains('Hello', 'ell', '{CodepointUri}')")).IsEqualTo("boolean:True");
    }

    [Test]
    public async Task CollationFreeCalls_KeepTheCodepointCollation()
    {
        await Assert.That(Run(Host(), "contains('Hello', 'ELL')")).IsEqualTo("boolean:False");
        await Assert.That(Run(Host(), "max(('b', 'A', 'C'))")).IsEqualTo("string:b");
        await Assert.That(Run(Host(), "distinct-values(('a', 'A'))")).IsEqualTo("string:a, string:A");
    }

    [Test]
    public async Task DistinctValues_WithAHashOverride_UsesTheHashAndKeepsTheFirstOfEqualValues()
    {
        var collation = new HostCollations.HashedCaseBlind();
        var statics = XPathStaticContext.Default.ToBuilder().WithCollation(collation);

        var shown = Run(statics, $"distinct-values(('a', 'A', 'b', 'B', 'a'), '{collation.Uri}')");

        await Assert.That(shown).IsEqualTo("string:a, string:b");
        await Assert.That(collation.HashCalls).IsGreaterThan(0);
    }

    [Test]
    public async Task GetHashCode_Default_IsAConstantAndTheCodepointCollationHashesOrdinally()
    {
        var host = new HostCollations.CaseBlind();
        _ = XPathStaticContext.Default.TryGetCollation(CodepointUri, out var codepoint);

        await Assert.That(host.GetHashCode("a")).IsEqualTo(host.GetHashCode("zzz"));
        await Assert.That(codepoint!.GetHashCode("abc")).IsEqualTo(StringComparer.Ordinal.GetHashCode("abc"));
    }

    [Test]
    public async Task TryGetCollation_FindsTheCodepointAndTheHostCollation_AndResolvesRelativeUris()
    {
        var statics = Host().WithBaseUri(BaseUri).Build();

        await Assert.That(statics.TryGetCollation(Uri, out var host)).IsTrue();
        await Assert.That(host!.Uri).IsEqualTo(Uri);
        await Assert.That(statics.TryGetCollation("case-blind", out _)).IsTrue();
        await Assert.That(statics.TryGetCollation("other", out _)).IsFalse();
        await Assert.That(XPathStaticContext.Default.TryGetCollation(Uri, out _)).IsFalse();
        await Assert.That(XPathStaticContext.Default.TryGetCollation(CodepointUri, out _)).IsTrue();
    }

    [Test]
    public async Task WithCollation_NullIsRejected_AndALaterCollationOfTheSameUriWins()
    {
        await Assert
            .That(() => XPathStaticContext.Default.ToBuilder().WithCollation(null!))
            .Throws<ArgumentNullException>();

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithCollation(new HostCollations.CaseBlind())
            .WithCollation(new HostCollations.FixedMagnitude(Uri, 7))
            .Build();

        await Assert.That(statics.TryGetCollation(Uri, out var found)).IsTrue();
        await Assert.That(found!.Compare("a", "b")).IsEqualTo(7);
    }

    [Test]
    public async Task ToBuilder_KeepsTheHostCollations() =>
        await Assert.That(Host().Build().ToBuilder().Build().TryGetCollation(Uri, out _)).IsTrue();

    private static XPathStaticContext.Builder Host() =>
        XPathStaticContext.Default.ToBuilder().WithCollation(new HostCollations.CaseBlind());

    private static string Run(XPathStaticContext.Builder statics, string expression) =>
        ArithmeticFixture.Describe(Evaluate(statics.Build(), expression));

    private static string Code(XPathStaticContext.Builder statics, string expression) =>
        Code(statics.Build(), expression);

    private static string Code(XPathStaticContext statics, string expression)
    {
        try
        {
            _ = Evaluate(statics, expression);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.QName.LocalName;
        }
    }

    private static XdmSequence Evaluate(XPathStaticContext statics, string expression)
    {
        var context = statics
            .ToBuilder()
            .WithVersion(XPathVersion.V31)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("array", "http://www.w3.org/2005/xpath-functions/array")
            .Build();
        if (!XPathParser.TryParse(expression.AsSpan(), XPathVersion.V31, out var syntax, out var diagnostic))
        {
            throw new InvalidOperationException("The test expression does not parse: " + diagnostic.Code);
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
}
