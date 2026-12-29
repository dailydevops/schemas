namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Diagnostics;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:array</c> and <c>xsl:array-member</c> under <c>xslt4</c> (XSLT 4.0 draft, section "Array Construction", pinned at commit
/// f0c99407a0db5b0f23fe892f2c6a66602aaece49): the real XPath evaluator and the public builder. <c>xsl:array-member</c> returns a root JNode and
/// is only valid below <c>xsl:array</c>.
/// </summary>
public class ArrayTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";

    private static string Schema(string binding, string declaration, string test) =>
        Wrap(
            "<ns prefix=\"array\" uri=\"http://www.w3.org/2005/xpath-functions/array\"/>"
                + declaration
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl}"
        );

    private static string Variable(string array) => $"<xsl:variable name=\"a\" as=\"item()*\">{array}</xsl:variable>";

    private static async Task AssertHolds(string array, string test)
    {
        var validator = Build(Schema("xslt4", Variable(array), test));

        var result = Validate(validator, "<doc/>");

        await Assert.That(result.IsValid).IsTrue().Because(Describe(result));
    }

    [Test]
    public async Task Array_Select_HasOneMemberPerItem() =>
        await AssertHolds(
            "<xsl:array select=\"'Mon', 'Tue', 'Wed'\"/>",
            "array:size($a) = 3 and array:get($a, 2) = 'Tue' and $a instance of array(*)"
        );

    [Test]
    public async Task Array_Empty_HasNoMembers() => await AssertHolds("<xsl:array/>", "array:size($a) = 0");

    [Test]
    public async Task Array_Content_HasOneMemberPerItem() =>
        await AssertHolds(
            "<xsl:array><xsl:sequence select=\"4, 5\"/><xsl:sequence select=\"6\"/></xsl:array>",
            "array:size($a) = 3 and array:get($a, 3) = 6"
        );

    [Test]
    public async Task Array_ForEachWithSelect_HasOneMemberPerItemOfTheSequence() =>
        await AssertHolds(
            "<xsl:array for-each=\"1 to 3\" select=\"(., . * 10)\"/>",
            "array:size($a) = 3 and count(array:get($a, 2)) = 2 and array:get($a, 2)[2] = 20"
        );

    [Test]
    public async Task Array_ForEachWithContent_RunsTheConstructorOncePerItemWithTheFocus() =>
        await AssertHolds(
            "<xsl:array for-each=\"5 to 7\"><xsl:sequence select=\"position(), last(), .\"/></xsl:array>",
            "array:size($a) = 3 and string-join(for $i in array:get($a, 3) return string($i), ',') = '3,3,7'"
        );

    [Test]
    public async Task Array_ForEachWithEmptyResult_HasAnEmptyMember() =>
        await AssertHolds(
            "<xsl:array for-each=\"1 to 2\" select=\"()\"/>",
            "array:size($a) = 2 and empty(array:get($a, 1))"
        );

    [Test]
    public async Task ArrayMember_Children_AreTheMembersWithTheirSequences() =>
        await AssertHolds(
            "<xsl:array><xsl:array-member select=\"1\"/><xsl:array-member select=\"1, 2\"/><xsl:array-member/></xsl:array>",
            "array:size($a) = 3 and count(array:get($a, 2)) = 2 and empty(array:get($a, 3))"
        );

    [Test]
    public async Task ArrayMember_Content_IsTheSequenceOfTheMember() =>
        await AssertHolds(
            "<xsl:array><xsl:array-member><xsl:sequence select=\"8, 9\"/></xsl:array-member></xsl:array>",
            "array:size($a) = 1 and count(array:get($a, 1)) = 2 and array:get($a, 1)[2] = 9"
        );

    [Test]
    public async Task ArrayMember_BelowForEach_IsAMemberOfTheArray() =>
        await AssertHolds(
            "<xsl:array><xsl:for-each select=\"1 to 2\"><xsl:array-member select=\".\" /></xsl:for-each><xsl:sequence select=\"'end'\"/></xsl:array>",
            "array:size($a) = 3 and array:get($a, 3) = 'end'"
        );

    [Test]
    public async Task ArrayMember_WithForEach_IsTheWholeMember() =>
        await AssertHolds(
            "<xsl:array for-each=\"1 to 2\"><xsl:array-member select=\".\" /></xsl:array>",
            "array:size($a) = 2 and array:get($a, 2) = 2"
        );

    [Test]
    public async Task ArrayMember_ArraySelectedAsAnItem_StaysOneMember() =>
        await AssertHolds(
            "<xsl:array><xsl:array-member select=\"[1, 2]\"/><xsl:sequence select=\"[3]\"/></xsl:array>",
            "array:size($a) = 2 and array:size(array:get($a, 1)) = 2 and array:size(array:get($a, 2)) = 1"
        );

    [Test]
    public async Task Array_SelectOfJNodes_HasTheValuesOfTheJNodesAsMembers() =>
        await AssertHolds(
            "<xsl:array select=\"jtree(['a', 'b'])/child::*\"/>",
            "array:size($a) = 2 and array:get($a, 1) = 'a' and array:get($a, 2) = 'b' and not(array:get($a, 1) instance of jnode())"
        );

    [Test]
    public async Task Array_ContentOfJNodes_HasTheValuesOfTheJNodesAsMembers() =>
        await AssertHolds(
            "<xsl:array><xsl:sequence select=\"jtree([[1, 2], 3])/child::*\"/></xsl:array>",
            "array:size($a) = 2 and array:get($a, 1) instance of array(*) and array:size(array:get($a, 1)) = 2 and not(array:get($a, 2) instance of jnode())"
        );

    [Test]
    public async Task Array_ForEachMemberOfOneJNode_IsTheValueOfTheJNode() =>
        await AssertHolds(
            "<xsl:array for-each=\"1 to 2\" select=\"jtree([10, 20])/child::*[. = 10 * current()]\"/>",
            "array:size($a) = 2 and array:get($a, 1) instance of xs:integer and array:get($a, 2) = 20"
        );

    [Test]
    public async Task Array_ForEachMemberMixingAMemberInstructionWithItems_IsXtte4060()
    {
        var validator = Build(
            Schema(
                "xslt4",
                Variable(
                    "<xsl:array for-each=\"1 to 2\"><xsl:array-member select=\"1\"/><xsl:sequence select=\"2\"/></xsl:array>"
                ),
                "exists($a)"
            )
        );

        var result = Validate(validator, "<doc/>");

        await Assert
            .That(result.Issues.Any(issue => issue.Constraint == "XTTE4060"))
            .IsTrue()
            .Because(Describe(result));
    }

    [Test]
    public async Task Array_ForEachMemberOfSeveralMemberInstructions_IsXtte4060()
    {
        var validator = Build(
            Schema(
                "xslt4",
                Variable(
                    "<xsl:array for-each=\"1 to 2\"><xsl:array-member select=\"1\"/><xsl:array-member select=\"2\"/></xsl:array>"
                ),
                "exists($a)"
            )
        );

        var result = Validate(validator, "<doc/>");

        await Assert
            .That(result.Issues.Any(issue => issue.Constraint == "XTTE4060"))
            .IsTrue()
            .Because(Describe(result));
    }

    [Test]
    public async Task Array_ContentThatBuildsNodes_HasTheNodesAsMembers() =>
        await AssertHolds(
            "<xsl:array><xsl:element name=\"e\"/><xsl:array-member><xsl:element name=\"f\"/></xsl:array-member></xsl:array>",
            "array:size($a) = 2 and array:get($a, 2) instance of element()"
        );

    [Test]
    public async Task Array_NestedInAnArray_IsOneMember() =>
        await AssertHolds(
            "<xsl:array><xsl:array select=\"1, 2\"/><xsl:array-member><xsl:array select=\"3\"/></xsl:array-member></xsl:array>",
            "array:size($a) = 2 and array:size(array:get($a, 1)) = 2 and array:size(array:get($a, 2)) = 1"
        );

    [Test]
    public async Task ArrayMember_BelowTryAndChoose_IsAMemberOfTheArray() =>
        await AssertHolds(
            "<xsl:array><xsl:try><xsl:choose><xsl:when test=\"true()\"><xsl:array-member select=\"1, 2\"/></xsl:when>"
                + "<xsl:otherwise><xsl:array-member select=\"0\"/></xsl:otherwise></xsl:choose><xsl:catch><xsl:array-member select=\"9\"/></xsl:catch></xsl:try></xsl:array>",
            "array:size($a) = 1 and count(array:get($a, 1)) = 2"
        );

    [Test]
    [Arguments("<xsl:array select=\"1 +\"/>")]
    [Arguments("<xsl:array for-each=\"1 +\"/>")]
    [Arguments("<xsl:array for-each=\"1\" select=\"1 +\"/>")]
    [Arguments("<xsl:array><xsl:array-member select=\"1 +\"/></xsl:array>")]
    [Arguments("<xsl:array><xsl:array-member><xsl:sequence select=\"1 +\"/></xsl:array-member></xsl:array>")]
    public async Task Array_InvalidExpression_FailsTheBuild(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var failure = Capture(() => _ = Build(Schema("xslt4", Variable(content), "true()")));

        await Assert.That(failure.Issues).IsNotEmpty();
    }

    [Test]
    public async Task Array_EvaluationError_IsReportedAtRun()
    {
        var validator = Build(Schema("xslt4", Variable("<xsl:array select=\"error()\"/>"), "exists($a)"));

        var result = Validate(validator, "<doc/>");

        await Assert.That(result.IsValid).IsFalse();
    }

    [Test]
    [Arguments("<xsl:array for-each=\"error()\"/>")]
    [Arguments("<xsl:array for-each=\"1\" select=\"error()\"/>")]
    [Arguments("<xsl:array><xsl:array-member select=\"error()\"/></xsl:array>")]
    [Arguments("<xsl:array><xsl:array-member><xsl:sequence select=\"error()\"/></xsl:array-member></xsl:array>")]
    [Arguments("<xsl:array for-each=\"1\"><xsl:sequence select=\"error()\"/></xsl:array>")]
    public async Task Array_ErrorInAnExpression_IsReportedAtRun(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var validator = Build(Schema("xslt4", Variable(content), "exists($a)"));

        var result = Validate(validator, "<doc/>");

        await Assert.That(result.IsValid).IsFalse().Because(content);
    }

    [Test]
    public async Task Array_SelectAndContent_IsRejectedWithXtse3185()
    {
        var failure = Capture(() =>
            _ = Build(
                Schema("xslt4", Variable("<xsl:array select=\"1\"><xsl:sequence select=\"2\"/></xsl:array>"), "true()")
            )
        );

        await Assert.That(failure.Issues[0].Constraint).IsEqualTo("XTSE3185");
    }

    [Test]
    public async Task ArrayMember_SelectAndContent_IsRejectedWithXtse3185()
    {
        var failure = Capture(() =>
            _ = Build(
                Schema(
                    "xslt4",
                    Variable(
                        "<xsl:array><xsl:array-member select=\"1\"><xsl:sequence select=\"2\"/></xsl:array-member></xsl:array>"
                    ),
                    "true()"
                )
            )
        );

        await Assert.That(failure.Issues[0].Constraint).IsEqualTo("XTSE3185");
    }

    [Test]
    [Arguments("<xsl:array-member select=\"1\"/>")]
    [Arguments("<xsl:sequence select=\"1\"/><xsl:array-member select=\"1\"/>")]
    [Arguments("<xsl:array><xsl:variable name=\"v\"><xsl:array-member select=\"1\"/></xsl:variable></xsl:array>")]
    [Arguments("<xsl:array select=\"1\"/><xsl:array-member select=\"1\"/>")]
    public async Task ArrayMember_OutsideArray_IsRejectedAsMisplaced(string content)
    {
        ArgumentNullException.ThrowIfNull(content);

        var failure = Capture(() => _ = Build(Schema("xslt4", Variable(content), "true()")));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.ElementMisplaced);
        await Assert.That(failure.Issues[0].Constraint).IsEqualTo("XTSE0010");
        await Assert
            .That(failure.Issues[0].Message)
            .IsEqualTo("The xsl:array-member element is only allowed inside xsl:array.");
    }

    [Test]
    [Arguments("array", "<xsl:array select=\"1\"/>")]
    [Arguments("array-member", "<xsl:array-member select=\"1\"/>")]
    public async Task Xslt3_ArrayInstructions_AreRejectedWithAnErrorThatNamesThem(string name, string content)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(content);

        var failure = Capture(() => _ = Build(Schema("xslt3", Variable(content), "true()")));

        await Assert.That(failure.Issues[0].Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
        await Assert.That(failure.Issues[0].Message).IsEqualTo($"The XSLT element 'xsl:{name}' is not supported.");
    }
}
