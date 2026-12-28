namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using NetEvolve.Schemas.XQuery.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.ModuleFixture;

/// <summary>The static errors of module declarations and imports (XQuery 1.0, sections 4.2 and 4.11) with synthetic modules.</summary>
public class ModuleDeclarationTests
{
    private const string Import = $"import module namespace l = \"{Lib}\" at \"lib.xq\"; ";

    private static (string Value, string Code) RunLibrary(string text) =>
        Run(Import + "1", new InMemoryModuleResolver().Add(Lib, "lib.xq", text));

    [Test]
    [Arguments("declare function o:f() { 1 };", "XQST0048")]
    [Arguments("declare function local:f() { 1 };", "XQST0048")]
    [Arguments("declare variable $o:v := 1;", "XQST0048")]
    [Arguments("declare variable $v := 1;", "XQST0048")]
    [Arguments("declare variable $v external;", "XQST0048")]
    public async Task Declaration_OutsideTheTargetNamespace_IsXQST0048(string declaration, string code) =>
        await Assert
            .That(RunLibrary($"module namespace l = \"{Lib}\"; declare namespace o = \"{Other}\"; {declaration}"))
            .IsEqualTo((string.Empty, code));

    [Test]
    public async Task Declaration_InTheTargetNamespace_UnderAnotherPrefix_IsAccepted() =>
        await Assert
            .That(
                RunLibrary(
                    $"module namespace l = \"{Lib}\"; declare namespace alias = \"{Lib}\"; declare variable $alias:v := 1; declare function alias:f() {{ 2 }};"
                )
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task ModuleDeclaration_WithAnEmptyTargetNamespace_IsXQST0088() =>
        await Assert
            .That(Run(Import + "1", new InMemoryModuleResolver().Add(Lib, "lib.xq", "module namespace l = \"\";")))
            .IsEqualTo((string.Empty, "XQST0088"));

    [Test]
    public async Task Import_WithAnEmptyTargetNamespace_IsXQST0088() =>
        await Assert
            .That(Run("import module namespace l = \"\"; 1", new InMemoryModuleResolver()))
            .IsEqualTo((string.Empty, "XQST0088"));

    [Test]
    public async Task Import_OfTheSameNamespaceTwice_IsXQST0047() =>
        await Assert
            .That(
                Run(
                    $"import module namespace a = \"{Lib}\" at \"lib.xq\"; import module namespace b = \"{Lib}\" at \"lib.xq\"; 1",
                    new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 1;"))
                )
            )
            .IsEqualTo((string.Empty, "XQST0047"));

    [Test]
    public async Task Import_ThatBindsAPrefixTwice_IsXQST0033() =>
        await Assert
            .That(
                Run(
                    $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare namespace l = \"urn:synthetic:x\"; 1",
                    new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 1;"))
                )
            )
            .IsEqualTo((string.Empty, "XQST0033"));

    [Test]
    public async Task ModuleDeclaration_ThatBindsItsPrefixTwice_IsXQST0033() =>
        await Assert
            .That(RunLibrary($"module namespace l = \"{Lib}\"; declare namespace l = \"{Other}\";"))
            .IsEqualTo((string.Empty, "XQST0033"));

    [Test]
    public async Task Import_OfAReservedPrefix_IsXQST0070() =>
        await Assert
            .That(
                Run(
                    $"import module namespace xml = \"{Lib}\" at \"lib.xq\"; 1",
                    new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 1;"))
                )
            )
            .IsEqualTo((string.Empty, "XQST0070"));

    [Test]
    public async Task Import_AfterAVariableDeclaration_IsASyntaxError() =>
        await Assert
            .That(
                Run(
                    $"declare variable $v := 1; import module namespace l = \"{Lib}\" at \"lib.xq\"; 1",
                    new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 1;"))
                )
            )
            .IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("import module namespace l = \"urn:a\" at ;")]
    [Arguments("import module namespace l = urn:a;")]
    [Arguments("import module namespace = \"urn:a\";")]
    [Arguments("import module \"urn:a\" at \"x\", ;")]
    public async Task Import_ThatIsNotWellFormed_IsASyntaxError(string prolog) =>
        await Assert.That(Run(prolog + " 1", new InMemoryModuleResolver())).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task Import_WithoutAPrefix_ImportsTheDeclarationsOnlyUnderTheNamespace() =>
        await Assert
            .That(
                Run(
                    $"import module \"{Lib}\" at \"lib.xq\"; declare namespace p = \"{Lib}\"; p:f()",
                    new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, "declare function l:f() { 3 };"))
                )
            )
            .IsEqualTo(("3", string.Empty));

    [Test]
    public async Task Cycle_OfImportsWithoutDependencies_Compiles()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(
                Lib,
                "lib.xq",
                Library(
                    "l",
                    Lib,
                    $"import module namespace o = \"{Other}\" at \"other.xq\"; declare function l:f() {{ 1 }};"
                )
            )
            .Add(
                Other,
                "other.xq",
                Library(
                    "o",
                    Other,
                    $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare function o:g() {{ 2 }};"
                )
            );

        await Assert.That(Run(Import + "l:f()", resolver)).IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task Cycle_OfDependenciesThroughFunctions_IsXQST0093()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(
                Lib,
                "lib.xq",
                Library(
                    "l",
                    Lib,
                    $"import module namespace o = \"{Other}\" at \"other.xq\"; declare function l:f() {{ o:g() }};"
                )
            )
            .Add(
                Other,
                "other.xq",
                Library(
                    "o",
                    Other,
                    $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare function o:g() {{ l:f() }};"
                )
            );

        await Assert.That(Run(Import + "1", resolver)).IsEqualTo((string.Empty, "XQST0093"));
    }

    [Test]
    public async Task Cycle_OfDependenciesThroughVariables_IsXQST0093()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(
                Lib,
                "lib.xq",
                Library(
                    "l",
                    Lib,
                    $"import module namespace o = \"{Other}\" at \"other.xq\"; declare variable $l:v := $o:w;"
                )
            )
            .Add(
                Other,
                "other.xq",
                Library(
                    "o",
                    Other,
                    $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare variable $o:w := $l:v;"
                )
            );

        await Assert.That(Run(Import + "1", resolver)).IsEqualTo((string.Empty, "XQST0093"));
    }

    [Test]
    public async Task ModuleDeclaration_ThatImportsItsOwnNamespaceUnderItsOwnPrefix_IsAccepted() =>
        await Assert
            .That(
                Run(
                    Import + "l:f()",
                    new InMemoryModuleResolver().Add(
                        Lib,
                        "lib.xq",
                        Library(
                            "l",
                            Lib,
                            $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare function l:f() {{ 1 }};"
                        )
                    )
                )
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task ModuleDeclaration_ThatImportsAnotherNamespaceUnderItsOwnPrefix_IsXQST0033() =>
        await Assert
            .That(
                RunLibrary(
                    $"module namespace l = \"{Lib}\"; import module namespace l = \"{Other}\" at \"other.xq\"; declare variable $l:v := 1;"
                )
            )
            .IsEqualTo((string.Empty, "XQST0033"));

    [Test]
    public async Task ModuleDeclaration_ThatDeclaresItsOwnNamespaceUnderItsOwnPrefix_IsXQST0033() =>
        await Assert
            .That(RunLibrary($"module namespace l = \"{Lib}\"; declare namespace l = \"{Lib}\";"))
            .IsEqualTo((string.Empty, "XQST0033"));

    [Test]
    public async Task Import_OfTheSamePrefixAndNamespaceAsADeclaredNamespace_IsXQST0033() =>
        await Assert
            .That(
                Run(
                    $"declare namespace l = \"{Lib}\"; import module namespace l = \"{Lib}\" at \"lib.xq\"; 1",
                    new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 1;"))
                )
            )
            .IsEqualTo((string.Empty, "XQST0033"));

    [Test]
    public async Task Cycle_OfTwoModulesOfOneNamespace_ThatImportTheirOwnNamespace_IsXQST0093()
    {
        // Both modules serve the namespace; each imports it under its own prefix, so each sees the other: the first reads a variable of the second, the second calls a function of the first.
        var resolver = new InMemoryModuleResolver()
            .Add(
                Lib,
                "a.xq",
                Library("l", Lib, $"import module namespace b = \"{Lib}\"; declare function l:f() {{ $l:w }};"),
                byHint: false
            )
            .Add(
                Lib,
                "b.xq",
                Library("l", Lib, $"import module namespace l = \"{Lib}\"; declare variable $l:w := l:f();"),
                byHint: false
            );

        await Assert
            .That(Run($"import module namespace l = \"{Lib}\"; 1", resolver))
            .IsEqualTo((string.Empty, "XQST0093"));
    }

    [Test]
    public async Task Cycle_OfAModuleThatImportsItself_WithoutDependencies_Compiles() =>
        await Assert
            .That(
                Run(
                    Import + "l:f()",
                    new InMemoryModuleResolver().Add(
                        Lib,
                        "lib.xq",
                        Library(
                            "l",
                            Lib,
                            $"import module namespace l2 = \"{Lib}\" at \"lib.xq\"; declare function l:f() {{ 1 }};"
                        )
                    )
                )
            )
            .IsEqualTo(("1", string.Empty));

    [Test]
    public async Task Limit_OnTheModuleCount_IsAnEngineErrorOfTheModuleGraph()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 1;"))
            .Add(Other, "other.xq", Library("o", Other, "declare variable $o:v := 1;"));
        var query = Import + $"import module namespace o = \"{Other}\" at \"other.xq\"; 1";

        await Assert
            .That(Run(query, resolver, new XQueryModuleOptions(maxModuleCount: 2)).Code)
            .IsEqualTo(string.Empty);

        var (_, code) = Run(query, resolver, new XQueryModuleOptions(maxModuleCount: 1));

        await Assert.That(code).IsEqualTo("{urn:netevolve:schemas:xquery}XQ0001");
    }

    [Test]
    public async Task Limit_OnTheImportDepth_IsAnEngineErrorOfTheModuleGraph()
    {
        // lib imports other, other imports third: depth three from the main module.
        const string third = "urn:synthetic:third";
        var resolver = new InMemoryModuleResolver()
            .Add(Lib, "lib.xq", Library("l", Lib, $"import module namespace o = \"{Other}\" at \"other.xq\";"))
            .Add(Other, "other.xq", Library("o", Other, $"import module namespace t = \"{third}\" at \"third.xq\";"))
            .Add(third, "third.xq", Library("t", third, "declare variable $t:v := 1;"));

        await Assert
            .That(Run(Import + "1", resolver, new XQueryModuleOptions(maxImportDepth: 3)).Code)
            .IsEqualTo(string.Empty);
        await Assert
            .That(Run(Import + "1", resolver, new XQueryModuleOptions(maxImportDepth: 2)).Code)
            .IsEqualTo("{urn:netevolve:schemas:xquery}XQ0002");
    }

    [Test]
    public async Task Cycle_DoesNotCountAModuleTwiceAgainstTheLimits()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(
                Lib,
                "lib.xq",
                Library(
                    "l",
                    Lib,
                    $"import module namespace o = \"{Other}\" at \"other.xq\"; declare function l:f() {{ 1 }};"
                )
            )
            .Add(
                Other,
                "other.xq",
                Library(
                    "o",
                    Other,
                    $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare function o:g() {{ 2 }};"
                )
            );

        await Assert
            .That(Run(Import + "l:f()", resolver, new XQueryModuleOptions(maxImportDepth: 2, maxModuleCount: 2)))
            .IsEqualTo(("1", string.Empty));
    }
}
