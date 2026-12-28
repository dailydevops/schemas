namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.RecordTypes;

using System;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Testing.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:record-type</c> with <c>xsl:field</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section "Labeled Record Types", #2886,
/// design #51): a named record type with a constructor function, defaults, fixed fields, <c>extends</c>, and <see langword="where"/>. Under
/// <c>xslt3</c> the element stays unsupported.
/// </summary>
public class RecordTypeTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";
    private const string Complex =
        "<xsl:record-type name=\"f:complex\">"
        + "<xsl:field name=\"r\" as=\"xs:double\"/>"
        + "<xsl:field name=\"i\" as=\"xs:double\" select=\"0e0\"/>"
        + "</xsl:record-type>";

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
    public async Task Xslt4_ConstructorFunction_BuildsTheRecord() =>
        await Assert.That(IsValid(Complex, "f:complex(1e0, 2e0)?r = 1e0 and f:complex(1e0, 2e0)?i = 2e0")).IsTrue();

    [Test]
    public async Task Xslt4_FieldWithAnInitialValue_IsAnOptionalConstructorArgument() =>
        await Assert.That(IsValid(Complex, "f:complex(3e0)?i = 0e0 and f:complex(3e0)?r = 3e0")).IsTrue();

    [Test]
    public async Task Xslt4_ConstructorCall_AcceptsKeywordArguments()
    {
        await Assert.That(IsValid(Complex, "f:complex(i := 2e0, r := 1e0)?i = 2e0")).IsTrue();
        await Assert.That(IsValid(Complex, "f:complex(1e0, i := 2e0)?r = 1e0")).IsTrue();
        await Assert.That(IsValid(Complex, "f:complex(r := 3e0) instance of f:complex")).IsTrue();
        await Assert.That(IsValid(Complex, "f:complex(r := 3e0)?i = 0e0")).IsTrue();
        await Assert.That(IsValid(Complex, "f:complex(r := 'x')?r = 1e0")).IsFalse();
    }

    [Test]
    public async Task Xslt4_KeywordArguments_SkipAnOptionalFieldBeforeARequiredOne()
    {
        const string declarations =
            "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" as=\"xs:integer?\" select=\"7\"/>"
            + "<xsl:field name=\"y\" as=\"xs:integer\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:a(y := 1)?x = 7 and f:a(y := 1)?y = 1")).IsTrue();
        await Assert.That(IsValid(declarations, "empty(f:a(x := (), y := 1)?x)")).IsTrue();
    }

    [Test]
    [Arguments("f:complex(z := 1e0, r := 1e0)")]
    [Arguments("f:complex(i := 1e0)")]
    [Arguments("f:complex(1e0, r := 2e0)")]
    [Arguments("f:complex(?, i := 1e0)")]
    public async Task Xslt4_InvalidKeywordArguments_AreAStaticError(string call) =>
        await Assert.That(Messages(Complex, $"exists({call})")).Contains("No function matches");

    [Test]
    [Arguments("")]
    [Arguments(Complex)]
    public async Task Xslt4_KeywordArguments_OfABuiltInFunctionAreAccepted(string declarations) =>
        await Assert.That(IsValid(declarations, "string-join(('a', 'b'), separator := '-') = 'a-b'")).IsTrue();

    [Test]
    public async Task Xslt4_KeywordArguments_WithAnUndeclaredPrefix_AreAStaticError() =>
        await Assert.That(Messages(Complex, "exists(zz:complex(r := 1e0))")).Contains("namespace prefix");

    [Test]
    public async Task Xslt4_KeywordArguments_OfAFunctionThatShadowsTheConstructor_AreAStaticError()
    {
        const string declarations =
            "<xsl:record-type name=\"f:a\" constructor=\"no\"><xsl:field name=\"x\"/></xsl:record-type>"
            + "<xsl:function name=\"f:a\"><xsl:param name=\"y\"/><xsl:sequence select=\"$y\"/></xsl:function>";

        await Assert.That(Messages(declarations, "exists(f:a(x := 1))")).Contains("No function matches");
    }

    [Test]
    public async Task Xslt4_ConstructorArgument_IsCheckedAgainstTheFieldType() =>
        await Assert.That(IsValid(Complex, "f:complex('x')?r = 1e0")).IsFalse();

    [Test]
    public async Task Xslt4_NameOfRecordType_IsUsableInVariableAndFunctionTypes()
    {
        const string declarations =
            Complex
            + "<xsl:variable name=\"one\" as=\"f:complex\" select=\"f:complex(1e0, 1e0)\"/>"
            + "<xsl:function name=\"f:add\" as=\"f:complex\">"
            + "<xsl:param name=\"x\" as=\"f:complex\"/><xsl:param name=\"y\" as=\"f:complex\"/>"
            + "<xsl:sequence select=\"f:complex($x?r + $y?r, $x?i + $y?i)\"/></xsl:function>";

        await Assert.That(IsValid(declarations, "f:add($one, $one)?r = 2e0")).IsTrue();
    }

    [Test]
    public async Task Xslt4_PlainMapWithTheFields_IsNotAnInstanceOfTheRecordType()
    {
        await Assert.That(IsValid(Complex, "map{'r': 1e0, 'i': 2e0} instance of f:complex")).IsFalse();
        await Assert.That(IsValid(Complex, "map{'r': 1e0, 'i': 2e0} instance of record(*)")).IsFalse();
        await Assert.That(IsValid(Complex, "f:complex(1e0, 2e0) instance of f:complex")).IsTrue();
        await Assert.That(IsValid(Complex, "f:complex(1e0, 2e0) instance of record(*)")).IsTrue();
        await Assert.That(IsValid(Complex, "f:complex(1e0, 2e0) instance of map(*)")).IsTrue();
    }

    [Test]
    public async Task Xslt4_CoerceAs_LabelsAMapAndAppliesTheInitialValues()
    {
        await Assert.That(IsValid(Complex, "(map{'r': 1e0} coerce as f:complex) instance of f:complex")).IsTrue();
        await Assert.That(IsValid(Complex, "(map{'r': 1e0} coerce as f:complex)?i = 0e0")).IsTrue();
        await Assert.That(IsValid(Complex, "(map{'i': 1e0} coerce as f:complex) instance of f:complex")).IsFalse();
        await Assert
            .That(IsValid(Complex, "(map{'r': 1e0, 'z': 1} coerce as f:complex) instance of f:complex"))
            .IsFalse();
    }

    [Test]
    public async Task Xslt4_VariableOfRecordType_CoercesAPlainMap()
    {
        const string declarations = Complex + "<xsl:variable name=\"c\" as=\"f:complex\" select=\"map{'r': 3e0}\"/>";

        await Assert.That(IsValid(declarations, "$c instance of f:complex and $c?i = 0e0 and $c?r = 3e0")).IsTrue();
    }

    [Test]
    public async Task Xslt4_RecordTypesWithTheSameFields_DoNotMatchEachOther()
    {
        const string declarations =
            "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" as=\"xs:integer\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:b\"><xsl:field name=\"x\" as=\"xs:integer\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:a(1) instance of f:a")).IsTrue();
        await Assert.That(IsValid(declarations, "f:a(1) instance of f:b")).IsFalse();
    }

    [Test]
    public async Task Xslt4_DerivedRecordType_MatchesTheBaseButNotTheReverse()
    {
        const string declarations =
            "<xsl:record-type name=\"f:point\"><xsl:field name=\"x\" as=\"xs:integer\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:point3\" extends=\"f:point\"><xsl:field name=\"z\" as=\"xs:integer\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:point3(1, 3) instance of f:point")).IsTrue();
        await Assert.That(IsValid(declarations, "f:point(1) instance of f:point3")).IsFalse();
    }

    [Test]
    public async Task Xslt4_ParameterNameOfTheConstructor_IsNotInScopeInAnInitialValueOrWhere()
    {
        const string initial =
            "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" as=\"xs:integer\"/>"
            + "<xsl:field name=\"y\" as=\"xs:integer\" select=\"$x\"/></xsl:record-type>";
        const string constraint =
            "<xsl:record-type name=\"f:b\" where=\"$n gt 0\"><xsl:field name=\"n\" as=\"xs:integer\"/></xsl:record-type>";

        await Assert.That(Messages(initial)).Contains("initial value of the field 'y'");
        await Assert.That(Messages(constraint)).Contains("where constraint");
    }

    private const string Scoped =
        "<xsl:variable name=\"ten\" as=\"xs:integer\" select=\"10\"/>"
        + "<xsl:param name=\"max\" as=\"xs:integer\" select=\"20\"/>"
        + "<xsl:function name=\"f:double\" as=\"xs:integer\"><xsl:param name=\"n\" as=\"xs:integer\"/>"
        + "<xsl:sequence select=\"$n * 2\"/></xsl:function>"
        + "<xsl:record-type name=\"f:a\" where=\"?x le $max and f:double(?x) ge $ten\">"
        + "<xsl:field name=\"x\" as=\"xs:integer\" select=\"f:double($ten) - $ten\"/></xsl:record-type>";

    [Test]
    [Arguments("f:a()?x = 10")]
    [Arguments("f:a(7)?x = 7")]
    [Arguments("(map{} coerce as f:a)?x = 10")]
    [Arguments("(map{} cast as f:a)?x = 10")]
    [Arguments("map{'x': 20} castable as f:a")]
    [Arguments("not(map{'x': 21} castable as f:a)")]
    [Arguments("not(map{'x': 1} castable as f:a)")]
    [Arguments("(function($r as f:a) { $r?x })(map{}) = 10")]
    public async Task Xslt4_InitialValueAndWhere_SeeStylesheetVariablesParametersAndFunctions(string test) =>
        await Assert.That(IsValid(Scoped, test)).IsTrue();

    [Test]
    public async Task Xslt4_InitialValue_IsEvaluatedForVariableParameterAndResultTypes()
    {
        const string declarations =
            Scoped
            + "<xsl:variable name=\"v\" as=\"f:a\" select=\"map{}\"/>"
            + "<xsl:function name=\"f:x\" as=\"xs:integer\"><xsl:param name=\"r\" as=\"f:a\"/><xsl:sequence select=\"$r?x\"/></xsl:function>"
            + "<xsl:function name=\"f:make\" as=\"f:a\"><xsl:sequence select=\"map{}\"/></xsl:function>"
            + "<xsl:function name=\"f:record\" as=\"f:a\"><xsl:record name=\"f:a\" select=\"map{}\"/></xsl:function>";

        await Assert
            .That(IsValid(declarations, "$v?x = 10 and f:x(map{}) = 10 and f:make()?x = 10 and f:record()?x = 10"))
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_FieldWithASequenceConstructor_HasTheValueOfTheConstructor()
    {
        const string declarations =
            "<xsl:variable name=\"ten\" as=\"xs:integer\" select=\"10\"/>"
            + "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" as=\"xs:integer\">"
            + "<xsl:variable name=\"one\" select=\"1\"/><xsl:sequence select=\"$ten + $one\"/></xsl:field></xsl:record-type>";

        await Assert
            .That(IsValid(declarations, "f:a()?x = 11 and f:a(2)?x = 2 and (map{} coerce as f:a)?x = 11"))
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_SequenceConstructorThatConstructsItsOwnRecord_StopsAtTheCallLimit()
    {
        const string declarations =
            "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\"><xsl:sequence select=\"f:a()\"/></xsl:field></xsl:record-type>";

        await Assert.That(IsValid(declarations, "exists(f:a())")).IsFalse();
    }

    [Test]
    public async Task Xslt4_WhereConstraint_AppliesToCoercionOfAPlainMap()
    {
        const string declarations =
            "<xsl:record-type name=\"f:positive\" where=\"?n gt 0\"><xsl:field name=\"n\" as=\"xs:integer\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "(map{'n': 2} coerce as f:positive)?n = 2")).IsTrue();
        await Assert.That(IsValid(declarations, "(map{'n': -2} coerce as f:positive)?n = -2")).IsFalse();
    }

    [Test]
    public async Task Xslt4_FieldTypeWithXPath4Syntax_IsAcceptedInTheConstructor()
    {
        const string declarations =
            "<xsl:record-type name=\"f:paint\"><xsl:field name=\"color\" as=\"enum('red', 'green')\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:paint('red')?color = 'red'")).IsTrue();
        await Assert.That(IsValid(declarations, "f:paint('blue')?color = 'blue'")).IsFalse();
    }

    [Test]
    public async Task Xslt4_FieldWithAFalseUseWhen_IsNotPartOfTheRecordType()
    {
        const string declarations =
            "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" as=\"xs:integer\"/>"
            + "<xsl:field name=\"y\" as=\"xs:integer\" use-when=\"false()\"/>"
            + "<xsl:field name=\"z\" as=\"xs:integer\" use-when=\"true()\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:a(1, 2)?z = 2")).IsTrue();
        await Assert.That(IsValid(declarations, "empty(f:a(1, 2)?y)")).IsFalse();
        await Assert.That(Messages(declarations, "exists(f:a(1, 2, 3))")).Contains("f:a");
    }

    [Test]
    public async Task Xslt4_RedeclaredFieldWithATypeThatIsNoSubtype_IsRejected()
    {
        const string declarations =
            "<xsl:record-type name=\"f:b\"><xsl:field name=\"k\" as=\"xs:integer\" fixed=\"yes\" select=\"1\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:a\" extends=\"f:b\"><xsl:field name=\"k\" as=\"xs:string\" fixed=\"yes\" select=\"'x'\"/></xsl:record-type>";

        await Assert.That(Messages(declarations)).Contains("XTSE4055");
    }

    [Test]
    public async Task Xslt4_RedeclaredFieldWithASubtype_IsAccepted()
    {
        const string declarations =
            "<xsl:record-type name=\"f:b\"><xsl:field name=\"k\" as=\"xs:decimal\" fixed=\"yes\" select=\"1.5\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:a\" extends=\"f:b\"><xsl:field name=\"k\" as=\"xs:integer\" fixed=\"yes\" select=\"1\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:a()?k = 1")).IsTrue();
    }

    [Test]
    public async Task Xslt4_VariableOfRecordType_RejectsAMapThatDoesNotMatch()
    {
        const string declarations =
            Complex + "<xsl:variable name=\"bad\" as=\"f:complex\" select=\"map{'r': 'a', 'i': 1e0}\"/>";

        await Assert.That(IsValid(declarations, "exists($bad)")).IsFalse();
    }

    [Test]
    public async Task Xslt4_ConstructorNo_DeclaresNoConstructorFunction()
    {
        const string declarations =
            "<xsl:record-type name=\"f:pair\" constructor=\"no\"><xsl:field name=\"a\"/><xsl:field name=\"b\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "(map{'a': 1, 'b': 2} coerce as f:pair) instance of f:pair")).IsTrue();
        await Assert.That(Messages(declarations, "exists(f:pair(1, 2))")).Contains("f:pair");
    }

    [Test]
    public async Task Xslt4_FieldWithoutAs_HasTheTypeItemStar() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:record-type name=\"f:bag\"><xsl:field name=\"items\"/></xsl:record-type>",
                    "count(f:bag((1, 2, 3))?items) = 3"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_FixedField_IsNoConstructorParameterAndKeepsItsValue()
    {
        const string declarations =
            "<xsl:record-type name=\"f:tagged\"><xsl:field name=\"v\" as=\"xs:integer\"/>"
            + "<xsl:field name=\"kind\" as=\"xs:string\" fixed=\"yes\" select=\"'tag'\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:tagged(7)?kind = 'tag' and f:tagged(7)?v = 7")).IsTrue();
        await Assert.That(Messages(declarations, "exists(f:tagged(7, 'x'))")).Contains("f:tagged");
    }

    [Test]
    public async Task Xslt4_ExtendedRecordType_AddsTheFieldsToTheBase()
    {
        const string declarations =
            "<xsl:record-type name=\"f:point\"><xsl:field name=\"x\" as=\"xs:integer\"/><xsl:field name=\"y\" as=\"xs:integer\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:point3\" extends=\"f:point\"><xsl:field name=\"z\" as=\"xs:integer\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:point3(1, 2, 3)?z = 3 and f:point3(1, 2, 3)?x = 1")).IsTrue();
        await Assert
            .That(IsValid(declarations, "(map{'x': 1, 'y': 2, 'z': 3} coerce as f:point3) instance of f:point3"))
            .IsTrue();
        await Assert
            .That(IsValid(declarations, "(map{'x': 1, 'y': 2} coerce as f:point3) instance of f:point3"))
            .IsFalse();
    }

    [Test]
    public async Task Xslt4_ExtendedRecordType_RedeclaresAFixedFieldInPlace()
    {
        const string declarations =
            "<xsl:record-type name=\"f:shape\"><xsl:field name=\"kind\" as=\"xs:string\" fixed=\"yes\" select=\"'shape'\"/>"
            + "<xsl:field name=\"size\" as=\"xs:integer\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:square\" extends=\"f:shape\">"
            + "<xsl:field name=\"kind\" as=\"xs:string\" fixed=\"yes\" select=\"'square'\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:square(4)?kind = 'square' and f:square(4)?size = 4")).IsTrue();
        await Assert.That(IsValid(declarations, "f:shape(4)?kind = 'shape'")).IsTrue();
    }

    [Test]
    public async Task Xslt4_WhereConstraint_AcceptsAndRejectsInstances()
    {
        const string declarations =
            "<xsl:record-type name=\"f:positive\" where=\"?n gt 0\"><xsl:field name=\"n\" as=\"xs:integer\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:positive(1)?n = 1")).IsTrue();
        await Assert.That(IsValid(declarations, "f:positive(-1)?n = -1")).IsFalse();

        var result = Validate(Build(Schema("xslt4", declarations, "f:positive(-1)?n = -1")), "<doc/>");
        await Assert
            .That(result.Issues.Any(i => i.Message.Contains("integrity constraint", StringComparison.Ordinal)))
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_WhereConstraintOfTheBase_AppliesToTheExtendedRecordType()
    {
        const string declarations =
            "<xsl:record-type name=\"f:positive\" where=\"?n gt 0\"><xsl:field name=\"n\" as=\"xs:integer\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:small\" extends=\"f:positive\" where=\"?n lt 10\"/>";

        await Assert.That(IsValid(declarations, "f:small(5)?n = 5")).IsTrue();
        await Assert.That(IsValid(declarations, "f:small(50)?n = 50")).IsFalse();
        await Assert.That(IsValid(declarations, "f:small(-5)?n = -5")).IsFalse();
    }

    [Test]
    public async Task Xslt4_RecordTypeMayUseAnotherNamedType()
    {
        const string declarations =
            "<xsl:item-type name=\"f:color\" as=\"enum('red', 'green')\"/>"
            + "<xsl:record-type name=\"f:paint\"><xsl:field name=\"color\" as=\"f:color\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:paint('red')?color = 'red'")).IsTrue();
        await Assert.That(IsValid(declarations, "f:paint('blue')?color = 'blue'")).IsFalse();
    }

    [Test]
    public async Task Xslt4_VisibilityPublic_IsAccepted() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:record-type name=\"f:p\" visibility=\"public\"><xsl:field name=\"a\"/></xsl:record-type>",
                    "f:p(1)?a = 1"
                )
            )
            .IsTrue();

    [Test]
    [Arguments(
        "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\"/><xsl:field name=\"x\"/></xsl:record-type>",
        "XTSE4050"
    )]
    [Arguments(
        "<xsl:record-type name=\"f:a\" extends=\"f:nope\"><xsl:field name=\"x\"/></xsl:record-type>",
        "XTSE4055"
    )]
    [Arguments(
        "<xsl:item-type name=\"f:b\" as=\"xs:string\"/><xsl:record-type name=\"f:a\" extends=\"f:b\"/>",
        "XTSE4055"
    )]
    [Arguments(
        "<xsl:record-type name=\"f:a\" extends=\"f:b\"/><xsl:record-type name=\"f:b\" extends=\"f:a\"/>",
        "XTSE4055"
    )]
    [Arguments("<xsl:record-type name=\"f:a\" extends=\"f:a\"/>", "XTSE4055")]
    [Arguments(
        "<xsl:record-type name=\"f:b\"><xsl:field name=\"x\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:a\" extends=\"f:b\"><xsl:field name=\"x\"/></xsl:record-type>",
        "XTSE4055"
    )]
    [Arguments("<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" fixed=\"yes\"/></xsl:record-type>", "fixed field")]
    [Arguments(
        "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" select=\"1\">2</xsl:field></xsl:record-type>",
        "select"
    )]
    [Arguments("<xsl:record-type name=\"f:a\"><xsl:field as=\"xs:string\"/></xsl:record-type>", "no name attribute")]
    [Arguments("<xsl:record-type name=\"f:a\"><xsl:field name=\"1x\"/></xsl:record-type>", "NCName")]
    [Arguments(
        "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" as=\"xs:\"/></xsl:record-type>",
        "not a sequence type"
    )]
    [Arguments("<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" fixed=\"maybe\"/></xsl:record-type>", "fixed")]
    [Arguments("<xsl:record-type name=\"f:a\" constructor=\"maybe\"/>", "constructor")]
    [Arguments("<xsl:record-type name=\"f:a\" visibility=\"final\"/>", "visibility")]
    [Arguments("<xsl:record-type name=\"f:a\" where=\"(\"/>", "where")]
    [Arguments("<xsl:record-type/>", "no name attribute")]
    [Arguments("<xsl:record-type name=\"xs:mine\"/>", "reserved namespace")]
    [Arguments("<xsl:record-type name=\"nope:a\"/>", "not bound")]
    [Arguments("<xsl:record-type name=\"f:a\"/><xsl:item-type name=\"f:a\" as=\"xs:string\"/>", "XTSE4030")]
    [Arguments("<xsl:record-type name=\"f:a\"><xsl:field name=\"x\"/><xsl:other/></xsl:record-type>", "xsl:other")]
    public async Task Xslt4_InvalidDeclaration_IsRejectedWithAnErrorThatNamesTheProblem(
        string declarations,
        string mention
    ) => await Assert.That(Messages(declarations)).Contains(mention);

    [Test]
    public async Task Xslt4_RecordThatRefersToItself_IsALinkedList()
    {
        const string declarations =
            "<xsl:record-type name=\"f:node\"><xsl:field name=\"value\" as=\"xs:integer\"/>"
            + "<xsl:field name=\"next\" as=\"f:node?\" select=\"()\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:node(1, f:node(2))?next?value = 2")).IsTrue();
        await Assert.That(IsValid(declarations, "f:node(1, map{'value': 2})?next?value = 2")).IsTrue();
        await Assert.That(IsValid(declarations, "f:node(1, 'x')?value = 1")).IsFalse();
    }

    [Test]
    public async Task Xslt4_ConstructorThatCollidesWithAFunction_IsRejectedAsADuplicate()
    {
        const string declarations =
            Complex
            + "<xsl:function name=\"f:complex\" as=\"item()*\"><xsl:param name=\"r\"/><xsl:param name=\"i\"/>"
            + "<xsl:sequence select=\"1\"/></xsl:function>";

        await Assert.That(Messages(declarations)).Contains("declared more than once");
    }

    [Test]
    public async Task Xslt4_RecordTypeInASequenceConstructor_IsMisplaced()
    {
        const string declarations =
            "<xsl:function name=\"f:run\" as=\"item()*\"><xsl:record-type name=\"f:a\"/></xsl:function>";

        await Assert
            .That(Messages(declarations))
            .Contains("The XSLT element 'xsl:record-type' is not allowed as an instruction");
    }

    [Test]
    public async Task Xslt3_RecordType_IsRejectedWithAnErrorThatNamesIt()
    {
        var failure = BuildFailure(Schema("xslt3", Complex, "true()"));

        await Assert
            .That(
                failure.Issues.Any(i =>
                    i.Message.Contains("The XSLT element 'xsl:record-type' is not supported.", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task Xslt4_BaseRecordTypeOfAnImportedModule_KeepsItsOwnPrefixes()
    {
        // The module binds n to the schema namespace and the principal binds n to something else; the inherited field type means xs:integer.
        const string lib =
            "<xsl:stylesheet version=\"4.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\" xmlns:f=\"urn:f\" xmlns:n=\"http://www.w3.org/2001/XMLSchema\">"
            + "<xsl:record-type name=\"f:base\"><xsl:field name=\"x\" as=\"n:integer\"/></xsl:record-type></xsl:stylesheet>";
        var schema = Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:import href=\"lib.xsl\"/>"
                + "<xsl:record-type name=\"f:derived\" extends=\"f:base\"><xsl:field name=\"y\" as=\"xs:string\"/></xsl:record-type>"
                + "<pattern id=\"p\"><rule context=\"doc\"><assert test=\"f:derived(1, 'a')?x = 1 and f:derived(1, 'a') instance of f:base\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"xslt4\" schematronEdition=\"2025\" {Xsl} xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" xmlns:n=\"urn:other\""
        );
        var resolver = new InMemoryResourceResolver();
        _ = resolver.Add("file:///lib.xsl", Encoding.UTF8.GetBytes(lib));
        var validator = Builder(schema).WithResolver(resolver).BuildNow();

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsTrue();
    }

    [Test]
    public async Task Xslt4_FieldTypeWithAnUnknownName_IsRejectedAtTheConstructor() =>
        await Assert
            .That(Messages("<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" as=\"f:nothing\"/></xsl:record-type>"))
            .Contains("field 'x'");

    [Test]
    public async Task Xslt4_ExtendsWithAnUnboundPrefix_IsRejected() =>
        await Assert.That(Messages("<xsl:record-type name=\"f:a\" extends=\"nope:b\"/>")).Contains("not bound");

    [Test]
    public async Task Xslt4_ExtendsWithAnExpandedName_ResolvesTheBase()
    {
        const string declarations =
            "<xsl:record-type name=\"Q{urn:f}b\"><xsl:field name=\"x\" as=\"xs:integer\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:a\" extends=\"Q{urn:f}b\"/>";

        await Assert.That(IsValid(declarations, "f:a(1) instance of f:b")).IsTrue();
    }

    [Test]
    public async Task Xslt4_ExtendsWithAnInvalidName_IsRejected() =>
        await Assert.That(Messages("<xsl:record-type name=\"f:a\" extends=\"1 2\"/>")).Contains("not an EQName");

    [Test]
    public async Task Xslt4_BooleanFlagsAcceptTrueFalseOneAndZero()
    {
        const string declarations =
            "<xsl:record-type name=\"f:a\" constructor=\"true\"><xsl:field name=\"x\" as=\"xs:integer\"/>"
            + "<xsl:field name=\"k\" as=\"xs:integer\" fixed=\"1\" select=\"5\"/>"
            + "<xsl:field name=\"j\" as=\"xs:integer\" fixed=\"0\" select=\"6\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:b\" constructor=\"false\"/>";

        await Assert.That(IsValid(declarations, "f:a(1, 2)?k = 5 and f:a(1, 2)?j = 2")).IsTrue();
        await Assert.That(Messages(declarations, "exists(f:b())")).Contains("f:b");
    }

    [Test]
    public async Task Xslt4_CommentsAndWhitespaceInTheDeclaration_AreIgnored() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:record-type name=\"f:a\">\n  <!-- c --><xsl:field name=\"x\"/>\n</xsl:record-type>",
                    "f:a(1)?x = 1"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_TextInTheDeclaration_IsRejected() =>
        await Assert
            .That(Messages("<xsl:record-type name=\"f:a\">text<xsl:field name=\"x\"/></xsl:record-type>"))
            .Contains("text content");

    [Test]
    public async Task Xslt4_FieldWithAnInvalidSelect_IsRejected() =>
        await Assert
            .That(Messages("<xsl:record-type name=\"f:a\"><xsl:field name=\"x\" select=\"(\"/></xsl:record-type>"))
            .Contains("select");

    [Test]
    public async Task Xslt4_RedeclaredFieldWithoutAType_InheritsTheTypeOfTheBase()
    {
        const string declarations =
            "<xsl:record-type name=\"f:b\"><xsl:field name=\"k\" as=\"xs:integer\" fixed=\"yes\" select=\"1\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:a\" extends=\"f:b\"><xsl:field name=\"k\" fixed=\"yes\" select=\"2\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "f:a()?k = 2")).IsTrue();
    }

    [Test]
    public async Task Xslt4_DerivedRecordTypeOfAFailedBase_ReportsOnlyTheBase()
    {
        const string declarations =
            "<xsl:record-type name=\"f:b\" extends=\"f:nope\"/><xsl:record-type name=\"f:a\" extends=\"f:b\"/>";

        await Assert.That(Messages(declarations)).Contains("urn:f}nope");
    }

    [Test]
    public async Task Xslt4_RedeclaredFieldWithAnInvalidType_IsRejected()
    {
        const string declarations =
            "<xsl:record-type name=\"f:b\"><xsl:field name=\"k\" as=\"xs:integer\" fixed=\"yes\" select=\"1\"/></xsl:record-type>"
            + "<xsl:record-type name=\"f:a\" extends=\"f:b\"><xsl:field name=\"k\" as=\"f:nothing\" fixed=\"yes\" select=\"1\"/></xsl:record-type>";

        await Assert.That(Messages(declarations)).Contains("XTSE4055");
    }

    [Test]
    public async Task Xslt4_ConstructorOfARecordWithOnlyFixedFields_TakesNoArguments() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:record-type name=\"f:c\"><xsl:field name=\"k\" fixed=\"yes\" select=\"3\"/></xsl:record-type>",
                    "f:c()?k = 3"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_WhereConstraintThatRaisesAnError_RaisesIt()
    {
        const string declarations =
            "<xsl:record-type name=\"f:a\" where=\"error()\"><xsl:field name=\"x\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "exists(f:a(1))")).IsFalse();
    }

    [Test]
    public async Task Xslt4_InitialValueThatRaisesAnError_RaisesItWhenUsed()
    {
        const string declarations =
            "<xsl:record-type name=\"f:a\"><xsl:field name=\"x\"/><xsl:field name=\"y\" select=\"error()\"/></xsl:record-type>";

        await Assert.That(IsValid(declarations, "exists(f:a(1))")).IsFalse();
        await Assert.That(IsValid(declarations, "exists(f:a(1, 2))")).IsTrue();
    }
}
