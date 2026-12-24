namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Setters;

using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// The order of the prolog (XQuery 1.0, section 4.2): the first part holds the default namespace declarations, the setters, the namespace
/// declarations, and the imports in any order; the second part holds the variable, function, and option declarations. The tests of the second
/// part use the marker declaration of the test-only registrations (<c>declare xqtest-marker "text";</c>) because the variable and function
/// declarations are not implemented in this work package.
/// </summary>
public class PrologOrderTests
{
    [Test]
    [Arguments("declare namespace p = \"urn:p\"; 1")]
    [Arguments("declare default element namespace \"urn:p\"; 1")]
    [Arguments("declare default function namespace \"urn:p\"; 1")]
    [Arguments("declare boundary-space strip; 1")]
    [Arguments("declare default collation \"http://www.w3.org/2005/xpath-functions/collation/codepoint\"; 1")]
    [Arguments("declare base-uri \"http://example.com/\"; 1")]
    [Arguments("declare construction strip; 1")]
    [Arguments("declare ordering ordered; 1")]
    [Arguments("declare default order empty least; 1")]
    [Arguments("declare copy-namespaces preserve, inherit; 1")]
    public async Task FirstPartDeclaration_AfterASecondPartDeclaration_RaisesXPST0003(string declaration) =>
        await Assert.That(Run("declare xqtest-marker \"x\"; " + declaration).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("declare namespace p = \"urn:p\"; 1")]
    [Arguments("declare default element namespace \"urn:p\"; 1")]
    [Arguments("declare boundary-space strip; 1")]
    [Arguments("declare copy-namespaces preserve, inherit; 1")]
    public async Task FirstPartDeclaration_AfterAnOptionDeclaration_RaisesXPST0003(string declaration) =>
        await Assert.That(Run("declare option local:o \"v\"; " + declaration).Code).IsEqualTo("XPST0003");

    [Test]
    public async Task OptionDeclaration_BelongsToTheSecondPart_AndMayFollowOrPrecedeAnotherSecondPartDeclaration()
    {
        await Assert
            .That(Run("declare namespace p = \"urn:p\"; declare option p:o \"v\"; declare xqtest-marker \"x\"; 1"))
            .IsEqualTo(("1", string.Empty));
        await Assert
            .That(Run("declare xqtest-marker \"x\"; declare option local:o \"v\"; declare xqtest-marker \"y\"; 1"))
            .IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task FirstPartDeclarations_InAnyOrder_AreAccepted() =>
        await Assert
            .That(
                Run(
                    "declare boundary-space strip; declare namespace a = \"urn:a\"; declare default element namespace \"urn:e\"; declare base-uri \"http://example.com/\"; declare default function namespace \"urn:f\"; declare ordering ordered; declare namespace b = \"urn:b\"; declare construction preserve; declare copy-namespaces preserve, inherit; declare default order empty least; declare xqtest-marker \"x\"; 1"
                )
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task OrderError_IsRaisedBeforeTheBodyIsRead_AndPointsAtTheLateDeclaration()
    {
        const string query = "declare xqtest-marker \"x\"; declare boundary-space strip; )";

        var result = XQueryCompiler.TryCompile(query);

        await Assert.That(result.Success).IsFalse();
        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPST0003");
        await Assert
            .That(result.Diagnostic.Offset)
            .IsEqualTo(query.IndexOf("declare boundary-space", StringComparison.Ordinal));
    }

    [Test]
    public async Task DuplicateInTheFirstPart_IsStillReportedWhenASecondPartDeclarationFollows() =>
        await Assert
            .That(
                Run(
                    "declare boundary-space strip; declare boundary-space preserve; declare xqtest-marker \"x\"; 1"
                ).Code
            )
            .IsEqualTo("XQST0068");
}
