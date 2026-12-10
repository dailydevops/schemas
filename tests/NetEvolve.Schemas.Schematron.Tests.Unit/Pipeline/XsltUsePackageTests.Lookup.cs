namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System.Threading.Tasks;

/// <summary>
/// <c>function-available</c> sees the functions that the calling module sees: the public functions of a used
/// package from the principal, and the private ones of the package from inside it only (#2344).
/// </summary>
public partial class XsltUsePackageTests
{
    private static readonly (string, string, string) LookupLib = (
        Lib,
        "1.0",
        Fn("pub", "public", "$x + 1")
            + Fn("priv", "private", "$x + 2")
            + Fn("here", "public", "function-available('f:priv', 1)")
    );

    [Test]
    public async Task FunctionAvailable_SeesThePublicFunctionOfAPackage_NotThePrivateOne() =>
        await AssertPasses(
            Build("function-available('f:pub', 1) and not(function-available('f:priv', 1))", Use(Lib), LookupLib)
        );

    [Test]
    public async Task FunctionAvailable_InAPackage_SeesThePrivateFunctionOfThePackage() =>
        await AssertPasses(Build("f:here(1)", Use(Lib), LookupLib));
}
