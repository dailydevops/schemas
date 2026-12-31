namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.ModuleFixture;

/// <summary>XQuery 4.0: only the public names of a library module have to be in its target namespace (XQST0048).</summary>
public class PrivateOutsideTargetNamespaceTests
{
    private const string Import = $"import module namespace l = \"{Lib}\" at \"lib.xq\"; ";

    private const string Private =
        $"declare namespace o = \"{Other}\"; declare %private variable $v := 1; declare %private variable $local:w := $v + 1; "
        + "declare %private function o:f($x) { $x + $local:w }; declare function l:f() { o:f(1) };";

    private static (string Value, string Code) RunImport(string body, string declarations, XQueryVersion version) =>
        Run(
            Import + $"declare namespace o = \"{Other}\"; {body}",
            new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, declarations)),
            version: version
        );

    [Test]
    public async Task PrivateDeclarations_InAnyNamespace_AreUsableInsideTheModule() =>
        await Assert.That(RunImport("l:f()", Private, XQueryVersion.V40)).IsEqualTo(("3", string.Empty));

    [Test]
    [Arguments("o:f(1)", "XPST0017")]
    [Arguments("$local:w", "XPST0008")]
    public async Task PrivateDeclarations_AreNotImported(string body, string code) =>
        await Assert.That(RunImport(body, Private, XQueryVersion.V40).Code).IsEqualTo(code);

    [Test]
    public async Task PrivateDeclarations_BeforeVersion40_AreXQST0048() =>
        await Assert.That(RunImport("l:f()", Private, XQueryVersion.V31).Code).IsEqualTo("XQST0048");

    [Test]
    [Arguments("declare function o:f() { 1 };")]
    [Arguments("declare %public variable $v := 1;")]
    public async Task PublicDeclarations_OutsideTheTargetNamespace_AreXQST0048UnderVersion40(string declaration) =>
        await Assert
            .That(RunImport("1", $"declare namespace o = \"{Other}\"; {declaration}", XQueryVersion.V40).Code)
            .IsEqualTo("XQST0048");
}
