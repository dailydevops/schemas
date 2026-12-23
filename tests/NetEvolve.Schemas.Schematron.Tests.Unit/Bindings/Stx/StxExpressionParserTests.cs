namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Stx;

using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Seams;

public class StxExpressionParserTests
{
    private const string Source = "file:///schema.sch";

    private static StxEvaluationContext Context(int position = 3, string value = " Hello  World ") =>
        new(
            position,
            value,
            new Dictionary<string, string>
            {
                ["id"] = "7",
                ["{urn:p}name"] = "ab",
                ["{urn:q}name"] = "cd",
                ["flag"] = "",
            }
        );

    private static readonly Dictionary<string, string> Namespaces = new() { ["p"] = "urn:p", ["q"] = "urn:q" };

    private static StxExpression Parse(string text)
    {
        var parsed = StxExpressionParser.TryParse(
            text,
            new DocumentLocation(Source, 1, 1),
            Namespaces,
            out var expr,
            out var p
        );
        return parsed ? expr : throw new System.InvalidOperationException(p.Message);
    }

    [Test]
    [Arguments("1", 1.0)]
    [Arguments("1.5", 1.5)]
    [Arguments(".5", 0.5)]
    [Arguments("'a'", "a")]
    [Arguments("\"a\"", "a")]
    [Arguments("'it''s'", "it's")]
    [Arguments("(1)", 1.0)]
    [Arguments("-3", -3.0)]
    [Arguments("2 + 3 * 4", 14.0)]
    [Arguments("(2 + 3) * 4", 20.0)]
    [Arguments("10 - 4 - 3", 3.0)]
    [Arguments("7 div 2", 3.5)]
    [Arguments("7 idiv 2", 3.0)]
    [Arguments("7 mod 4", 3.0)]
    [Arguments("position()", 3.0)]
    [Arguments("position() = 3", true)]
    [Arguments("position() != 3", false)]
    [Arguments("position() < 4", true)]
    [Arguments("position() <= 3", true)]
    [Arguments("position() > 3", false)]
    [Arguments("position() >= 3", true)]
    [Arguments("1 = 1 and 2 = 2", true)]
    [Arguments("1 = 2 or 2 = 2", true)]
    [Arguments("1 = 2 or 2 = 3", false)]
    [Arguments("1 = 2 and 2 = 2", false)]
    [Arguments("true() or 1 div 0 = 1", true)]
    [Arguments("false() and 1 = 1", false)]
    [Arguments(".", " Hello  World ")]
    [Arguments("@id", "7")]
    [Arguments("@p:name", "ab")]
    [Arguments("@q:name", "cd")]
    [Arguments("@id = 7", true)]
    [Arguments("@id = '7'", true)]
    [Arguments("@id > 5", true)]
    [Arguments("@id < '10'", false)]
    [Arguments("@missing", null)]
    [Arguments("@missing = 'x'", false)]
    [Arguments("@missing != 'x'", false)]
    [Arguments("'abc' = 'abc'", true)]
    [Arguments("'abc' < 'abd'", true)]
    [Arguments("true() = 'x'", true)]
    [Arguments("true() != 'x'", false)]
    [Arguments("true() = false()", false)]
    [Arguments("true() < 2", true)]
    [Arguments("'x' = 1", false)]
    [Arguments("'x' != 1", true)]
    [Arguments("string(1)", "1")]
    [Arguments("string(1.5)", "1.5")]
    [Arguments("string(true())", "true")]
    [Arguments("string(@missing)", "")]
    [Arguments("string()", " Hello  World ")]
    [Arguments("string(1 div 0)", "INF")]
    [Arguments("string(-1 div 0)", "-INF")]
    [Arguments("string(number('x'))", "NaN")]
    [Arguments("string-length('abc')", 3.0)]
    [Arguments("string-length()", 14.0)]
    [Arguments("concat('a', 'b', 1)", "ab1")]
    [Arguments("contains('abc', 'bc')", true)]
    [Arguments("contains('abc', 'x')", false)]
    [Arguments("starts-with('abc', 'ab')", true)]
    [Arguments("starts-with('abc', 'bc')", false)]
    [Arguments("ends-with('abc', 'bc')", true)]
    [Arguments("ends-with('abc', 'ab')", false)]
    [Arguments("substring-before('a=b', '=')", "a")]
    [Arguments("substring-before('a=b', 'x')", "")]
    [Arguments("substring-after('a=b', '=')", "b")]
    [Arguments("substring-after('a=b', 'x')", "")]
    [Arguments("substring('12345', 2)", "2345")]
    [Arguments("substring('12345', 2, 3)", "234")]
    [Arguments("substring('12345', 0, 3)", "12")]
    [Arguments("substring('12345', 1.5, 2.6)", "234")]
    [Arguments("substring('12345', number('x'))", "")]
    [Arguments("normalize-space()", "Hello World")]
    [Arguments("normalize-space('  a   b ')", "a b")]
    [Arguments("upper-case('aBc')", "ABC")]
    [Arguments("lower-case('aBc')", "abc")]
    [Arguments("not(1 = 2)", true)]
    [Arguments("not('')", true)]
    [Arguments("true()", true)]
    [Arguments("false()", false)]
    [Arguments("boolean(0)", false)]
    [Arguments("boolean(1)", true)]
    [Arguments("boolean(number('x'))", false)]
    [Arguments("boolean('a')", true)]
    [Arguments("boolean(@missing)", false)]
    [Arguments("number('12')", 12.0)]
    [Arguments("number(' 12 ')", 12.0)]
    [Arguments("number(true())", 1.0)]
    [Arguments("number(false())", 0.0)]
    [Arguments("number(@id) + 1", 8.0)]
    [Arguments("number()", double.NaN)]
    [Arguments("string-length('a\U0001D11Eb')", 3.0)]
    [Arguments("string-length('\U0001D11E')", 1.0)]
    [Arguments("string-length('\U0001D11E\U0001D11E')", 2.0)]
    [Arguments("string-length('\uD834')", 1.0)]
    [Arguments("string-length('\uDD1E')", 1.0)]
    [Arguments("string-length('\uDD1E\uD834')", 2.0)]
    [Arguments("string-length('a\uD834b')", 3.0)]
    [Arguments("string-length('')", 0.0)]
    [Arguments("string-length(@missing)", 0.0)]
    [Arguments("substring('a\U0001D11Eb', 2)", "\U0001D11Eb")]
    [Arguments("substring('a\U0001D11Eb', 2, 1)", "\U0001D11E")]
    [Arguments("substring('a\U0001D11Eb', 3)", "b")]
    [Arguments("substring('a\U0001D11Eb', 3, 1)", "b")]
    [Arguments("substring('a\U0001D11Eb', 1, 2)", "a\U0001D11E")]
    [Arguments("substring('a\U0001D11Eb', 1, 3)", "a\U0001D11Eb")]
    [Arguments("substring('a\U0001D11Eb', 4)", "")]
    [Arguments("substring('a\U0001D11Eb', 0, 3)", "a\U0001D11E")]
    [Arguments("substring('a\U0001D11Eb', -1, 4)", "a\U0001D11E")]
    [Arguments("substring('\U0001D11E\U0001D11E\U0001D11E', 2, 1)", "\U0001D11E")]
    [Arguments("substring('a\uD834b', 2, 1)", "\uD834")]
    [Arguments("substring('a\uD834b', 3)", "b")]
    [Arguments("substring('a\uDD1Eb', 2, 1)", "\uDD1E")]
    [Arguments("substring('\uDD1E\uD834', 2)", "\uD834")]
    [Arguments("translate('bar', 'abc', 'ABC')", "BAr")]
    [Arguments("translate('--aaa--', 'abc-', 'ABC')", "AAA")]
    [Arguments("translate('abcabc', 'aa', 'xy')", "xbcxbc")]
    [Arguments("translate('abc', '', 'x')", "abc")]
    [Arguments("translate('abc', 'abc', '')", "")]
    [Arguments("translate(@missing, 'a', 'b')", "")]
    [Arguments("translate('a', @missing, 'b')", "a")]
    [Arguments("translate(1.5, '.', ',')", "1,5")]
    [Arguments("translate('a\U0001D11Eb', '\U0001D11E', 'x')", "axb")]
    [Arguments("translate('abc', 'b', '\U0001D11E')", "a\U0001D11Ec")]
    [Arguments("abs(-3)", 3.0)]
    [Arguments("abs(3.5)", 3.5)]
    [Arguments("abs('-2.5')", 2.5)]
    [Arguments("abs(number('x'))", double.NaN)]
    [Arguments("abs(-1 div 0)", double.PositiveInfinity)]
    [Arguments("abs(@missing)", null)]
    [Arguments("string(1 div abs(0 * -1))", "INF")]
    [Arguments("ceiling(2.1)", 3.0)]
    [Arguments("ceiling(-2.1)", -2.0)]
    [Arguments("ceiling(5)", 5.0)]
    [Arguments("ceiling(number('x'))", double.NaN)]
    [Arguments("ceiling(@missing)", null)]
    [Arguments("string(1 div ceiling(-0.5))", "-INF")]
    [Arguments("floor(2.9)", 2.0)]
    [Arguments("floor(-2.1)", -3.0)]
    [Arguments("floor(5)", 5.0)]
    [Arguments("floor(number('x'))", double.NaN)]
    [Arguments("floor(@missing)", null)]
    [Arguments("round(2.5)", 3.0)]
    [Arguments("round(2.4)", 2.0)]
    [Arguments("round(-2.5)", -2.0)]
    [Arguments("round(-2.6)", -3.0)]
    [Arguments("round(0.5)", 1.0)]
    [Arguments("round(0.49999999999999994)", 0.0)]
    [Arguments("round(4503599627370497)", 4503599627370497.0)]
    [Arguments("round(number('x'))", double.NaN)]
    [Arguments("round(1 div 0)", double.PositiveInfinity)]
    [Arguments("round(-1 div 0)", double.NegativeInfinity)]
    [Arguments("round(@missing)", null)]
    [Arguments("round('3.5')", 4.0)]
    [Arguments("string(1 div round(-0.5))", "-INF")]
    [Arguments("string(1 div round(-0.2))", "-INF")]
    [Arguments("string(1 div round(0.2))", "INF")]
    [Arguments("string(1 div round(-0))", "-INF")]
    [Arguments(" 1 +\n 2 ", 3.0)]
    public async Task Evaluate_OfASupportedExpression_YieldsTheValue(string text, object? expected)
    {
        var value = Parse(text).Evaluate(Context(value: text == "number()" ? "x" : " Hello  World "));

        await Assert.That(value).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1", true)]
    [Arguments("0", false)]
    [Arguments("'a'", true)]
    [Arguments("''", false)]
    [Arguments("@missing", false)]
    [Arguments("@id", true)]
    [Arguments("position() = 3", true)]
    public async Task EvaluateBoolean_OfAnExpression_YieldsTheEffectiveBooleanValue(string text, bool expected) =>
        await Assert.That(Parse(text).EvaluateBoolean(Context())).IsEqualTo(expected);

    [Test]
    [Arguments("last()", "last()", 1, 1)]
    [Arguments("position() = last()", "last()", 1, 14)]
    [Arguments("count(@a)", "not streamable", 1, 1)]
    [Arguments("sum(@a)", "not streamable", 1, 1)]
    [Arguments("document('x')", "not streamable", 1, 1)]
    [Arguments("key('k', 1)", "not streamable", 1, 1)]
    [Arguments("foo(1)", "Unknown function 'foo'", 1, 1)]
    [Arguments("p:foo(1)", "Unknown function 'p:foo'", 1, 1)]
    [Arguments("a", "child step", 1, 1)]
    [Arguments("1 = a", "child step", 1, 5)]
    [Arguments("child::a", "axis", 1, 1)]
    [Arguments("ancestor::a", "axis", 1, 1)]
    [Arguments("..", "parent", 1, 1)]
    [Arguments("/a", "location path", 1, 1)]
    [Arguments("//a", "location path", 1, 1)]
    [Arguments("@a/b", "location path", 1, 3)]
    [Arguments(". /b", "location path", 1, 3)]
    [Arguments("@a[1]", "Predicates", 1, 3)]
    [Arguments("@*", "attribute", 1, 2)]
    [Arguments("@", "attribute", 1, 2)]
    [Arguments("$x", "Variables", 1, 1)]
    [Arguments("", "operand", 1, 1)]
    [Arguments("1 +", "operand", 1, 4)]
    [Arguments("()", "operand", 1, 2)]
    [Arguments("(1", "')'", 1, 3)]
    [Arguments("1 2", "Unexpected '2'", 1, 3)]
    [Arguments("1 eq 1", "Unexpected 'e'", 1, 3)]
    [Arguments("1 ! 2", "Unexpected '!'", 1, 3)]
    [Arguments("'abc", "Unterminated", 1, 5)]
    [Arguments("#", "Unexpected '#'", 1, 1)]
    [Arguments("not()", "argument", 1, 1)]
    [Arguments("not(1, 2)", "argument", 1, 1)]
    [Arguments("concat('a')", "argument", 1, 1)]
    [Arguments("true(1)", "argument", 1, 1)]
    [Arguments("translate('a', 'b')", "argument", 1, 1)]
    [Arguments("translate('a', 'b', 'c', 'd')", "argument", 1, 1)]
    [Arguments("abs()", "argument", 1, 1)]
    [Arguments("abs(1, 2)", "argument", 1, 1)]
    [Arguments("ceiling()", "argument", 1, 1)]
    [Arguments("ceiling(1, 2)", "argument", 1, 1)]
    [Arguments("floor()", "argument", 1, 1)]
    [Arguments("floor(1, 2)", "argument", 1, 1)]
    [Arguments("round()", "argument", 1, 1)]
    [Arguments("round(1, 2)", "argument", 1, 1)]
    [Arguments("1 + round()", "argument", 1, 5)]
    [Arguments("string(1, 2)", "argument", 1, 1)]
    [Arguments("contains('a'", "')' or ','", 1, 13)]
    [Arguments("contains('a' 'b')", "')' or ','", 1, 14)]
    [Arguments("1 +\n  a", "child step", 2, 3)]
    public async Task TryParse_OfAnUnsupportedOrInvalidExpression_ReportsADedicatedError(
        string text,
        string messagePart,
        int line,
        int column
    )
    {
        var parsed = StxExpressionParser.TryParse(
            text,
            new DocumentLocation(Source, 1, 1),
            Namespaces,
            out _,
            out var problem
        );

        await Assert.That(parsed).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(problem.Message).Contains(messagePart);
        await Assert.That(problem.Location.Line).IsEqualTo(line);
        await Assert.That(problem.Location.Column).IsEqualTo(column);
        await Assert.That(problem.Location.Source).IsEqualTo(Source);
    }

    [Test]
    public async Task Context_WithoutValueOrAttributes_IsRejected()
    {
        await Assert
            .That(() => new StxEvaluationContext(1, null!, new Dictionary<string, string>()))
            .Throws<System.ArgumentNullException>();
        await Assert.That(() => new StxEvaluationContext(1, "", null!)).Throws<System.ArgumentNullException>();
        await Assert.That(() => Parse("1").Evaluate(null!)).Throws<System.ArgumentNullException>();
        await Assert
            .That(() =>
                StxExpressionParser.TryParse(null!, new DocumentLocation(Source, 1, 1), Namespaces, out _, out _)
            )
            .Throws<System.ArgumentNullException>();
    }

    [Test]
    public async Task TryParse_OnALaterLine_OffsetsTheColumnOfTheFirstLineOnly()
    {
        _ = StxExpressionParser.TryParse(
            "1 2",
            new DocumentLocation(Source, 10, 20),
            Namespaces,
            out _,
            out var problem
        );

        await Assert.That(problem.Location.Line).IsEqualTo(10);
        await Assert.That(problem.Location.Column).IsEqualTo(22);
    }

    [Test]
    public async Task Attribute_PrefixIsResolvedThroughTheNamespaceDeclarations()
    {
        // The schema binds r to the namespace that the instance holds under p.
        var parsed = StxExpressionParser.TryParse(
            "@r:name",
            new DocumentLocation(Source, 1, 1),
            new Dictionary<string, string> { ["r"] = "urn:p" },
            out var expr,
            out _
        );

        await Assert.That(parsed).IsTrue();
        await Assert.That(expr.Evaluate(Context())).IsEqualTo("ab");
    }

    [Test]
    public async Task Attribute_SamePrefixBoundToAnotherNamespace_DoesNotMatch()
    {
        var parsed = StxExpressionParser.TryParse(
            "@p:name",
            new DocumentLocation(Source, 1, 1),
            new Dictionary<string, string> { ["p"] = "urn:other" },
            out var expr,
            out _
        );

        await Assert.That(parsed).IsTrue();
        await Assert.That(expr.Evaluate(Context())).IsNull();
    }

    [Test]
    public async Task Attribute_UnprefixedName_HasNoNamespace()
    {
        var parsed = StxExpressionParser.TryParse(
            "@name",
            new DocumentLocation(Source, 1, 1),
            Namespaces,
            out var expr,
            out _
        );

        await Assert.That(parsed).IsTrue();
        await Assert.That(expr.Evaluate(Context())).IsNull();
    }

    [Test]
    public async Task Attribute_UndeclaredPrefix_IsAPositionedBuildError()
    {
        var parsed = StxExpressionParser.TryParse(
            "1 = 1 and @z:name",
            new DocumentLocation(Source, 3, 5),
            Namespaces,
            out _,
            out var problem
        );

        await Assert.That(parsed).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(problem.Message).Contains("'z'");
        await Assert.That(problem.Location.Line).IsEqualTo(3);
        await Assert.That(problem.Location.Column).IsEqualTo(5 + 11);
    }

    [Test]
    public async Task Attribute_XmlPrefix_NeedsNoDeclaration()
    {
        var parsed = StxExpressionParser.TryParse(
            "@xml:lang",
            new DocumentLocation(Source, 1, 1),
            new Dictionary<string, string>(),
            out var expr,
            out _
        );
        var context = new StxEvaluationContext(
            1,
            "",
            new Dictionary<string, string> { ["{http://www.w3.org/XML/1998/namespace}lang"] = "de" }
        );

        await Assert.That(parsed).IsTrue();
        await Assert.That(expr.Evaluate(context)).IsEqualTo("de");
    }
}
