namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Flow;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// The variables <c>err:stack-trace</c>, <c>err:additional</c>, and <c>err:map</c> of <c>xsl:catch</c> under the <c>xslt4</c> binding
/// (XSLT 4.0 draft, section "xsl:try and xsl:catch", #2902, design #51). Under <c>xslt3</c> the first and last stay unknown variables.
/// </summary>
public class CatchErrorVariablesTests
{
    private const string Err = "http://www.w3.org/2005/xqt-errors";
    private const string Namespaces =
        $"xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:err=\"{Err}\" xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:map=\"http://www.w3.org/2005/xpath-functions/map\"";

    private const string Nested =
        "<xsl:function name=\"f:a\" as=\"xs:string*\">\n"
        + "<xsl:try select=\"f:b()\"><xsl:catch select=\"$err:stack-trace ! (?module || ':' || ?line-number)\"/></xsl:try>\n"
        + "</xsl:function>\n"
        + "<xsl:function name=\"f:b\" as=\"xs:string\"><xsl:sequence select=\"f:c()\"/></xsl:function>\n"
        + "<xsl:function name=\"f:c\" as=\"xs:string\"><xsl:sequence select=\"string(1 idiv 0)\"/></xsl:function>\n";

    private static string Schema(string binding, string declarations, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/><ns prefix=\"err\" uri=\""
                + Err
                + "\"/><ns prefix=\"map\" uri=\"http://www.w3.org/2005/xpath-functions/map\"/>"
                + declarations
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Namespaces}"
        );

    private static bool IsValid(string declarations, string test, string binding = "xslt4") =>
        Validate(Build(Schema(binding, declarations, test)), "<doc/>").IsValid;

    private static string Try(string catchSelect) =>
        $"<xsl:variable name=\"t\" as=\"item()*\"><xsl:try select=\"1 idiv 0\"><xsl:catch select=\"{catchSelect}\"/></xsl:try></xsl:variable>";

    [Test]
    public async Task Xslt3_StackTraceAndMap_AreUnknownVariables()
    {
        foreach (var name in new[] { "err:stack-trace", "err:map" })
        {
            var failure = BuildFailure(Schema("xslt3", Try($"${name}"), "true()"));

            await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        }
    }

    [Test]
    public async Task Xslt4_StackTrace_OutsideAnyCall_IsEmpty() =>
        await Assert.That(IsValid(Try("count($err:stack-trace)"), "$t = 0")).IsTrue();

    [Test]
    public async Task Xslt4_StackTrace_ListsOneFramePerActiveFunction()
    {
        const string declarations = "<xsl:variable name=\"t\" as=\"xs:string*\" select=\"f:a()\"/>" + Nested;
        await Assert.That(IsValid(declarations, "count($t) = 3")).IsTrue();
        await Assert
            .That(IsValid(declarations, "every $s in $t satisfies starts-with($s, 'file:///invoice.sch:')"))
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_StackTrace_IsBoundedToSixteenFrames()
    {
        const string declarations =
            "<xsl:variable name=\"t\" as=\"xs:integer\" select=\"f:r(40)\"/>"
            + "<xsl:function name=\"f:r\" as=\"xs:integer\"><xsl:param name=\"n\" as=\"xs:integer\"/>"
            + "<xsl:try select=\"if ($n = 0) then 1 idiv 0 else f:r($n - 1)\">"
            + "<xsl:catch select=\"count($err:stack-trace)\"/></xsl:try></xsl:function>";

        await Assert.That(IsValid(declarations, "$t = 16")).IsTrue();
    }

    [Test]
    public async Task Xslt4_Additional_IsBoundedAndEmptyWhenTheRunReportsNone() =>
        await Assert.That(IsValid(Try("count($err:additional)"), "$t = 0")).IsTrue();

    [Test]
    public async Task Xslt4_Map_HoldsTheEightErrorValues()
    {
        const string select =
            "if (map:size($err:map) = 8 and $err:map?code eq $err:code and $err:map?description = $err:description "
            + "and count($err:map?stack-trace) = count($err:stack-trace) and empty($err:map?value) and empty($err:map?additional)) "
            + "then 'ok' else 'bad'";

        await Assert.That(IsValid(Try(select), "$t = 'ok'")).IsTrue();
    }

    [Test]
    public async Task Xslt4_Map_HasTheDocumentedKeys() =>
        await Assert
            .That(
                IsValid(
                    Try("string-join(sort(map:keys($err:map)), ',')"),
                    "$t = 'additional,code,column-number,description,line-number,module,stack-trace,value'"
                )
            )
            .IsTrue();
}
