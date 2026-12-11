namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline.PipelineFixture;

/// <summary>
/// A global <c>xsl:param</c> of a used package takes the value that the run gives to the parameter of the same name, whether it is
/// required or not (#2344).
/// </summary>
public partial class XsltUsePackageTests
{
    private const string XsNs = "xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"";

    private const string TypedRequired =
        $"<xsl:param name=\"p\" as=\"xs:integer\" required=\"yes\" visibility=\"public\" {XsNs}/>";

    private static ISchematronValidator BuildWith(
        string test,
        string principal,
        string value,
        params (string Name, string Version, string Body)[] documents
    )
    {
        var builder = Builder(test, principal, out var packages, out var files, documents);
        return builder.WithParameter("p", value).WithResolver(files).WithPackageResolver(packages).BuildNow();
    }

    [Test]
    public async Task RequiredParameter_TakesTheValueOfTheRun_CoercedToItsType() =>
        await AssertPasses(BuildWith("$p + 1 = 6", Use(Lib), "5", (Lib, "1.0", TypedRequired)));

    [Test]
    public async Task RequiredPrivateParameter_IsReadByThePackage() =>
        await AssertPasses(
            BuildWith(
                "f:pub(1) = 6",
                Use(Lib),
                "5",
                (
                    Lib,
                    "1.0",
                    $"<xsl:param name=\"p\" as=\"xs:integer\" required=\"yes\" {XsNs}/>"
                        + Fn("pub", "public", "$p + $x")
                )
            )
        );

    [Test]
    public async Task RequiredParameter_WithoutAValue_IsReportedAsForThePrincipalModule()
    {
        var result = Validate(Build("$p = 5", Use(Lib), (Lib, "1.0", TypedRequired)), "<a/>");

        await Assert.That(result.Issues.Any(i => i.Code == SchematronDiagnosticCodes.ParamMissing)).IsTrue();
    }

    [Test]
    public async Task ParameterWithADefault_KeepsItWithoutAValue() =>
        await AssertPasses(
            Build("$p = 3", Use(Lib), (Lib, "1.0", "<xsl:param name=\"p\" select=\"3\" visibility=\"public\"/>"))
        );

    [Test]
    public async Task ParameterWithADefault_TakesTheValueOfTheRun() =>
        await AssertPasses(
            BuildWith(
                "$p = '7'",
                Use(Lib),
                "7",
                (Lib, "1.0", "<xsl:param name=\"p\" select=\"3\" visibility=\"public\"/>")
            )
        );
}
