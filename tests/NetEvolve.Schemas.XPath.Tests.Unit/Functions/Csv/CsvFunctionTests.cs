namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Csv;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Unit.Functions.Documents;

/// <summary><c>fn:parse-csv</c>, <c>fn:csv-to-xml</c>, and <c>fn:csv-doc</c> (Functions and Operators 4.0, draft).</summary>
public class CsvFunctionTests
{
    private const string Lf = "codepoints-to-string(10)";
    private const string Uri = "http://example.com/dir/t.csv";

    private static string Run(string expression, DocumentsHarness.FakeResolver? resolver = null) =>
        DocumentsHarness.Run(expression, resolver, version: XPathVersion.V40);

    // The rows of a result, one line per row: [a|b];[c|d]
    private static string Rows(string input, string options = "map{}") =>
        Run(
            $"string-join(for $r in parse-csv({input}, {options})?rows return concat('[', string-join($r?*, '|'), ']'), ';')"
        );

    [Test]
    [Arguments("parse-csv")]
    [Arguments("csv-to-xml")]
    [Arguments("csv-doc")]
    public async Task Functions_AreUnknownBeforeXPath40(string name, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(DocumentsHarness.Run($"{name}('a')", version: XPathVersion.V31)).IsEqualTo("error:XPST0017");
    }

    [Test]
    [Arguments("parse-csv(())")]
    [Arguments("csv-to-xml(())")]
    [Arguments("csv-doc(())")]
    public async Task EmptyInput_IsTheEmptySequence(string expression, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("''", "map{}", "")]
    [Arguments(Lf, "map{}", "[]")]
    [Arguments("'a,b'", "map{}", "[a|b]")]
    [Arguments("'a,' || " + Lf + " || ',b'", "map{}", "[a|];[|b]")]
    [Arguments("'a' || codepoints-to-string((13, 10)) || 'b' || codepoints-to-string(13)", "map{}", "[a];[b]")]
    [Arguments("'a' || " + Lf + " || " + Lf + " || 'b'", "map{}", "[a];[];[b]")]
    [Arguments("'\"a,\"\"b\"\"\",c'", "map{}", "[a,\"b\"|c]")]
    [Arguments("'\"\"'", "map{}", "[]")]
    [Arguments("'24\" wide, \"x\"'", "map{}", "[24\" wide| \"x\"]")]
    [Arguments("' '", "map{'trim-whitespace':true()}", "")]
    [Arguments("' a , b '", "map{'trim-whitespace':true()}", "[a|b]")]
    [Arguments("' '", "map{}", "[ ]")]
    [Arguments("'a;|b;c|'", "map{'separator':';', 'quote-character':'|'}", "[a|b;c]")]
    [Arguments("'#x,\"' || " + Lf + " || 'a'", "map{'comment-marker':'#'}", "[a]")]
    [Arguments("'a,b,c' || " + Lf + " || 'd'", "map{'trim-rows':true()}", "[a|b|c];[d||]")]
    [Arguments("'a,b,c' || " + Lf + " || 'd'", "map{'select-columns':(3, 1, 3, 0)}", "[c|a|c|];[|d||]")]
    [Arguments("'h' || " + Lf + " || 'v'", "map{'header':true()}", "[v]")]
    public async Task ParseCsv_Rows(string input, string options, string expected, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Rows(input, options)).IsEqualTo(expected);
    }

    [Test]
    [Arguments("?columns => string-join('|')", "x|y|x|")]
    [Arguments(
        "?column-index => Q{http://www.w3.org/2005/xpath-functions/map}keys() => sort() => string-join('|')",
        "x|y"
    )]
    [Arguments("?column-index?x", "1")]
    [Arguments("?get(1, 'y')", "2")]
    [Arguments("?get(1, 3)", "3")]
    [Arguments("?get(1, 9)", "")]
    [Arguments("?get(9, 1)", "")]
    [Arguments("?get(0, 'x')", "")]
    [Arguments("?get(1, 'z')", "error:FOCV0004")]
    public async Task ParseCsv_HeaderFromTheFirstRow(
        string lookup,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        // The first column name has blanks around it, the last one is empty.
        var actual = Run($"parse-csv('\" x \",y,x,' || {Lf} || '1,2,3', map{{'header':true()}}){lookup}");

        await Assert.That(actual).IsEqualTo(expected);
    }

    [Test]
    public async Task ParseCsv_SuppliedColumnNames_AreNotReordered(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        const string call = "parse-csv('a,b', map{'header':('P', '', 'A'), 'select-columns':(2, 1)})";

        await Assert.That(Run($"{call}?columns => string-join('|')")).IsEqualTo("P||A");
        await Assert.That(Run($"{call}?column-index?A")).IsEqualTo("3");
        await Assert.That(Run($"{call}?get(1, 'P')")).IsEqualTo("b");
    }

    [Test]
    [Arguments("parse-csv('\"a\" ,b')", "FOCV0001")]
    [Arguments("parse-csv('\"a')", "FOCV0001")]
    [Arguments("parse-csv('a', map{'separator':';;'})", "FOCV0002")]
    [Arguments("parse-csv('a', map{'separator':codepoints-to-string(10)})", "FOCV0002")]
    [Arguments("parse-csv('a', map{'quote-character':','})", "FOCV0002")]
    [Arguments("parse-csv('a', map{'comment-marker':'\"'})", "FOCV0002")]
    [Arguments("parse-csv('a', map{'row-delimiter':'|'})", "XPTY0004")]
    [Arguments("parse-csv('a', map{'header':1})", "XPTY0004")]
    [Arguments("parse-csv('a', map{'header':(true(), false())})", "XPTY0004")]
    [Arguments("parse-csv('a', map{'trim-rows':'yes'})", "XPTY0004")]
    [Arguments("parse-csv('a', map{'select-columns':'1'})", "XPTY0004")]
    [Arguments("parse-csv('a', 'x')", "XPTY0004")]
    public async Task ParseCsv_Errors(string expression, string code, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run(expression)).IsEqualTo($"error:{code}");
    }

    [Test]
    public async Task CsvToXml_WritesColumnsAndFields(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var xml = $"csv-to-xml('a,,c,' || {Lf} || '1,2,<', map{{'header':true()}})";

        await Assert.That(Run($"string-join({xml}/fn:csv/fn:columns/fn:column/string(), '|')")).IsEqualTo("a||c");
        await Assert
            .That(Run($"string-join({xml}/fn:csv/fn:rows/fn:row/fn:field/concat(@column, '=', .), '|')"))
            .IsEqualTo("a=1|=2|c=<");
    }

    [Test]
    public async Task CsvToXml_WithoutNames_HasNoColumns(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run("count(csv-to-xml('')/fn:csv/*)")).IsEqualTo("1");
        await Assert.That(Run("count(csv-to-xml('a')//@column)")).IsEqualTo("0");
    }

    [Test]
    public async Task CsvDoc_ReadsTheResource(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, "n,c\nBob,Berlin\n");

        await Assert.That(Run($"csv-doc('{Uri}', map{{'header':true()}})?get(1, 'c')", resolver)).IsEqualTo("Berlin");
    }

    [Test]
    public async Task CsvDoc_WithoutResolver_RaisesFOUT1170(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Run($"csv-doc('{Uri}')")).IsEqualTo("error:FOUT1170");
    }

    [Test]
    public async Task CsvDoc_AnInvalidByteOrderMark_IsFOUT1200()
    {
        var resolver = new DocumentsHarness.FakeResolver().Add(Uri, [0xFF, 0xFF, 0x84, 0xD8, 0x6C, 0xDC]);

        await Assert.That(Run($"csv-doc('{Uri}')", resolver)).IsEqualTo("error:FOUT1200");
    }
}
