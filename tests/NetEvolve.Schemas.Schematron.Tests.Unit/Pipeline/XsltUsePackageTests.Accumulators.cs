namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Linq;
using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>An <c>xsl:accumulator</c> of a used package is a component (#2617): a public or final one is visible by its name, a private one is package-local (#2344).</summary>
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

    private static string VisibleAccumulator(string visibility, string name = "c") =>
        AccumulatorOf("5")
            .Replace("name=\"c\"", $"name=\"{name}\" visibility=\"{visibility}\"", StringComparison.Ordinal);

    private const string Reads = "accumulator-after('c') = 5";

    private const string ExposeC = "<xsl:expose component=\"accumulator\" names=\"c\" visibility=\"public\"/>";

    [Test]
    [Arguments("public")]
    [Arguments("final")]
    public async Task ExportedAccumulator_IsReadableByTheUsingModule(string visibility) =>
        await AssertPasses(Build(Reads, Use(Lib), (Lib, "1.0", VisibleAccumulator(visibility))));

    [Test]
    public async Task ExportedAccumulator_IsStillReadableByThePackage() =>
        await AssertPasses(
            Build(
                "f:pub(/) = 5",
                Use(Lib),
                (Lib, "1.0", VisibleAccumulator("public") + Fn("pub", "public", ReadAccumulator))
            )
        );

    [Test]
    public async Task PrivateAccumulator_StaysHiddenFromTheUsingModule()
    {
        var result = Validate(Build(Reads, Use(Lib), (Lib, "1.0", VisibleAccumulator("private"))), "<a/>");

        await Assert.That(result.Issues.Single().Constraint).IsEqualTo("XTDE3340");
    }

    [Test]
    public async Task AcceptHidden_HidesAnAccumulator()
    {
        var accept = "<xsl:accept component=\"accumulator\" names=\"c\" visibility=\"hidden\"/>";
        var result = Validate(Build(Reads, Use(Lib, "*", accept), (Lib, "1.0", VisibleAccumulator("public"))), "<a/>");

        await Assert.That(result.Issues.Single().Constraint).IsEqualTo("XTDE3340");
    }

    [Test]
    public async Task ExposeOfAnAccumulator_ReExportsItFromTheUsingPackage() =>
        await AssertPasses(
            Build(
                Reads,
                Use("urn:pkg:outer"),
                ("urn:pkg:inner", "1", VisibleAccumulator("public")),
                ("urn:pkg:outer", "1", Use("urn:pkg:inner") + ExposeC)
            )
        );

    [Test]
    public async Task ExposeOfAPrivateAccumulator_RaisesItToPublic() =>
        await AssertPasses(Build(Reads, Use(Lib), (Lib, "1.0", VisibleAccumulator("private") + ExposeC)));

    [Test]
    public async Task PublicAccumulator_ClashingWithAnAccumulatorOfTheUsingModule_IsAnError()
    {
        var failure = Fail(Reads, Use(Lib) + AccumulatorOf("2"), (Lib, "1.0", VisibleAccumulator("public")));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AbstractAccumulator_IsNotSupported()
    {
        var failure = Fail(
            Reads,
            Use(Lib),
            (Lib, "1.0", "<xsl:accumulator name=\"c\" initial-value=\"0\" visibility=\"abstract\"/>")
        );

        await Assert.That(failure.Issues.Single().Code).IsEqualTo(SchematronDiagnosticCodes.XsltUnsupported);
    }

    [Test]
    public async Task AccumulatorWithAnInvalidVisibility_IsAnError()
    {
        var failure = Fail(Reads, Use(Lib), (Lib, "1.0", VisibleAccumulator("hidden")));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AccumulatorOfAPackageWithoutAName_IsAnError()
    {
        var body = "<xsl:accumulator initial-value=\"0\" visibility=\"public\"/>";
        var failure = Fail(Reads, Use(Lib), (Lib, "1.0", body));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AccumulatorOfAPackage_DeclaredTwice_IsAnError()
    {
        var body = VisibleAccumulator("public") + VisibleAccumulator("public");
        var failure = Fail(Reads, Use(Lib), (Lib, "1.0", body));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task AccumulatorOfTheUsingModule_DeclaredBeforeThePackageIsUsed_ClashesToo()
    {
        var failure = Fail(Reads, AccumulatorOf("2") + Use(Lib), (Lib, "1.0", VisibleAccumulator("public")));

        await Assert.That(failure.Issues.Count).IsGreaterThan(0);
    }

    [Test]
    public async Task PrivateAccumulator_OfTheSameNameAsOneOfTheUsingModule_DoesNotClash() =>
        await AssertPasses(
            Build(
                "accumulator-after('c') = 2",
                Use(Lib) + AccumulatorOf("2"),
                (Lib, "1.0", VisibleAccumulator("private"))
            )
        );
}
