namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.ItemTypes;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:item-type</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section "Named Item Types", #2887, design #51): a name for an
/// item type that is usable wherever a sequence type is. Under <c>xslt3</c> the element stays unsupported.
/// </summary>
public class ItemTypeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";
    private const string Color = "<xsl:item-type name=\"f:color\" as=\"enum('red', 'green')\"/>";

    private static string Schema(string binding, string declarations, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + declarations
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static bool IsValid(string declarations, string test, string instance = "<doc/>") =>
        Validate(Build(Schema("xslt4", declarations, test)), instance).IsValid;

    private static string Messages(string declarations, string test = "true()") =>
        string.Join(" | ", BuildFailure(Schema("xslt4", declarations, test)).Issues.Select(i => i.Message));

    [Test]
    public async Task Xslt4_NameOfEnumerationType_IsUsableInAFunctionParameterType()
    {
        const string declarations =
            Color
            + "<xsl:function name=\"f:echo\" as=\"xs:string\"><xsl:param name=\"c\" as=\"f:color\"/>"
            + "<xsl:sequence select=\"$c\"/></xsl:function>";

        await Assert.That(IsValid(declarations, "f:echo('red') = 'red'")).IsTrue();
        await Assert.That(IsValid(declarations, "f:echo('pink') = 'pink'")).IsFalse();
    }

    [Test]
    public async Task Xslt4_NameOfEnumerationType_IsUsableInVariableAndResultTypes()
    {
        const string declarations =
            Color
            + "<xsl:variable name=\"red\" as=\"f:color\" select=\"'red'\"/>"
            + "<xsl:function name=\"f:green\" as=\"f:color\"><xsl:sequence select=\"'green'\"/></xsl:function>";

        await Assert.That(IsValid(declarations, "$red = 'red' and f:green() = 'green'")).IsTrue();
    }

    [Test]
    public async Task Xslt4_VariableOfNamedType_RejectsAValueOutsideTheType()
    {
        const string declarations = Color + "<xsl:variable name=\"blue\" as=\"f:color\" select=\"'blue'\"/>";

        await Assert.That(IsValid(declarations, "$blue = 'blue'")).IsFalse();
    }

    [Test]
    public async Task Xslt4_NamedAtomicType_CoercesAnUntypedArgument()
    {
        const string declarations =
            "<xsl:item-type name=\"f:count\" as=\"xs:integer\"/>"
            + "<xsl:function name=\"f:twice\" as=\"xs:integer\"><xsl:param name=\"n\" as=\"f:count\"/>"
            + "<xsl:sequence select=\"$n * 2\"/></xsl:function>";

        await Assert.That(IsValid(declarations, "f:twice(@n) = 8", "<doc n=\"4\"/>")).IsTrue();
        await Assert.That(IsValid(declarations, "f:twice(@n) = 8", "<doc n=\"four\"/>")).IsFalse();
    }

    [Test]
    public async Task Xslt4_NamedChoiceType_MatchesInAnInstanceOfExpression()
    {
        const string declarations = "<xsl:item-type name=\"f:scalar\" as=\"(xs:integer | xs:string)\"/>";

        await Assert.That(IsValid(declarations, "1 instance of f:scalar and 'a' instance of f:scalar*")).IsTrue();
        await Assert.That(IsValid(declarations, "1.5 instance of f:scalar")).IsFalse();
    }

    [Test]
    public async Task Xslt4_NamedRecordType_MatchesAMapInAnInstanceOfExpression()
    {
        const string declarations = "<xsl:item-type name=\"f:complex\" as=\"record(r as xs:double, i as xs:double)\"/>";

        await Assert.That(IsValid(declarations, "map{'r': 1e0, 'i': 2e0} instance of f:complex")).IsTrue();
        await Assert.That(IsValid(declarations, "map{'r': 1e0} instance of f:complex")).IsFalse();
    }

    [Test]
    public async Task Xslt4_NamedFunctionType_IsUsableInAParameterType()
    {
        const string declarations =
            "<xsl:item-type name=\"f:op\" as=\"function(xs:integer) as xs:integer\"/>"
            + "<xsl:function name=\"f:apply\" as=\"xs:integer\"><xsl:param name=\"g\" as=\"f:op\"/>"
            + "<xsl:sequence select=\"$g(2)\"/></xsl:function>";

        await Assert.That(IsValid(declarations, "f:apply(function($x) { $x * 5 }) = 10")).IsTrue();
    }

    [Test]
    public async Task Xslt4_NamedItemType_MayReferToATypeThatIsDeclaredLater()
    {
        const string declarations =
            "<xsl:item-type name=\"f:list\" as=\"array(f:color)\"/>"
            + "<xsl:item-type name=\"f:color\" as=\"enum('red', 'green')\"/>";

        await Assert.That(IsValid(declarations, "['red', 'green'] instance of f:list")).IsTrue();
        await Assert.That(IsValid(declarations, "['red', 'blue'] instance of f:list")).IsFalse();
    }

    [Test]
    public async Task Xslt4_NamesInTheDefinition_BindWhereTheDeclarationStands()
    {
        // The prefixes z and q are bound on the declaration only; the use site binds neither.
        const string declarations =
            "<xsl:item-type name=\"q:count\" xmlns:q=\"urn:f\" xmlns:z=\"http://www.w3.org/2001/XMLSchema\" as=\"z:integer\"/>";

        await Assert.That(IsValid(declarations, "1 instance of f:count and 'a' instance of f:count")).IsFalse();
        await Assert.That(IsValid(declarations, "1 instance of f:count")).IsTrue();
    }

    [Test]
    public async Task Xslt4_UnprefixedName_IsInNoNamespace()
    {
        const string declarations = "<xsl:item-type name=\"shade\" as=\"enum('light', 'dark')\"/>";

        await Assert.That(IsValid(declarations, "'light' instance of shade")).IsTrue();
        await Assert.That(IsValid(declarations, "'pale' instance of shade")).IsFalse();
    }

    [Test]
    public async Task Xslt4_VisibilityPublic_IsAccepted() =>
        await Assert
            .That(
                IsValid("<xsl:item-type name=\"f:c\" as=\"xs:string\" visibility=\"public\"/>", "'a' instance of f:c")
            )
            .IsTrue();

    [Test]
    [Arguments(
        "<xsl:item-type name=\"f:a\" as=\"xs:string\"/><xsl:item-type name=\"f:a\" as=\"xs:integer\"/>",
        "XTSE4030"
    )]
    [Arguments("<xsl:item-type name=\"f:a\" as=\"f:a\"/>", "XTSE4035")]
    [Arguments(
        "<xsl:item-type name=\"f:a\" as=\"array(f:b)\"/><xsl:item-type name=\"f:b\" as=\"(f:a | xs:string)\"/>",
        "XTSE4035"
    )]
    [Arguments("<xsl:item-type name=\"xs:mine\" as=\"xs:string\"/>", "reserved namespace")]
    [Arguments("<xsl:item-type name=\"xsl:mine\" as=\"xs:string\"/>", "reserved namespace")]
    [Arguments("<xsl:item-type as=\"xs:string\"/>", "no name attribute")]
    [Arguments("<xsl:item-type name=\"f:a\"/>", "no as attribute")]
    [Arguments("<xsl:item-type name=\"f:a\" as=\"xs:string*\"/>", "not an item type")]
    [Arguments("<xsl:item-type name=\"f:a\" as=\"empty-sequence()\"/>", "not an item type")]
    [Arguments("<xsl:item-type name=\"f:a\" as=\"xs:\"/>", "not an item type")]
    [Arguments("<xsl:item-type name=\"f:a\" as=\"xs:string\" visibility=\"final\"/>", "visibility")]
    [Arguments("<xsl:item-type name=\"nope:a\" as=\"xs:string\"/>", "not bound")]
    public async Task Xslt4_InvalidDeclaration_IsRejectedWithAnErrorThatNamesTheProblem(
        string declarations,
        string mention
    ) => await Assert.That(Messages(declarations)).Contains(mention);

    [Test]
    [Arguments("array(f:a)")]
    [Arguments("map(xs:string, f:a)")]
    [Arguments("record(x as f:a)")]
    [Arguments("function(f:a) as xs:string")]
    [Arguments("function(xs:string) as f:a")]
    [Arguments("(xs:string | Q{urn:f}a)")]
    public async Task Xslt4_NameThatReachesItselfThroughAStructuredType_IsRejected(string definition) =>
        await Assert.That(Messages($"<xsl:item-type name=\"f:a\" as=\"{definition}\"/>")).Contains("refers to itself");

    [Test]
    public async Task Xslt4_ThreeDeclarationsOfOneName_ReportTheConflictOnce()
    {
        const string declarations =
            "<xsl:item-type name=\"f:a\" as=\"xs:string\"/>"
            + "<xsl:item-type name=\"f:a\" as=\"xs:integer\"/>"
            + "<xsl:item-type name=\"f:a\" as=\"xs:double\"/>";

        await Assert.That(Messages(declarations).Split('|').Length).IsEqualTo(1);
    }

    [Test]
    public async Task Xslt4_NameWrittenAsAnExpandedQName_IsDeclaredAndUsed()
    {
        const string declarations = "<xsl:item-type name=\"Q{urn:f}color\" as=\"enum('red')\"/>";

        await Assert
            .That(IsValid(declarations, "'red' instance of Q{urn:f}color and 'red' instance of f:color"))
            .IsTrue();
    }

    [Test]
    [Arguments("Q{urn:f")]
    [Arguments("Q{urn:f}")]
    [Arguments("Q{urn:f}a:b")]
    [Arguments("1a")]
    public async Task Xslt4_MalformedName_IsRejected(string name) =>
        await Assert.That(Messages($"<xsl:item-type name=\"{name}\" as=\"xs:string\"/>")).Contains("not an EQName");

    [Test]
    public async Task Xslt4_UnknownTypeName_IsStillAnError()
    {
        const string declarations =
            Color
            + "<xsl:function name=\"f:echo\" as=\"xs:string\"><xsl:param name=\"c\" as=\"f:colour\"/>"
            + "<xsl:sequence select=\"string($c)\"/></xsl:function>";

        await Assert.That(Messages(declarations)).Contains("colour");
    }

    [Test]
    public async Task Xslt4_ItemTypeInASequenceConstructor_IsMisplaced()
    {
        const string declarations =
            "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:item-type name=\"f:a\" as=\"xs:string\"/></xsl:function>";

        await Assert
            .That(Messages(declarations))
            .Contains("The XSLT element 'xsl:item-type' is not allowed as an instruction");
    }

    [Test]
    public async Task Xslt3_ItemTypeWithFallbackInASequenceConstructor_TakesTheFallback()
    {
        const string declarations =
            "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:item-type name=\"f:a\" as=\"xs:string\">"
            + "<xsl:fallback><xsl:sequence select=\"1\"/></xsl:fallback></xsl:item-type></xsl:function>";

        await Assert.That(Validate(Build(Schema("xslt3", declarations, "true()")), "<doc/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Xslt3_ItemType_IsRejectedWithAnErrorThatNamesIt()
    {
        var failure = BuildFailure(Schema("xslt3", Color, "true()"));

        await Assert
            .That(
                failure.Issues.Any(i =>
                    i.Message.Contains("The XSLT element 'xsl:item-type' is not supported.", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }
}
