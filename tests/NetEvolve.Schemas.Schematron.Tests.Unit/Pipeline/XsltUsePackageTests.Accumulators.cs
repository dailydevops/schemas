namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>An <c>xsl:accumulator</c> of a used package is private to it (XSLT 3.0, 18.2.8): no using module reads or overrides it (#2344, #2617).</summary>
public partial class XsltUsePackageTests
{
    private static string AccumulatorOf(string step) =>
        $"<xsl:accumulator name=\"c\" initial-value=\"0\"><xsl:accumulator-rule match=\"a\" select=\"$value + {step}\"/></xsl:accumulator>";

    private const string ReadAccumulator = "$x/accumulator-after('c')";

    [Test]
    public async Task AccumulatorOfAPackage_IsUsedByTheComponentsOfThePackage() =>
        await AssertPasses(
            Build("f:pub(/) = 5", Use(Lib), (Lib, "1.0", AccumulatorOf("5") + Fn("pub", "public", ReadAccumulator)))
        );

    [Test]
    public async Task AccumulatorsOfTheSameName_InThePackageAndThePrincipal_DoNotMeet() =>
        await AssertPasses(
            Build(
                "f:pub(/) = 5 and f:own(/) = 2",
                Use(Lib)
                    + AccumulatorOf("2")
                    + $"<xsl:function name=\"f:own\"><xsl:param name=\"x\"/><xsl:sequence select=\"{ReadAccumulator}\"/></xsl:function>",
                (Lib, "1.0", AccumulatorOf("5") + Fn("pub", "public", ReadAccumulator))
            )
        );

    private static string VisibleAccumulator(string visibility) =>
        AccumulatorOf("5").Replace("name=\"c\"", $"name=\"c\" visibility=\"{visibility}\"", StringComparison.Ordinal);

    private const string Reads = "accumulator-after('c') = 5";

    [Test]
    [Arguments("private")]
    [Arguments("public")]
    [Arguments("final")]
    public async Task AccumulatorOfAPackage_IsHiddenFromTheUsingModule_WhateverItsVisibility(string visibility)
    {
        var result = Validate(Build(Reads, Use(Lib), (Lib, "1.0", VisibleAccumulator(visibility))), "<a/>");

        await Assert.That(result.Issues.Single().Constraint).IsEqualTo("XTDE3340");
    }

    [Test]
    public async Task AccumulatorOfAPackage_WithAVisibility_StaysReadableInsideThePackage() =>
        await AssertPasses(
            Build(
                "f:pub(/) = 5",
                Use(Lib),
                (Lib, "1.0", VisibleAccumulator("public") + Fn("pub", "public", ReadAccumulator))
            )
        );

    [Test]
    [Arguments("accept")]
    [Arguments("expose")]
    public async Task ComponentAccumulator_OnAcceptOrExpose_IsRejected(string element)
    {
        var selection = $"<xsl:{element} component=\"accumulator\" names=\"c\" visibility=\"public\"/>";
        var (use, body) = element == "accept" ? (Use(Lib, "*", selection), "") : (Use(Lib), selection);
        var failure = Fail(Reads, use, (Lib, "1.0", VisibleAccumulator("public") + body));

        await Assert.That(failure.Issues.Any(i => i.Code == SchematronDiagnosticCodes.AttributeInvalid)).IsTrue();
    }

    [Test]
    public async Task ComponentWildcard_OnAccept_DoesNotExposeAnAccumulator()
    {
        var accept = "<xsl:accept component=\"*\" names=\"*\" visibility=\"public\"/>";
        var result = Validate(Build(Reads, Use(Lib, "*", accept), (Lib, "1.0", VisibleAccumulator("public"))), "<a/>");

        await Assert.That(result.Issues.Single().Constraint).IsEqualTo("XTDE3340");
    }

    [Test]
    public async Task AccumulatorInAnOverride_IsUnsupported()
    {
        var overrideOfC = "<xsl:override>" + AccumulatorOf("7") + "</xsl:override>";

        await AssertFailsWith(
            Fail(Reads, Use(Lib, "*", overrideOfC), (Lib, "1.0", VisibleAccumulator("public"))),
            SchematronDiagnosticCodes.XsltUnsupported
        );
    }

    [Test]
    public async Task PublicAccumulator_OfTheSameNameAsOneOfTheUsingModule_DoesNotClash() =>
        await AssertPasses(
            Build(
                "accumulator-after('c') = 2",
                Use(Lib) + AccumulatorOf("2"),
                (Lib, "1.0", VisibleAccumulator("public"))
            )
        );

    [Test]
    public async Task UseAccumulators_OfAModeOfTheUsingModule_DoesNotReachAPackageAccumulator()
    {
        var mode = "<xsl:mode use-accumulators=\"c\"/>";
        var failure = Fail(Reads, Use(Lib) + mode, (Lib, "1.0", VisibleAccumulator("public")));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }
}
