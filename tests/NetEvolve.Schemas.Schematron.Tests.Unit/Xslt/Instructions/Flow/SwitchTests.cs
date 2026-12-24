namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Flow;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// <c>xsl:switch</c> under the <c>xslt4</c> binding (XSLT 4.0 draft, section "Conditional processing", #2882, design #51). Under
/// <c>xslt3</c> the element stays unsupported.
/// </summary>
public class SwitchTests
{
    private const string Xsl = "xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"";
    private const string Namespaces = "xmlns:f=\"urn:f\" xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private const string Months =
        "<xsl:switch select=\"$n\">"
        + "<xsl:when test=\"1\" select=\"'one'\"/>"
        + "<xsl:when test=\"2, 3\" select=\"'few'\"/>"
        + "<xsl:when test=\"4\"><xsl:sequence select=\"'four'\"/></xsl:when>"
        + "<xsl:otherwise select=\"'many'\"/>"
        + "</xsl:switch>";

    private static string Schema(string binding, string body, string test) =>
        Wrap(
            "<ns prefix=\"f\" uri=\"urn:f\"/><ns prefix=\"xs\" uri=\"http://www.w3.org/2001/XMLSchema\"/>"
                + "<xsl:function name=\"f:pick\" as=\"xs:string*\"><xsl:param name=\"n\"/>"
                + body
                + "</xsl:function>"
                + $"<pattern id=\"p\"><rule context=\"doc\"><assert test=\"{test}\">Failed.</assert></rule></pattern>",
            $" queryBinding=\"{binding}\" schematronEdition=\"2025\" {Xsl} {Namespaces}"
        );

    private static bool IsValid(string body, string test) =>
        Validate(Build(Schema("xslt4", body, test)), "<doc/>").IsValid;

    [Test]
    [Arguments(1, "one")]
    [Arguments(2, "few")]
    [Arguments(3, "few")]
    [Arguments(4, "four")]
    [Arguments(9, "many")]
    public async Task Xslt4_Switch_SelectsTheBranchWhoseTestEqualsTheSelector(int value, string expected) =>
        await Assert.That(IsValid(Months, $"f:pick({value}) = '{expected}'")).IsTrue();

    [Test]
    public async Task Xslt4_Switch_ComparesWithTheRulesOfTheEqualsOperator() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:switch select=\"1.0e0\"><xsl:when test=\"1\" select=\"'a'\"/></xsl:switch>",
                    "f:pick(0) = 'a'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Switch_WithoutMatchAndWithoutOtherwise_ReturnsTheEmptySequence() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:switch select=\"$n\"><xsl:when test=\"2\" select=\"'a'\"/></xsl:switch>",
                    "empty(f:pick(1))"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Switch_WhenWithoutSelectAndContent_ReturnsTheEmptySequence() =>
        await Assert
            .That(IsValid("<xsl:switch select=\"$n\"><xsl:when test=\"1\"/></xsl:switch>", "empty(f:pick(1))"))
            .IsTrue();

    [Test]
    public async Task Xslt4_Switch_EvaluatesOnlyTheFirstSatisfiedBranch() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:switch select=\"$n\"><xsl:when test=\"1\" select=\"'a'\"/>"
                        + "<xsl:when test=\"error()\" select=\"error()\"/><xsl:otherwise select=\"error()\"/></xsl:switch>",
                    "f:pick(1) = 'a'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Switch_TestCanReadTheVariablesInScope() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:variable name=\"k\" select=\"7\"/><xsl:switch select=\"$n\">"
                        + "<xsl:when test=\"$k\" select=\"'seven'\"/></xsl:switch>",
                    "f:pick(7) = 'seven'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Switch_NestedSwitchesKeepTheirOwnSelector() =>
        await Assert
            .That(
                IsValid(
                    "<xsl:switch select=\"$n\"><xsl:when test=\"1\">"
                        + "<xsl:switch select=\"2\"><xsl:when test=\"1\" select=\"'x'\"/><xsl:when test=\"2\" select=\"'y'\"/></xsl:switch>"
                        + "</xsl:when><xsl:otherwise select=\"'z'\"/></xsl:switch>",
                    "f:pick(1) = 'y' and f:pick(5) = 'z'"
                )
            )
            .IsTrue();

    [Test]
    public async Task Xslt4_Switch_SelectorWithMoreThanOneItem_IsNotValid()
    {
        var validator = Build(
            Schema(
                "xslt4",
                "<xsl:switch select=\"(1, 2)\"><xsl:when test=\"1\" select=\"'a'\"/></xsl:switch>",
                "f:pick(1) = 'a'"
            )
        );

        await Assert.That(Validate(validator, "<doc/>").IsValid).IsFalse();
    }

    [Test]
    [Arguments("<xsl:switch><xsl:when test=\"1\"/></xsl:switch>", "select")]
    [Arguments("<xsl:switch select=\"$n\"/>", "xsl:when")]
    [Arguments("<xsl:switch select=\"$n\"><xsl:otherwise/></xsl:switch>", "xsl:when")]
    [Arguments("<xsl:switch select=\"$n\"><xsl:when/></xsl:switch>", "test")]
    [Arguments(
        "<xsl:switch select=\"$n\"><xsl:when test=\"1\" select=\"1\"><xsl:sequence select=\"2\"/></xsl:when></xsl:switch>",
        "select"
    )]
    [Arguments(
        "<xsl:switch select=\"$n\"><xsl:when test=\"1\"/><xsl:otherwise select=\"1\"><xsl:sequence select=\"2\"/></xsl:otherwise></xsl:switch>",
        "select"
    )]
    [Arguments("<xsl:switch select=\"$n\"><xsl:otherwise/><xsl:when test=\"1\"/></xsl:switch>", "xsl:otherwise")]
    [Arguments(
        "<xsl:switch select=\"$n\"><xsl:when test=\"1\"/><xsl:otherwise/><xsl:otherwise/></xsl:switch>",
        "xsl:otherwise"
    )]
    [Arguments(
        "<xsl:switch select=\"$n\"><xsl:when test=\"1\"/><xsl:sequence select=\"1\"/></xsl:switch>",
        "xsl:switch"
    )]
    [Arguments("<xsl:switch select=\"1 +\"><xsl:when test=\"1\"/></xsl:switch>", "")]
    [Arguments("<xsl:switch select=\"$n\"><xsl:when test=\"1 +\"/></xsl:switch>", "")]
    public async Task Xslt4_Switch_WithInvalidStructure_IsRejected(string body, string mention)
    {
        var failure = BuildFailure(Schema("xslt4", body, "f:pick(1) = 'a'"));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
        await Assert.That(failure.Issues.Any(i => i.Message.Contains(mention, StringComparison.Ordinal))).IsTrue();
    }

    [Test]
    public async Task Xslt3_Switch_IsRejectedWithAnErrorThatNamesIt()
    {
        var failure = BuildFailure(Schema("xslt3", Months, "f:pick(1) = 'one'"));

        await Assert
            .That(
                failure.Issues.Any(i =>
                    i.Message.Contains("The XSLT element 'xsl:switch' is not supported.", StringComparison.Ordinal)
                )
            )
            .IsTrue();
    }

    [Test]
    public async Task Xslt3_SwitchWithFallback_IsStillReplacedByTheFallback() =>
        await Assert
            .That(
                Validate(
                    Build(
                        Schema(
                            "xslt3",
                            "<xsl:switch select=\"$n\"><xsl:when test=\"1\" select=\"'a'\"/>"
                                + "<xsl:fallback><xsl:sequence select=\"'fb'\"/></xsl:fallback></xsl:switch>",
                            "f:pick(1) = 'fb'"
                        )
                    ),
                    "<doc/>"
                ).IsValid
            )
            .IsTrue();
}
