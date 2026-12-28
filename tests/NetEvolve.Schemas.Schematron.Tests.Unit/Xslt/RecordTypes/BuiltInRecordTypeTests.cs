namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.RecordTypes;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:record</c> and <see langword="as"/> with the built-in labeled record types of the function library (Functions and Operators 4.0
/// draft, "Built-in labeled record types", #3082).
/// </summary>
public class BuiltInRecordTypeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces =
        "xmlns:f=\"urn:f\" xmlns:fn=\"http://www.w3.org/2005/xpath-functions\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private static string Schema(string binding, string declarations, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"fn\" uri=\"http://www.w3.org/2005/xpath-functions\"/>"
                + declarations
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static string Make(string type, string select) =>
        $"<xsl:function name=\"f:make\"><xsl:record name=\"{type}\" select=\"{select}\"/></xsl:function>";

    private static bool IsValid(string declarations, string test) =>
        Validate(Build(Schema("xslt4", declarations, test)), "<doc/>").IsValid;

    [Test]
    [Arguments("uri-structure-record", "map{}")]
    [Arguments("element-conversion-plan-record", "map{'layout': 'empty'}")]
    [Arguments("attribute-conversion-plan-record", "map{}")]
    [Arguments("error-details-record", "map{'code': QName('urn:f', 'e')}")]
    [Arguments("location-record", "map{}")]
    [Arguments("schema-type-record", "map{'is-simple': true(), 'base-type': function() { () }}")]
    [Arguments(
        "compiled-regex-record",
        "map{'pattern': 'a', 'flags': '', 'matches': function($s) { true() }, 'tokenize': function($s) { $s }, "
            + "'replace': function($s, $r) { $s }, 'analyze-string': function($s) { () }, 'matching-segments': function($s) { () }}"
    )]
    [Arguments("matching-segment-record", "map{'substring': 'a', 'position': 1, 'groups': map{}}")]
    [Arguments("captured-group-record", "map{'value': 'a', 'position': 1, 'nr': 1}")]
    [Arguments("load-xquery-module-record", "map{'variables': map{}, 'functions': map{}}")]
    [Arguments("dateTime-record", "map{}")]
    [Arguments("parsed-csv-structure-record", "map{'get': function($r, $c) { '' }}")]
    [Arguments(
        "random-number-generator-record",
        "map{'number': 1e0, 'next': function() { () }, 'permute': function($s) { $s }, 'take': function($c) { () }}"
    )]
    [Arguments("division-record", "map{'quotient': 1.0, 'remainder': 0.0}")]
    [Arguments("sort-key-record", "map{}")]
    [Arguments("array-sort-key-record", "map{}")]
    [Arguments("validation-result-record", "map{'is-valid': true()}")]
    public async Task Xslt4_Record_BuildsAnInstanceOfTheBuiltInType(string local, string select)
    {
        var declarations = Make($"fn:{local}", select);

        await Assert.That(IsValid(declarations, $"f:make() instance of fn:{local}")).IsTrue();
    }

    [Test]
    public async Task Xslt4_As_CoercesAMapToTheBuiltInType()
    {
        const string declarations =
            "<xsl:variable name=\"l\" as=\"fn:location-record\" select=\"map{'line-number': 1}\"/>";

        await Assert.That(IsValid(declarations, "$l instance of fn:location-record and $l?line-number = 1")).IsTrue();
    }

    [Test]
    public async Task Xslt4_PlainMap_IsNotAnInstanceOfTheBuiltInType() =>
        await Assert.That(IsValid(string.Empty, "map{} instance of fn:location-record")).IsFalse();

    [Test]
    public async Task Xslt4_Record_RejectsAnEntryThatIsNoField() =>
        await Assert
            .That(IsValid(Make("fn:location-record", "map{'z': 1}"), "f:make() instance of fn:location-record"))
            .IsFalse();

    [Test]
    public async Task Xslt4_UnknownNameInTheFunctionNamespace_IsABuildError() =>
        await Assert
            .That(BuildFailure(Schema("xslt4", Make("fn:no-such-record", "map{}"), "true()")).Issues)
            .IsNotEmpty();

    [Test]
    public async Task Xslt3_BuiltInRecordType_StaysUnknown() =>
        await Assert
            .That(BuildFailure(Schema("xslt3", string.Empty, "() instance of fn:location-record?")).Issues)
            .IsNotEmpty();
}
