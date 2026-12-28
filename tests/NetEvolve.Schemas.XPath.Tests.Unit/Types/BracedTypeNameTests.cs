namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Casting.Core;
using NetEvolve.Schemas.XPath.Types;
using static TypeFixture;

/// <summary><c>Q{uri}local</c> type names resolve like the prefixed form of the same expanded name.</summary>
public class BracedTypeNameTests
{
    private const string X = "Q{" + Xs + "}";

    private static SequenceType Parse(string type)
    {
        var text = $"() instance of {type}";
        _ = XPathParser.TryParse(text.AsSpan(), XPathVersion.V31, out var syntax, out _);
        return ((InstanceOfExpression)syntax!).Type;
    }

    private static string Run(string expression, XPathVersion version)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out _);
        var statics = Statics.ToBuilder().WithVersion(version).Build();
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                statics,
                CastFixture.Registry(),
                out var compiled,
                out var diagnostic
            )
        )
        {
            return diagnostic.Code;
        }

        try
        {
            using var context = new XPathEvaluationContext();
            var result = compiled!.Evaluate(context);
            return result.Count == 1 && result[0].TryGetBoolean(out var boolean)
                ? (boolean ? "true" : "false")
                : $"count:{result.Count}";
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.Code;
        }
    }

    [Test]
    [MatrixDataSource]
    public async Task BracedName_ResolvesLikeThePrefixedName(
        [Matrix(XPathVersion.V30, XPathVersion.V31, XPathVersion.V40)] XPathVersion version
    )
    {
        await Assert.That(Run($"1 instance of {X}integer", version)).IsEqualTo("true");
        await Assert.That(Run($"'a' instance of {X}integer", version)).IsEqualTo("false");
        await Assert.That(Run($"1 treat as {X}integer", version)).IsEqualTo("count:1");
        await Assert.That(Run($"'a' cast as {X}string", version)).IsEqualTo("count:1");
        await Assert.That(Run($"'1' castable as {X}integer", version)).IsEqualTo("true");
        await Assert.That(Run($"'a' castable as {X}integer", version)).IsEqualTo("false");
        await Assert.That(Run($"1 instance of element(a, {X}string?)", version)).IsEqualTo("false");
        await Assert.That(Run($"1 instance of attribute(a, {X}string)", version)).IsEqualTo("false");
    }

    [Test]
    [Arguments("1 instance of Q{urn:x}integer")]
    [Arguments("1 instance of Q{}integer")]
    [Arguments("'a' cast as Q{urn:x}string")]
    public async Task BracedName_OfAnotherNamespace_IsUnknown(string expression) =>
        await Assert.That(Run(expression, XPathVersion.V31)).IsEqualTo("XPST0051");

    [Test]
    public async Task ElementTest_WithBracedTypeName_MatchesTheNode()
    {
        var statics = Statics.ToBuilder().WithVersion(XPathVersion.V31).Build();

        await Assert
            .That(SequenceTypeMatcher.Create(Parse($"element(*, {X}anyType)"), statics).Matches(Seq(Node("a"))))
            .IsTrue();
        await Assert
            .That(SequenceTypeMatcher.Create(Parse($"element(*, {X}string)"), statics).Matches(Seq(Node("a"))))
            .IsFalse();
    }

    [Test]
    public async Task FunctionSubtype_DistinguishesBracedElementNames()
    {
        var statics = Statics.ToBuilder().WithVersion(XPathVersion.V31).Build();
        var first = SequenceTypeInfo.Bind(Parse("element(Q{urn:a}e)"), statics);
        var second = SequenceTypeInfo.Bind(Parse("element(Q{urn:b}e)"), statics);

        await Assert.That(first.IsSubtypeOf(second)).IsFalse();
    }

    [Test]
    public async Task FunctionSubtype_EquatesBracedAndPrefixedNames()
    {
        var statics = Statics.ToBuilder().WithVersion(XPathVersion.V31).Build();
        var braced = SequenceTypeInfo.Bind(Parse($"element(*, {X}string)"), statics);
        var prefixed = SequenceTypeInfo.Bind(Parse("element(*, xs:string)"), statics);
        var wildcard = SequenceTypeInfo.Bind(Parse("element()"), statics);

        await Assert.That(prefixed.IsSubtypeOf(wildcard)).IsTrue();
        await Assert.That(braced.IsSubtypeOf(wildcard)).IsTrue();
    }
}
