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

    private static readonly Dictionary<string, string> Prefixes = new() { ["p"] = "urn:p", ["q"] = "urn:q" };

    private static StxRule Rule(string pattern, string? test = null)
    {
        if (!StxPatternParser.TryParse(pattern, Location, Prefixes, out var p, out var problem))
        {
            throw new System.InvalidOperationException(problem.Message);
        }

        StxExpression? expression = null;
        if (test is not null)
        {
            if (!StxExpressionParser.TryParse(test, Location, Prefixes, out var e, out var problem2))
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

    private static List<string> Paths(string xml, params StxRule[] rules)
    {
        using var reader = XmlReader.Create(new StringReader(xml));
        return StxReaderEvaluator.Evaluate(reader, rules, withPaths: true).Select(h => h.Path).ToList();
    }

    private static string Step(string local, string ns, int position) =>
        $"/*[local-name()='{local}' and namespace-uri()='{ns}'][{position}]";

    [Test]
    public async Task Evaluate_WithAnAttributePredicate_SelectsOnlyTheMatchingElements()
    {
        var hits = Run(
            "<r><a k='1'><b/></a><a k='2'><b/></a><a><b/></a></r>",
            Rule("a[@k='2']"),
            Rule("a[@k]/b"),
            Rule("a[not(@k)]/b")
        );

        await Assert.That(hits).IsEquivalentTo(["1:Element:b:-", "0:Element:a:-", "1:Element:b:-", "2:Element:b:-"]);
    }

    [Test]
    public async Task Evaluate_WithAPrefixedAttributeInAPredicate_ComparesTheNamespaceName()
    {
        var hits = Run("<r><a xmlns:x='urn:p' x:k='1'/><a xmlns:p='urn:other' p:k='1'/></r>", Rule("a[@p:k='1']"));

        await Assert.That(hits).IsEquivalentTo(["0:Element:a:-"]);
    }

    [Test]
    public async Task Evaluate_WithAnAttributePredicateOnAnAttribute_ReadsTheAttributeValue()
    {
        var hits = Run("<r><a k='1' j='x'/><a k='2' j='y'/></r>", Rule("a/@*[.='y']"), Rule("@k[.>1]"));

        await Assert.That(hits).IsEquivalentTo(["0:Attribute:j:-", "1:Attribute:k:-"]);
    }

    [Test]
    public async Task Evaluate_WithAnAncestorPredicate_KeepsTheAttributesOfEachOpenElement()
    {
        var hits = Run(
            "<r t='1'><m t='2'><b/></m><m><b/></m><b/></r>",
            Rule("r[@t='1']//m[@t='2']/b"),
            Rule("r[@t='9']//b")
        );

        await Assert.That(hits).IsEquivalentTo(["0:Element:b:-"]);
    }

    [Test]
    public async Task Evaluate_WithAPredicateAndTest_EvaluatesBoth()
    {
        var hits = Run("<r><a k='1' v='5'/><a v='6'/></r>", Rule("a[@k]", "@v = 5"));

        await Assert.That(hits).IsEquivalentTo(["0:Element:a:True"]);
    }

    [Test]
    public async Task Evaluate_WithAPredicateOnADeepDocument_StaysBoundedByTheNestingDepth()
    {
        var xml = string.Concat(Enumerable.Repeat("<a k='1'>", 200)) + string.Concat(Enumerable.Repeat("</a>", 200));

        var hits = Run(xml, Rule("a[@k='1']/a[@k='1']"));

        await Assert.That(hits.Count).IsEqualTo(199);
    }

    [Test]
    public async Task Evaluate_WithANamespaceBinding_MatchesByNamespaceNotByPrefix()
    {
        _ = StxPatternParser.TryParse("p:a", Location, out var p, out _);
        var rule = new StxRule(new StxPattern(p.Alternatives, new Dictionary<string, string> { ["p"] = "urn:x" }));

        var hits = Run("<r xmlns:q='urn:x' xmlns:p='urn:y'><q:a/><p:a/><a/></r>", rule);

        await Assert.That(hits).IsEquivalentTo(["0:Element:q:a:-"]);
    }

    [Test]
    public async Task Evaluate_WithoutPaths_LeavesThePathEmpty()
    {
        var hits = Run("<r><a/></r>", Rule("a"));
        using var reader = XmlReader.Create(new StringReader("<r><a/></r>"));

        var paths = StxReaderEvaluator.Evaluate(reader, [Rule("a")]).Select(h => h.Path).ToList();

        await Assert.That(hits.Count).IsEqualTo(1);
        await Assert.That(paths).IsEquivalentTo([string.Empty]);
    }

    [Test]
    public async Task Evaluate_ElementPath_CountsSameNameSiblingsPerParentAndNamespace()
    {
        var paths = Paths("<r xmlns:p='urn:p'><a/><p:a/><a/><b><a/></b></r>", Rule("*"));

        var r = Step("r", string.Empty, 1);
        await Assert
            .That(paths)
            .IsEquivalentTo([
                r,
                r + Step("a", string.Empty, 1),
                r + Step("a", "urn:p", 1),
                r + Step("a", string.Empty, 2),
                r + Step("b", string.Empty, 1),
                r + Step("b", string.Empty, 1) + Step("a", string.Empty, 1),
            ]);
    }

    [Test]
    public async Task Evaluate_AttributePath_NamesTheAttributeWithoutPosition()
    {
        var paths = Paths("<r><a x='1' xmlns:q='urn:q' q:y='2'/></r>", Rule("@*"));

        var a = Step("r", string.Empty, 1) + Step("a", string.Empty, 1);
        await Assert
            .That(paths)
            .IsEquivalentTo([
                a + "/@*[local-name()='x' and namespace-uri()='']",
                a + "/@*[local-name()='y' and namespace-uri()='urn:q']",
            ]);
    }

    [Test]
    public async Task Evaluate_TextCommentAndProcessingInstructionPaths_CountTheirSiblings()
    {
        var paths = Paths(
            "<r> <!--c--><?t x?>one<![CDATA[two]]><!--d--><?t y?><?u z?>three</r>",
            Rule("text()"),
            Rule("comment()"),
            Rule("processing-instruction()")
        );

        var r = Step("r", string.Empty, 1);
        await Assert
            .That(paths)
            .IsEquivalentTo([
                r + "/comment()[1]",
                r + "/processing-instruction('t')[1]",
                r + "/text()[2]",
                r + "/text()[2]",
                r + "/comment()[2]",
                r + "/processing-instruction('t')[2]",
                r + "/processing-instruction('u')[1]",
                r + "/text()[3]",
            ]);
    }

    [Test]
    public async Task Evaluate_PathLiteral_UsesTheQuoteThatTheTextDoesNotContain()
    {
        var paths = Paths("<r xmlns='a&apos;b'/>", Rule("*"));

        await Assert.That(paths).IsEquivalentTo(["/*[local-name()='r' and namespace-uri()=\"a'b\"][1]"]);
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
    public async Task Evaluate_AttributeTest_MatchesByNamespaceNotByInstancePrefix()
    {
        // The test names the namespace urn:p through the prefix p; the instance holds it under the prefix z.
        var hits = Run(
            "<r xmlns:z=\"urn:p\" xmlns:p=\"urn:q\"><a z:n=\"v\"/><b p:n=\"v\"/><c n=\"v\"/></r>",
            Rule("a", "@p:n = 'v'"),
            Rule("b", "@p:n = 'v'"),
            Rule("c", "@p:n = 'v'")
        );

        await Assert.That(hits).IsEquivalentTo(["0:Element:a:True", "1:Element:b:False", "2:Element:c:False"]);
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
