namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// Composite sort keys in <c>xsl:sort</c> and composite merge keys in <c>xsl:merge-key</c> under the <c>xslt4</c> binding (XSLT 4.0 draft,
/// section "Comparing Sort Key Values", #2904, design #51): a key is a sequence of atomic items compared item by item. Under
/// <c>xslt3</c> a key of more than one item stays an error.
/// </summary>
public class CompositeKeysXslt4Tests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Ns =
        "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>";

    // f:sorted sorts the rows 'a,b,c' by the composite key tokenize(., ','), f:down in descending order, f:text as text.
    private const string Functions =
        "<xsl:function name=\"f:sorted\" as=\"xs:string*\"><xsl:param name=\"rows\"/>"
        + "<xsl:for-each select=\"$rows\"><xsl:sort select=\"for $t in tokenize(., ',') return xs:integer($t)\"/><xsl:sequence select=\"string(.)\"/></xsl:for-each></xsl:function>"
        + "<xsl:function name=\"f:down\" as=\"xs:string*\"><xsl:param name=\"rows\"/>"
        + "<xsl:for-each select=\"$rows\"><xsl:sort select=\"for $t in tokenize(., ',') return xs:integer($t)\" order=\"descending\"/><xsl:sequence select=\"string(.)\"/></xsl:for-each></xsl:function>"
        + "<xsl:function name=\"f:text\" as=\"xs:string*\"><xsl:param name=\"rows\"/>"
        + "<xsl:for-each select=\"$rows\"><xsl:sort select=\"tokenize(., ',')\" data-type=\"text\"/><xsl:sequence select=\"string(.)\"/></xsl:for-each></xsl:function>"
        + "<xsl:function name=\"f:raw\" as=\"xs:string*\"><xsl:param name=\"rows\"/>"
        + "<xsl:for-each select=\"$rows\"><xsl:sort select=\"for $t in tokenize(., ',') return if ($t = 'x') then $t else xs:integer($t)\"/><xsl:sequence select=\"string(.)\"/></xsl:for-each></xsl:function>"
        + "<xsl:function name=\"f:number\" as=\"xs:string*\"><xsl:param name=\"rows\"/>"
        + "<xsl:for-each select=\"$rows\"><xsl:sort select=\"tokenize(., ',')\" data-type=\"number\"/><xsl:sequence select=\"string(.)\"/></xsl:for-each></xsl:function>"
        + "<xsl:function name=\"f:big\" as=\"xs:string*\"><xsl:param name=\"rows\"/>"
        + "<xsl:for-each select=\"$rows\"><xsl:sort select=\"1 to 1000001\"/><xsl:sequence select=\"string(.)\"/></xsl:for-each></xsl:function>"
        + "<xsl:function name=\"f:mixedmerge\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source select=\"$a\"><xsl:merge-key select=\"for $t in tokenize(., ',') return if ($t = 'x') then $t else xs:integer($t)\"/></xsl:merge-source>"
        + "<xsl:merge-source select=\"$b\"><xsl:merge-key select=\"for $t in tokenize(., ',') return if ($t = 'x') then $t else xs:integer($t)\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(current-merge-group())\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:merged\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge>"
        + "<xsl:merge-source name=\"a\" select=\"$a\"><xsl:merge-key select=\"for $t in tokenize(., ',') return xs:integer($t)\"/></xsl:merge-source>"
        + "<xsl:merge-source name=\"b\" select=\"$b\"><xsl:merge-key select=\"for $t in tokenize(., ',') return xs:integer($t)\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"concat(string-join(for $k in current-merge-key() return string($k), '.'), ':', count(current-merge-group('a')), '/', count(current-merge-group('b')))\"/></xsl:merge-action>"
        + "</xsl:merge></xsl:function>"
        + "<xsl:function name=\"f:presort\" as=\"xs:string*\"><xsl:param name=\"a\"/>"
        + "<xsl:merge><xsl:merge-source select=\"$a\" sort-before-merge=\"yes\"><xsl:merge-key select=\"for $t in tokenize(., ',') return xs:integer($t)\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"string(current-merge-group())\"/></xsl:merge-action></xsl:merge></xsl:function>";

    // Needs a function item as a key item, which only the xslt4 binding accepts here.
    private const string Xslt4Functions =
        "<xsl:function name=\"f:qname\" as=\"xs:string*\"><xsl:param name=\"rows\"/>"
        + "<xsl:for-each select=\"$rows\"><xsl:sort select=\"(1, abs#1)\" data-type=\"text\"/><xsl:sequence select=\"string(.)\"/></xsl:for-each></xsl:function>";

    private static string Principal(string test, string binding = "xslt4") =>
        Wrap(
            Ns
                + Functions
                + (binding == "xslt4" ? Xslt4Functions : string.Empty)
                + $"<pattern id=\"p\"><rule context=\"a\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\""
        );

    private static async Task Holds(string test, string binding = "xslt4")
    {
        var result = Validate(Build(Principal(test, binding)), "<a/>");

        await Assert.That(result.IsValid).IsTrue().Because(string.Join("|", result.Issues.Select(i => i.Message)));
    }

    private static async Task Fails(string test, string constraint, string binding = "xslt4")
    {
        var result = Validate(Build(Principal(test, binding)), "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues.Any(i => i.Constraint == constraint)).IsTrue();
    }

    [Test]
    public async Task Sort_CompositeKey_ComparesItemByItem() =>
        await Holds("string-join(f:sorted(('1,2,4', '1,2', '1,2,3', '0,9', '')), ' ') = ' 0,9 1,2 1,2,3 1,2,4'");

    [Test]
    public async Task Sort_CompositeKey_Descending_ReversesTheWholeComparison() =>
        await Holds("string-join(f:down(('1,2', '1,2,3', '2', '')), ' ') = '2 1,2,3 1,2 '");

    [Test]
    public async Task Sort_CompositeKey_AsText_ConvertsEveryItem() =>
        await Holds("string-join(f:text(('10,9', '9,10', '10')), ' ') = '10 10,9 9,10'");

    [Test]
    public async Task Sort_CompositeKey_OfSingleItems_IsStable() =>
        await Holds("string-join(f:sorted(('2', '1', '2')), ' ') = '1 2 2'");

    [Test]
    public async Task Sort_CompositeKey_OfIncomparableItems_IsXtde1030() =>
        await Fails("count(f:raw(('1,x', '1,2'))) = 0", "XTDE1030");

    [Test]
    public async Task Sort_CompositeKey_UnderXslt3_IsStillXtte1020() =>
        await Fails("count(f:sorted(('1,2', '1,3'))) = 0", "XTTE1020", "xslt3");

    [Test]
    public async Task Merge_CompositeKey_MergesAndGroupsEqualSequences() =>
        await Holds(
            "string-join(f:merged(('1,2', '1,2,3', '2'), ('1,2', '1,3')), ' ') = '1.2:1/1 1.2.3:1/0 1.3:0/1 2:1/0'"
        );

    [Test]
    public async Task Merge_CompositeKey_InputOutOfOrder_IsXtde2220() =>
        await Fails("count(f:merged(('1,2,3', '1,2'), ('1'))) = 0", "XTDE2220");

    [Test]
    public async Task Merge_CompositeKey_SortBeforeMerge_OrdersTheInput() =>
        await Holds("string-join(f:presort(('1,2,3', '1,2', '0')), ' ') = '0 1,2 1,2,3'");

    [Test]
    public async Task Merge_CompositeKey_UnderXslt3_IsStillXtte1020() =>
        await Fails("count(f:merged(('1,2'), ('1,3'))) = 0", "XTTE1020", "xslt3");

    [Test]
    public async Task Sort_CompositeKey_ItemWithoutTextForm_IsAnEvaluationError() =>
        await Assert
            .That(Validate(Build(Principal("count(f:qname(('a', 'b'))) = 0")), "<a/>").Issues[0].Message)
            .Contains("no text form");

    [Test]
    public async Task Sort_CompositeKey_AsNumber_ConvertsEveryItem() =>
        await Holds("string-join(f:number(('10,9', '9,10', '9,x')), ' ') = '9,x 9,10 10,9'");

    [Test]
    public async Task Sort_CompositeKey_OverTheSequenceLimit_IsStoppedByTheLimit()
    {
        var result = Validate(Build(Principal("count(f:big(('a', 'b'))) = 0")), "<a/>");

        await Assert.That(result.IsValid).IsFalse();
        await Assert.That(result.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.EvaluationLimitStop);
    }

    [Test]
    public async Task Merge_CompositeKey_OfIncomparableItems_IsAnEvaluationError() =>
        await Assert
            .That(Validate(Build(Principal("count(f:mixedmerge(('1,2'), ('1,x'))) = 0")), "<a/>").IsValid)
            .IsFalse();
}
