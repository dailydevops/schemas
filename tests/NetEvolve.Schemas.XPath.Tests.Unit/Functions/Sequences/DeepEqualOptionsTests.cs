namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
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
}
