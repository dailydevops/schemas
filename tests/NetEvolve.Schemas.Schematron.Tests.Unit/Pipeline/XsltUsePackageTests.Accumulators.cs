namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;

/// <summary>An <c>xsl:accumulator</c> in a used package is package-local: its name is not visible outside the package (#2344).</summary>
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
}
