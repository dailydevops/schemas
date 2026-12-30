namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Maps;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Unit.Functions.HigherOrder.HigherOrderFixture;

/// <summary>The options parameter and the XPath 4.0 rules of <c>fn:deep-equal</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407; #3352).</summary>
public class DeepEqualOptionsTests
{
    [Test]
    [Arguments("deep-equal(1, 1, ())", "boolean:True")]
    [Arguments(
        "deep-equal('a', 'A', 'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive')",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal('a', 'A', map{'collation':'http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive'})",
        "boolean:True"
    )]
    [Arguments("deep-equal(1, 2, map{QName('urn:x', 'a'): true()})", "boolean:False")]
    [Arguments("deep-equal((1, 2), (2, 1), map{'ordered': false()})", "boolean:True")]
    [Arguments("deep-equal((1, 1, 2), (1, 2, 3), map{'ordered': false()})", "boolean:False")]
    [Arguments("deep-equal((1, 1, 2, 3), (1, 2, 3, 3), map{'ordered': false()})", "boolean:False")]
    [Arguments("deep-equal((1, 2, 1, 3), (3, 1, 2, 1), map{'ordered': false()})", "boolean:True")]
    [Arguments("deep-equal(1.01, xs:double(1.01))", "boolean:False")]
    [Arguments("deep-equal(xs:hexBinary(''), xs:base64Binary(''))", "boolean:True")]
    [Arguments("deep-equal(xs:time('12:00:00+01:00'), xs:time('11:00:00Z'))", "boolean:True")]
    [Arguments(
        "deep-equal(xs:time('12:00:00+01:00'), xs:time('11:00:00Z'), map{'timezones': true()})",
        "boolean:False"
    )]
    [Arguments("deep-equal(1e3, xs:float(1e3), map{'type-annotations': true()})", "boolean:False")]
    [Arguments(
        "deep-equal(QName('urn:x', 'a:l'), QName('urn:x', 'b:l'), map{'namespace-prefixes': true()})",
        "boolean:False"
    )]
    [Arguments("deep-equal(' a  b ', 'a b', map{'whitespace': 'normalize'})", "boolean:True")]
    [Arguments(
        "deep-equal(codepoints-to-string(197), codepoints-to-string((65, 778)), map{'normalization-form': 'NFC'})",
        "boolean:True"
    )]
    [Arguments("deep-equal(map{'a':1,'b':2}, map{'b':2,'a':1})", "boolean:True")]
    [Arguments("deep-equal(map{'a':1,'b':2}, map{'b':2,'a':1}, map{'map-order': true()})", "boolean:False")]
    [Arguments("deep-equal(map{'a':1,'z':()}, map{'a':1}, map{'ignore-empty-entries': true()})", "boolean:True")]
    [Arguments(
        "deep-equal(1 to 3, 11 to 13, map{'items-equal': fn($x, $y) { $x mod 10 = $y mod 10 }})",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal([1], [2], map{'items-equal': fn($x, $y) { if ($x instance of xs:integer) { true() } }})",
        "boolean:True"
    )]
    [Arguments("deep-equal(1, 1, map{'items-equal': true#0})", "boolean:True")]
    [Arguments("deep-equal(parse-xml('<a>x<!--c-->y</a>'), parse-xml('<a>xy</a>'))", "boolean:True")]
    [Arguments(
        "deep-equal(parse-xml('<a><!--c--></a>'), parse-xml('<a><!--d--></a>'), map{'comments': true()})",
        "boolean:False"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a><?p?></a>'), parse-xml('<a/>'), map{'processing-instructions': true()})",
        "boolean:False"
    )]
    [Arguments("deep-equal(parse-xml('<a> <b/> </a>'), parse-xml('<a><b/></a>'))", "boolean:False")]
    [Arguments(
        "deep-equal(parse-xml('<a> <b/> </a>'), parse-xml('<a><b/></a>'), map{'whitespace': 'strip'})",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a xml:space=\"preserve\"> </a>'), parse-xml('<a xml:space=\"preserve\"/>'), map{'whitespace': 'strip'})",
        "boolean:False"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a><b/><c/></a>'), parse-xml('<a><c/><b/></a>'), map{'unordered-elements': QName('', 'a')})",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a><b/><c/><b/></a>'), parse-xml('<a><c/><b/><c/></a>'), map{'unordered-elements': QName('', 'a')})",
        "boolean:False"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a xmlns:p=\"urn:p\"/>'), parse-xml('<a/>'), map{'in-scope-namespaces': true()})",
        "boolean:False"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a xml:base=\"urn:one\"/>')/*, parse-xml('<a xml:base=\"urn:one\"/>')/*, map{'base-uri': true()})",
        "boolean:True"
    )]
    [Arguments("deep-equal((1, 2), 1)", "boolean:False")]
    [Arguments("deep-equal(parse-xml('<a/>'), 1)", "boolean:False")]
    [Arguments("deep-equal(map{1: 2}, map{})", "boolean:False")]
    [Arguments("deep-equal('1', 1)", "boolean:False")]
    [Arguments("deep-equal(1, 1, map{'namespace-prefixes': true(), 'timezones': true()})", "boolean:True")]
    [Arguments(
        "deep-equal(xs:date('9999999999-01-01Z'), xs:date('9999999999-01-01Z'), map{'timezones': true()})",
        "boolean:True"
    )]
    [Arguments("deep-equal('a', 'a', map{'collation': (), 'debug': true(), 'normalization-form': ''})", "boolean:True")]
    [Arguments(
        "deep-equal(parse-xml('<a/>'), parse-xml('<a/>'), map{'items-equal': fn($x, $y) { false() }})",
        "boolean:False"
    )]
    [Arguments("deep-equal(parse-xml('<a>x</a>'), parse-xml('<a><b/></a>'))", "boolean:False")]
    [Arguments(
        "deep-equal(parse-xml('<a xml:base=\"urn:one\"/>')/a, parse-xml('<a xml:base=\"urn:two\"/>')/a, map{'base-uri': true()})",
        "boolean:False"
    )]
    [Arguments("deep-equal(parse-xml('<a>x</a>')/a/text(), parse-xml('<b>x</b>')/b/text())", "boolean:True")]
    [Arguments(
        "deep-equal(parse-xml('<a><?p x?></a>')//processing-instruction(), parse-xml('<b><?p x?></b>')//processing-instruction())",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a xmlns:p=\"urn:p\"/>')/a/namespace::p, parse-xml('<b xmlns:p=\"urn:p\"/>')/b/namespace::p)",
        "boolean:True"
    )]
    [Arguments("deep-equal(parse-xml('<a x=\"1\"/>')/a/@x, parse-xml('<a y=\"1\"/>')/a/@y)", "boolean:False")]
    [Arguments("deep-equal(parse-xml('<a x=\"1\" y=\"2\"/>'), parse-xml('<a y=\"2\" x=\"1\"/>'))", "boolean:True")]
    [Arguments("deep-equal(parse-xml('<a x=\"1\"/>'), parse-xml('<a x=\"2\"/>'))", "boolean:False")]
    [Arguments(
        "deep-equal(parse-xml('<p:a xmlns:p=\"urn:p\"/>'), parse-xml('<q:a xmlns:q=\"urn:p\"/>'), map{'namespace-prefixes': true()})",
        "boolean:False"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a xmlns:p=\"urn:p\"/>'), parse-xml('<a xmlns:p=\"urn:p\"/>'), map{'in-scope-namespaces': true()})",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a xmlns:p=\"urn:p\"/>'), parse-xml('<a xmlns:p=\"urn:q\"/>'), map{'in-scope-namespaces': true()})",
        "boolean:False"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a><b/></a>'), parse-xml('<a><b/></a>'), map{'unordered-elements': QName('', 'a'), 'items-equal': fn($x, $y) { if ($x/self::b) { true() } }})",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a><b><c/></b></a>'), parse-xml('<a><b><c/></b></a>'), map{'unordered-elements': QName('', 'a')})",
        "boolean:True"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a><b><c/></b></a>'), parse-xml('<a><b><d/></b></a>'), map{'unordered-elements': QName('', 'a')})",
        "boolean:False"
    )]
    [Arguments(
        "deep-equal(parse-xml('<a id=\"1\"/>'), parse-xml('<a id=\"1\"/>'), map{'id-property': true(), 'idrefs-property': true(), 'nilled-property': true()})",
        "boolean:True"
    )]
    public async Task Options_ControlTheComparison(
        string expression,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("deep-equal(1, 2, map{'bifurcation': true()})", "XPTY0004")]
    [Arguments("deep-equal(1, 2, map{QName('', 'comments2'): true()})", "XPTY0004")]
    [Arguments("deep-equal(1, 2, map{'comments': 23})", "XPTY0004")]
    [Arguments("deep-equal(1, 2, map{'whitespace': 'x'})", "XPTY0004")]
    [Arguments("deep-equal(1, 2, map{'unordered-elements': 'a'})", "XPTY0004")]
    [Arguments("deep-equal(1, 2, 3)", "XPTY0004")]
    [Arguments("deep-equal(1, 2, map{'normalization-form': 'KFC'})", "FOJS0005")]
    [Arguments("deep-equal(1, 2, 'urn:no-such-collation')", "FOCH0002")]
    public async Task InvalidOptions_RaiseAnError(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Code(expression)).IsEqualTo(code);
    }

    [Test]
    [Arguments("deep-equal(1.01, xs:float(1.01))", "boolean:True")]
    [Arguments("deep-equal(parse-xml('<a>x<!--c-->y</a>'), parse-xml('<a>xy</a>'))", "boolean:False")]
    public async Task XPath31_KeepsItsRules(string expression, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression, XPathVersion.V31)).IsEqualTo(expected);
    }

    [Test]
    // The annotations: "k" is of type xs:ID, "n" is nilled, "v" and "w" have the typed value of their text, "i" an xs:IDREF one.
    [Arguments("<v>1</v>", "<v>01</v>", "", "boolean:True")]
    [Arguments("<v>1</v>", "<v>01</v>", "'typed-values': false()", "boolean:False")]
    [Arguments("<v>1</v>", "<u>1</u>", "", "boolean:False")]
    [Arguments("<a><v>1</v></a>", "<a><v><b/>1</v></a>", "", "boolean:False")]
    [Arguments("<a><v>1</v></a>", "<a><v><b/>1</v></a>", "'type-variety': false()", "boolean:False")]
    [Arguments("<v>1</v>", "<v><!--c-->1</v>", "'type-variety': false()", "boolean:True")]
    [Arguments("<a w='1'/>", "<a w='01'/>", "", "boolean:True")]
    [Arguments("<a w='1'/>", "<a w='01'/>", "'typed-values': false()", "boolean:False")]
    [Arguments("<a><n/></a>", "<a><n/></a>", "'nilled-property': true()", "boolean:True")]
    [Arguments(
        "<a><k>x</k></a>",
        "<a><k>x</k></a>",
        "'id-property': true(), 'idrefs-property': true()",
        "boolean:True"
    )]
    [Arguments("<i>x</i>", "<i>x</i>", "'id-property': true(), 'idrefs-property': true()", "boolean:True")]
    [Arguments("<v>1</v>", "<v>1</v>", "'idrefs-property': true()", "boolean:True")]
    [Arguments("<e/>", "<e/>", "'idrefs-property': true()", "boolean:True")]
    public async Task SchemaTypedNodes_CompareByTheirAnnotations(
        string first,
        string second,
        string options,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var expression = $"deep-equal(parse-xml(\"{first}\"), parse-xml(\"{second}\"), map{{{options}}})";
        var compiled = MapFixture.TryCompile(expression, out _, XPathVersion.V40);
        using var context = new XPathEvaluationContext();
        context.Annotations = new SchemaAnnotations();

        await Assert.That(ArithmeticFixture.Describe(compiled!.Evaluate(context))).IsEqualTo(expected);
    }

    private sealed class SchemaAnnotations : IXdmTypeAnnotationSource
    {
        public XdmTypeId GetTypeAnnotation(in XPathNode node) =>
            Local(in node) switch
            {
                "k" => XdmTypes.Get("ID"),
                _ => node.TypeAnnotation,
            };

        public bool TryGetTypedValue(in XPathNode node, out XdmItem typedValue)
        {
            typedValue = default;
            return false;
        }

        public bool TryGetTypedValues(in XPathNode node, out XdmSequence values)
        {
            values = XdmSequence.Empty;
            switch (Local(in node))
            {
                case "v" or "w":
                    values = XdmSequence.Create(
                        XdmItem.FromInteger(int.Parse(node.StringValue(), CultureInfo.InvariantCulture))
                    );
                    return true;
                case "i":
                    var compiled = MapFixture.TryCompile("xs:IDREF('x')", out _, XPathVersion.V40);
                    using (var context = new XPathEvaluationContext())
                    {
                        values = compiled!.Evaluate(context);
                    }

                    return true;
                case "e":
                    return true;
                default:
                    return false;
            }
        }

        public bool HasTypedValue(in XPathNode node) => true;

        public bool IsNilled(in XPathNode node) => Local(in node) == "n";

        private static string Local(in XPathNode node) =>
            node.Node.Kind is XmlNodeKind.Element or XmlNodeKind.Attribute
                ? node.Tree!.Names.GetString(node.Node.Name.Local)
                : string.Empty;
    }
}
