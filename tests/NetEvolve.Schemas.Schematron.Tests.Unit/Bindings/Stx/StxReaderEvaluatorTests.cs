namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Stx;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Xml;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Bindings.Stx.Interop;
using NetEvolve.Schemas.Schematron.Seams;

public class StxReaderEvaluatorTests
{
    private static readonly DocumentLocation Location = new("file:///schema.sch", 1, 1);

    private static StxRule Rule(string pattern, string? test = null)
    {
        if (!StxPatternParser.TryParse(pattern, Location, out var p, out var problem))
        {
            throw new System.InvalidOperationException(problem.Message);
        }

        StxExpression? expression = null;
        if (test is not null)
        {
            if (!StxExpressionParser.TryParse(test, Location, out var e, out var problem2))
            {
                throw new System.InvalidOperationException(problem2.Message);
            }
            expression = e;
        }

        return new StxRule(p, expression);
    }

    private static List<string> Run(string xml, params StxRule[] rules)
    {
        using var reader = XmlReader.Create(new StringReader(xml));
        return StxReaderEvaluator
            .Evaluate(reader, rules)
            .Select(h => $"{h.RuleIndex}:{h.Kind}:{h.Name}:{h.TestResult?.ToString() ?? "-"}")
            .ToList();
    }

    [Test]
    public async Task Evaluate_Elements_ReportsMatchesInDocumentOrder()
    {
        var hits = Run("<r><a/><b><a/></b></r>", Rule("a"), Rule("/r/b"));

        await Assert.That(hits).IsEquivalentTo(["0:Element:a:-", "1:Element:b:-", "0:Element:a:-"]);
    }

    [Test]
    public async Task Evaluate_PositionAmongSameKindSiblings_Counts()
    {
        var hits = Run("<r>t<a/>u<a/><a/></r>", Rule("a", "position() = 2"));

        await Assert.That(hits).IsEquivalentTo(["0:Element:a:False", "0:Element:a:True", "0:Element:a:False"]);
    }

    [Test]
    public async Task Evaluate_PositionRestartsPerParent()
    {
        var hits = Run("<r><p><a/></p><p><a/><a/></p></r>", Rule("a", "position() = 1"));

        await Assert.That(hits).IsEquivalentTo(["0:Element:a:True", "0:Element:a:True", "0:Element:a:False"]);
    }

    [Test]
    public async Task Evaluate_AttributesOfElement_AreVisibleToTestAndMatchable()
    {
        var hits = Run(
            "<r xmlns=\"urn:x\" xmlns:p=\"urn:p\" id=\"7\" p:n=\"v\"/>",
            Rule("r", "@id = 7 and @p:n = 'v'"),
            Rule("@id", "position() = 1 and . = '7'"),
            Rule("@p:n", "position() = 2"),
            Rule("@xmlns")
        );

        await Assert.That(hits).IsEquivalentTo(["0:Element:r:True", "1:Attribute:id:True", "2:Attribute:p:n:True"]);
    }

    [Test]
    public async Task Evaluate_TextCdataCommentAndPi_AreMatchedWithTheirValue()
    {
        var hits = Run(
            "<r>x<![CDATA[y]]><!--c--><?t d?>  <e/></r>",
            Rule("text()", ". = 'x'"),
            Rule("cdata()", ". = 'y'"),
            Rule("comment()", ". = 'c'"),
            Rule("processing-instruction(t)", ". = 'd'")
        );

        await Assert
            .That(hits)
            .IsEquivalentTo([
                "0:Text::True",
                "0:Cdata::False", // text() also matches CDATA, but the value is "y"
                "1:Cdata::True",
                "2:Comment::True",
                "3:ProcessingInstruction:t:True",
            ]);
    }

    [Test]
    public async Task Evaluate_ElementValue_IsEmptyAtStartTag()
    {
        var hits = Run("<r>abc</r>", Rule("r", ". = ''"));

        await Assert.That(hits).IsEquivalentTo(["0:Element:r:True"]);
    }

    [Test]
    public async Task Evaluate_ReportsLineAndColumn()
    {
        using var reader = XmlReader.Create(new StringReader("<r>\n  <a x=\"1\"/>\n</r>"));
        var hits = StxReaderEvaluator.Evaluate(reader, [Rule("a"), Rule("@x")]).ToList();

        await Assert.That(hits.Select(h => (h.Line, h.Column))).IsEquivalentTo([(2, 4), (2, 6)]);
    }

    [Test]
    public async Task Evaluate_ReaderWithoutLineInfo_ReportsZero()
    {
        var document = new XmlDocument();
        document.LoadXml("<r><a x=\"1\"/>t</r>");
        using var reader = new XmlNodeReader(document);
        var hits = StxReaderEvaluator.Evaluate(reader, [Rule("a"), Rule("@x"), Rule("text()")]).ToList();

        await Assert.That(hits).Count().IsEqualTo(3);
        await Assert.That(hits.All(h => h.Line == 0 && h.Column == 0)).IsTrue();
    }

    [Test]
    public async Task Evaluate_IsLazy_ReadsOnlyWhatIsConsumed()
    {
        using var reader = XmlReader.Create(new StringReader("<r><a/><b/></r>"));
        var first = StxReaderEvaluator.Evaluate(reader, [Rule("a")]).First();

        await Assert.That(first.Name).IsEqualTo("a");
        await Assert.That(reader.LocalName).IsEqualTo("a");
    }

    [Test]
    public async Task Evaluate_WithNullArguments_Throws()
    {
        using var reader = XmlReader.Create(new StringReader("<r/>"));

        await Assert.That(() => StxReaderEvaluator.Evaluate(null!, [])).Throws<System.ArgumentNullException>();
        await Assert.That(() => StxReaderEvaluator.Evaluate(reader, null!)).Throws<System.ArgumentNullException>();
        await Assert.That(() => new StxRule(null!)).Throws<System.ArgumentNullException>();
    }
}
