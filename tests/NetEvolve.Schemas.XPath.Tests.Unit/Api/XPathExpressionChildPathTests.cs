namespace NetEvolve.Schemas.XPath.Tests.Unit.Api;

using System.Linq;
using System.Threading.Tasks;

// Child-axis paths over a loaded document, as a host evaluates them: absolute and relative, name tests, document order, duplicates,
// namespaces, empty results, attributes, text nodes, predicates. The expected values hold for any implementation of the axis.
public class XPathExpressionChildPathTests
{
    private const string Plain =
        "<r>\n<a>1</a>\n<!--c--><a>2</a><?pi x?><b><a>3</a><a>4</a></b>t<a/><c a=\"x\"><a>5</a></c></r>";

    private const string Spaced =
        "<r xmlns=\"urn:d\" xmlns:p=\"urn:p\"><a>1</a><p:a>2</p:a><b><a>3</a><p:a>4</p:a></b><a>5</a></r>";

    // Hundreds of siblings of other names around the wanted ones: the scan must find them past a long run.
    private static readonly string Wide =
        "<r>"
        + string.Concat(Enumerable.Repeat("<x/>", 500))
        + "<a>1</a>"
        + string.Concat(Enumerable.Repeat("<y>t</y>", 300))
        + "<a>2</a><z/></r>";

    private static string Run(string expression, string xml) =>
        ApiFixture.Run(
            expression,
            xml,
            ApiFixture.Builder().WithNamespace("d", "urn:d").WithNamespace("p", "urn:p").Build()
        );

    [Test]
    [Arguments("/r/a", "1|2|")]
    [Arguments("/r/a[1]", "1")]
    [Arguments("/r/a[2]", "2")]
    [Arguments("/r/a[3]", "")]
    [Arguments("/r/a[4]", "")]
    [Arguments("/r/a[last()]", "")]
    [Arguments("/r/a[. = '2']", "2")]
    [Arguments("/r/a[. != '']", "1|2")]
    [Arguments("/r/b/a", "3|4")]
    [Arguments("/r/*/a", "3|4|5")]
    [Arguments("/r/*", "1|2|34||5")]
    [Arguments("/r/x", "")]
    [Arguments("/x/a", "")]
    [Arguments("/r/a/b", "")]
    [Arguments("/r/a/a", "")]
    [Arguments("/r/b/a/a", "")]
    [Arguments("/r//a", "1|2|3|4||5")]
    [Arguments("//a", "1|2|3|4||5")]
    [Arguments("count(/r/a)", "3")]
    [Arguments("count(/r/*)", "5")]
    [Arguments("count(/r/text())", "3")]
    [Arguments("count(/r/node())", "10")]
    [Arguments("count(/r/comment())", "1")]
    [Arguments("/r/comment()", "c")]
    [Arguments("/r/processing-instruction()", "x")]
    [Arguments("/r/c/@a", "x")]
    [Arguments("/r/c/@b", "")]
    [Arguments("/r/a/@a", "")]
    [Arguments("/r/c[@a = 'x']/a", "5")]
    [Arguments("/r/c[@a = 'y']/a", "")]
    [Arguments("/r/a/../c/a", "5")]
    [Arguments("count(/r/a/..)", "1")]
    [Arguments("/r/a | /r/b/a", "1|2|3|4|")]
    [Arguments("/r/b/a | /r/a", "1|2|3|4|")]
    [Arguments("string(/r/b/a[1])", "3")]
    [Arguments("string(/r/x)", "")]
    [Arguments("string(/r/c)", "5")]
    [Arguments("string(/r/a)", "error:XPTY0004")]
    [Arguments("upper-case(/r/c/a)", "5")]
    [Arguments("upper-case(/r/a)", "error:XPTY0004")]
    [Arguments("upper-case(/r/x)", "")]
    [Arguments("translate(/r/c/a, '5', 'Q')", "Q")]
    [Arguments("translate(/r/x, '5', 'Q')", "")]
    [Arguments("/r/c/a/string()", "5")]
    [Arguments("/r/c/a/text()", "5")]
    [Arguments("/r/a/text()", "1|2")]
    [Arguments("exists(/r/a)", "true")]
    [Arguments("exists(/r/x)", "false")]
    [Arguments("empty(/r/b/a)", "false")]
    [Arguments("boolean(/r/c/a)", "true")]
    [Arguments("not(/r/x)", "true")]
    [Arguments("r/c/a", "5")]
    [Arguments("r/a[2]", "2")]
    [Arguments("child::r/child::a[2]", "2")]
    [Arguments("child::r/child::b/child::a[2]", "4")]
    [Arguments("r/b/a/../../c/a", "5")]
    [Arguments("/r/a/self::a[. = '1']", "1")]
    [Arguments("/r/b/a/following-sibling::a", "4")]
    [Arguments("/r/c/a/preceding-sibling::*", "")]
    [Arguments("/r/c/preceding-sibling::a", "1|2|")]
    public async Task Child_PlainDocument(string expression, string expected) =>
        await Assert.That(Run(expression, Plain)).IsEqualTo(expected);

    [Test]
    [Arguments("/d:r/d:a", "1|5")]
    [Arguments("/d:r/p:a", "2")]
    [Arguments("/d:r/*:a", "1|2|5")]
    [Arguments("/d:r/d:*", "1|34|5")]
    [Arguments("/d:r/*", "1|2|34|5")]
    [Arguments("/d:r/d:b/d:a", "3")]
    [Arguments("/d:r/d:b/p:a", "4")]
    [Arguments("/d:r/d:b/*:a", "3|4")]
    [Arguments("/d:r/p:b", "")]
    [Arguments("/d:r/d:x", "")]
    [Arguments("/r/a", "")]
    [Arguments("/*:r/*:a", "1|2|5")]
    [Arguments("/*:r/*:b/*:a", "3|4")]
    [Arguments("/d:r/d:a[2]", "5")]
    [Arguments("/d:r/*:a[2]", "2")]
    [Arguments("/d:r/p:a[1]", "2")]
    [Arguments("/d:r/p:a[2]", "")]
    [Arguments("count(/d:r/*:a)", "3")]
    [Arguments("count(/d:r/d:a)", "2")]
    [Arguments("string(/d:r/p:a)", "2")]
    [Arguments("string(/d:r/d:b/p:a)", "4")]
    [Arguments("upper-case(/d:r/d:b/d:a)", "3")]
    [Arguments("/d:r/d:a | /d:r/p:a", "1|2|5")]
    public async Task Child_Namespaces(string expression, string expected) =>
        await Assert.That(Run(expression, Spaced)).IsEqualTo(expected);

    [Test]
    [Arguments("/r/a", "1|2")]
    [Arguments("/r/a[1]", "1")]
    [Arguments("/r/a[2]", "2")]
    [Arguments("/r/a[3]", "")]
    [Arguments("count(/r/a)", "2")]
    [Arguments("count(/r/x)", "500")]
    [Arguments("count(/r/y)", "300")]
    [Arguments("/r/z", "")]
    [Arguments("count(/r/*)", "803")]
    [Arguments("string(/r/z)", "")]
    [Arguments("string(/r/a)", "error:XPTY0004")]
    [Arguments("string(/r/a[1])", "1")]
    [Arguments("/r/q", "")]
    public async Task Child_LongRunOfSiblings(string expression, string expected) =>
        await Assert.That(Run(expression, Wide)).IsEqualTo(expected);
}
