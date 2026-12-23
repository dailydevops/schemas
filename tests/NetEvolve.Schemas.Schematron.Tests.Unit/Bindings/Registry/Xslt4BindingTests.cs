namespace NetEvolve.Schemas.Schematron.Tests.Unit.Bindings.Registry;

using System;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>The <c>xslt4</c> binding: registered, with the XSLT 3.0 instruction set and XPath 4.0 expressions (#2779, design #51).</summary>
public class Xslt4BindingTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private const string Functions =
        // xsl:merge
        "<xsl:function name=\"f:merge\" as=\"xs:string*\"><xsl:param name=\"a\"/><xsl:param name=\"b\"/>"
        + "<xsl:merge><xsl:merge-source name=\"a\" select=\"$a\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-source name=\"b\" select=\"$b\"><xsl:merge-key select=\".\"/></xsl:merge-source>"
        + "<xsl:merge-action><xsl:sequence select=\"concat(string(current-merge-key()), ':', count(current-merge-group()))\"/></xsl:merge-action></xsl:merge></xsl:function>"
        // xsl:for-each-group with current-group() and current-grouping-key()
        + "<xsl:function name=\"f:groups\" as=\"xs:string*\"><xsl:param name=\"items\"/>"
        + "<xsl:for-each-group select=\"$items\" group-by=\". mod 2\"><xsl:sequence select=\"concat(current-grouping-key(), '=', count(current-group()))\"/></xsl:for-each-group></xsl:function>"
        // xsl:source-document
        + "<xsl:function name=\"f:count\" as=\"xs:string*\">"
        + "<xsl:source-document href=\"a.xml\"><xsl:sequence select=\"string(count(list/i))\"/></xsl:source-document></xsl:function>"
        // xsl:decimal-format, checked with the 3.1 picture rules of XSLT 3.0
        + "<xsl:decimal-format name=\"de\" decimal-separator=\",\" grouping-separator=\".\"/>";

    private static SchematronSchema Schema(string name) =>
        new(
            new DocumentLocation("binding.sch", 1, 1),
            null,
            [],
            [],
            [],
            [],
            null,
            null,
            null,
            null,
            null,
            SchematronEdition.Iso2016,
            null,
            name,
            [],
            [],
            [],
            []
        );

    private static ISchematronValidator Inline(string binding, string test) =>
        Builder(
                Wrap(
                    "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                        + Functions
                        + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
                    $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
                ),
                "file:///schemas/xslt4.sch"
            )
            .WithResolver(
                new InMemoryResourceResolver().Add(
                    "file:///schemas/a.xml",
                    Encoding.UTF8.GetBytes("<list><i>1</i><i>3</i></list>")
                )
            )
            .BuildNow();

    [Test]
    public async Task Registry_ResolvesXslt4_ToAnXsltBinding()
    {
        var ok = QueryBindingRegistry.Default.TryResolve(Schema("xslt4"), out var binding, out _);

        await Assert.That(ok).IsTrue();
        await Assert.That(binding.Name).IsEqualTo("xslt4");
        await Assert.That(binding.AllowsXsltInstructions).IsTrue();
    }

    [Test]
    [Arguments("xslt4", true)]
    [Arguments("XSLT4", true)]
    [Arguments("xslt3", true)]
    [Arguments("xslt2", false)]
    [Arguments("xpath4", false)]
    [Arguments("stx", false)]
    public async Task IsXslt3OrLater_TheXslt3InstructionSet_IsOnForXslt3AndXslt4(string name, bool expected) =>
        await Assert.That(QueryBindingNames.IsXslt3OrLater(name, ignoreCase: true)).IsEqualTo(expected);

    [Test]
    [Arguments("xslt4", "map { 'a': 1 }?a = 1", true)]
    [Arguments("xslt4", "(if (1 = 1) { 2 }) = 2", true)]
    [Arguments("xslt4", "sort((3, 1, 2))[1] = 1", true)]
    [Arguments("xslt4", "xs:dateTimeStamp('2020-01-01T00:00:00Z') instance of xs:dateTimeStamp", true)]
    [Arguments("xslt4", "(1, 2) =!> abs() = 1", true)]
    [Arguments("xslt3", "map { 'a': 1 }?a = 1", false)]
    [Arguments("xslt3", "(if (1 = 1) { 2 }) = 2", false)]
    public async Task Compile_ExpressionOfTheBinding_ReadsXPath40ForXslt4Only(string name, string text, bool compiles)
    {
        QueryBindingRegistry.Default.TryResolve(Schema(name), out var binding, out _);

        var ok = binding.TryCompile(
            text,
            QueryExpressionKind.Value,
            new QueryStaticScope([], [], "file:///schema.sch", SchematronEdition.Iso2016, null),
            out _,
            out _
        );

        await Assert.That(ok).IsEqualTo(compiles);
    }

    [Test]
    public async Task Schema_WithXslt4_CompilesAndRunsXPath40Expressions()
    {
        var validator = Inline("xslt4", "(1, 2) =!> abs() = 1 and (if (1 = 1) { 2 }) = 2");

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }

    [Test]
    [Arguments("string-join(f:merge((1, 3), (2, 3)), ',') = '1:1,2:1,3:2'")]
    [Arguments("string-join(f:groups((1, 2, 3)), ',') = '1=2,0=1'")]
    [Arguments("f:count() = '2'")]
    [Arguments("format-number(1234.5, '#.##0,00', 'de') = '1.234,50'")]
    public async Task Schema_WithXslt4_RunsTheXslt3InstructionSet(string test)
    {
        ArgumentNullException.ThrowIfNull(test);

        var validator = Inline("xslt4", test);

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue().Because(test);
    }

    [Test]
    [Arguments("string-join(f:merge((1, 3), (2, 3)), ',') = '1:1,2:1,3:2'")]
    [Arguments("string-join(f:groups((1, 2, 3)), ',') = '1=2,0=1'")]
    [Arguments("f:count() = '2'")]
    [Arguments("format-number(1234.5, '#.##0,00', 'de') = '1.234,50'")]
    public async Task Schema_WithXslt3_AgreesWithXslt4OnTheXslt3InstructionSet(string test)
    {
        ArgumentNullException.ThrowIfNull(test);

        var validator = Inline("xslt3", test);

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue().Because(test);
    }
}
