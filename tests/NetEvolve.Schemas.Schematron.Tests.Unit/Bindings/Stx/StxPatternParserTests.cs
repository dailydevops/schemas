namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Stx;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Seams;

public class StxPatternParserTests
{
    private const string Source = "file:///schema.sch";

    private static string Describe(StxPattern pattern) =>
        string.Join(
            "|",
            pattern.Alternatives.Select(p =>
                (p.IsAbsolute ? "ABS " : "")
                + string.Join(
                    " ",
                    p.Steps.Select(s =>
                        (s.AfterDescendantSeparator ? "//" : "/")
                        + (s.IsAttribute ? "@" : "")
                        + s.Test.Kind
                        + (s.Test.Prefix is null ? "" : $"[{s.Test.Prefix}]")
                        + (s.Test.LocalName is null ? "" : $"[{s.Test.LocalName}]")
                        + (s.Predicate is null ? "" : "[?]")
                    )
                )
            )
        );

    [Test]
    [Arguments("a", "/Name[a]")]
    [Arguments("p:a", "/Name[p][a]")]
    [Arguments("*", "/AnyName")]
    [Arguments("p:*", "/AnyLocalName[p]")]
    [Arguments("*:a", "/AnyPrefix[a]")]
    [Arguments("@a", "/@Name[a]")]
    [Arguments("@*", "/@AnyName")]
    [Arguments("a/b", "/Name[a] /Name[b]")]
    [Arguments("a//b", "/Name[a] //Name[b]")]
    [Arguments("/", "ABS ")]
    [Arguments("/a", "ABS /Name[a]")]
    [Arguments("//a", "ABS //Name[a]")]
    [Arguments("/a/@b", "ABS /Name[a] /@Name[b]")]
    [Arguments("a | b", "/Name[a]|/Name[b]")]
    [Arguments("/ | a//b", "ABS |/Name[a] //Name[b]")]
    [Arguments(" a / b ", "/Name[a] /Name[b]")]
    [Arguments("node()", "/Node")]
    [Arguments("text()", "/Text")]
    [Arguments("cdata()", "/Cdata")]
    [Arguments("comment()", "/Comment")]
    [Arguments("processing-instruction()", "/ProcessingInstruction")]
    [Arguments("processing-instruction(t)", "/ProcessingInstruction[t]")]
    [Arguments("processing-instruction('t')", "/ProcessingInstruction[t]")]
    [Arguments("a/text()", "/Name[a] /Text")]
    [Arguments("a-b.c_d", "/Name[a-b.c_d]")]
    [Arguments("a[@b]", "/Name[a][?]")]
    [Arguments("a[@b='x']/c", "/Name[a][?] /Name[c]")]
    [Arguments("a/c[ @b = 'x' and @d ]", "/Name[a] /Name[c][?]")]
    [Arguments("@b[.='x']", "/@Name[b][?]")]
    [Arguments("a[@b='x]']//c[@d]", "/Name[a][?] //Name[c][?]")]
    [Arguments("a[@b] | c[not(@d)]", "/Name[a][?]|/Name[c][?]")]
    [Arguments("/a[@b]/@c", "ABS /Name[a][?] /@Name[c]")]
    public async Task TryParse_OfAValidPattern_BuildsTheTree(string text, string expected)
    {
        var parsed = StxPatternParser.TryParse(text, new DocumentLocation(Source, 1, 1), out var pattern, out _);

        await Assert.That(parsed).IsTrue();
        await Assert.That(Describe(pattern)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("a[1]", "positional", 1, 3)]
    [Arguments("a[position()=1]", "position()", 1, 3)]
    [Arguments("a[@b][@c]", "one predicate", 1, 6)]
    [Arguments("a[@b] [@c]", "one predicate", 1, 7)]
    [Arguments("a[b]/c", "not streamable", 1, 3)]
    [Arguments("a[parent::b]", "not streamable", 1, 3)]
    [Arguments("a[ancestor::b]", "not streamable", 1, 3)]
    [Arguments("a[@b", "Unterminated predicate", 1, 3)]
    [Arguments("a[@b='x]", "Unterminated predicate", 1, 3)]
    [Arguments("a[]", "empty", 1, 3)]
    [Arguments("a[ ]", "empty", 1, 3)]
    [Arguments("a[.='x']", "context item", 1, 3)]
    [Arguments("a[@b=]", "operand", 1, 6)]
    [Arguments("a[@b]x", "Unexpected", 1, 6)]
    [Arguments("\nb[@a=@]", "attribute step", 2, 7)]
    [Arguments("parent::a", "reverse axis", 1, 1)]
    [Arguments("a/ancestor::b", "reverse axis", 1, 3)]
    [Arguments("ancestor-or-self::a", "reverse axis", 1, 1)]
    [Arguments("preceding-sibling::a", "reverse axis", 1, 1)]
    [Arguments("preceding::a", "reverse axis", 1, 1)]
    [Arguments("child::a", "Unknown axis", 1, 1)]
    [Arguments("foo::a", "Unknown axis", 1, 1)]
    [Arguments("attribute::a", "Unknown axis", 1, 1)]
    [Arguments("", "empty", 1, 1)]
    [Arguments("   ", "empty", 1, 4)]
    [Arguments("a |", "expected a step", 1, 4)]
    [Arguments("| a", "expected a step", 1, 1)]
    [Arguments("a/", "expected a step", 1, 3)]
    [Arguments("a///b", "expected a step", 1, 4)]
    [Arguments("a b", "Unexpected", 1, 3)]
    [Arguments("@", "expected a name", 1, 2)]
    [Arguments("@text()", "attribute", 1, 2)]
    [Arguments("a/..", "expected a step", 1, 3)]
    [Arguments("1a", "expected a step", 1, 1)]
    [Arguments("p:", "Expected a name", 1, 3)]
    [Arguments("text(a)", "text()", 1, 6)]
    [Arguments("processing-instruction(", "Unterminated", 1, 24)]
    [Arguments("processing-instruction('t", "Unterminated", 1, 26)]
    [Arguments("a |\n  b c", "Unexpected", 2, 5)]
    public async Task TryParse_OfAnInvalidPattern_ReportsTheProblemInsideTheText(
        string text,
        string messagePart,
        int line,
        int column
    )
    {
        var parsed = StxPatternParser.TryParse(text, new DocumentLocation(Source, 1, 1), out _, out var problem);

        await Assert.That(parsed).IsFalse();
        await Assert.That(problem.Code).IsEqualTo(SchematronDiagnosticCodes.ExpressionInvalid);
        await Assert.That(problem.Message).Contains(messagePart);
        await Assert.That(problem.Location.Line).IsEqualTo(line);
        await Assert.That(problem.Location.Column).IsEqualTo(column);
        await Assert.That(problem.Location.Source).IsEqualTo(Source);
    }

    [Test]
    public async Task TryParse_OfAPredicateOnALaterLine_PositionsTheProblemInsideTheExpression()
    {
        _ = StxPatternParser.TryParse("a/\n  b[@c=]", new DocumentLocation(Source, 5, 9), out _, out var problem);

        await Assert.That(problem.Location.Line).IsEqualTo(6);
        await Assert.That(problem.Location.Column).IsEqualTo(8);
    }

    [Test]
    public async Task TryParse_OnALaterLine_OffsetsTheColumnOfTheFirstLineOnly()
    {
        _ = StxPatternParser.TryParse("a/x y", new DocumentLocation(Source, 10, 20), out _, out var problem);
        await Assert.That(problem.Location.Line).IsEqualTo(10);
        await Assert.That(problem.Location.Column).IsEqualTo(20 + 4);

        _ = StxPatternParser.TryParse("a\n b c", new DocumentLocation(Source, 10, 20), out _, out problem);
        await Assert.That(problem.Location.Line).IsEqualTo(11);
        await Assert.That(problem.Location.Column).IsEqualTo(2);
    }
}
