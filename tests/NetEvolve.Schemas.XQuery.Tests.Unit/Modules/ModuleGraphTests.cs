namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using NetEvolve.Schemas.XQuery.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.ModuleFixture;
using XQueryVersion = NetEvolve.Schemas.XQuery.Api.XQueryVersion;

/// <summary>Cycles of module imports and imports with several location hints under XQuery 1.0, 3.0 and 3.1 with synthetic modules.</summary>
public class ModuleGraphTests
{
    private const string Import = $"import module namespace l = \"{Lib}\" at \"lib.xq\"; ";

    // Two modules that import each other and depend on each other through functions and a variable, without a cycle of data.
    private static InMemoryModuleResolver MutualImports() =>
        new InMemoryModuleResolver()
            .Add(
                Lib,
                "lib.xq",
                Library(
                    "l",
                    Lib,
                    $"import module namespace o = \"{Other}\" at \"other.xq\"; declare function l:f() {{ o:g() + 1 }}; declare function l:h() {{ 10 }};"
                )
            )
            .Add(
                Other,
                "other.xq",
                Library(
                    "o",
                    Other,
                    $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare variable $o:w := l:h(); declare function o:g() {{ $o:w }};"
                )
            );

    private static InMemoryModuleResolver CyclicVariables() =>
        new InMemoryModuleResolver()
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

    [Test]
    public async Task Cycle_OfDependenciesThroughFunctions_UnderXQuery10_IsXQST0093() =>
        await Assert
            .That(Run(Import + "l:f()", MutualImports(), version: XQueryVersion.V10))
            .IsEqualTo((string.Empty, "XQST0093"));

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Cycle_OfDependenciesThroughFunctions_UnderLaterLevels_CompilesAndRuns(XQueryVersion version) =>
        await Assert.That(Run(Import + "l:f()", MutualImports(), version: version)).IsEqualTo(("11", string.Empty));

    [Test]
    public async Task Cycle_OfVariables_UnderXQuery10_IsXQST0093() =>
        await Assert
            .That(Run(Import + "$l:v", CyclicVariables(), version: XQueryVersion.V10))
            .IsEqualTo((string.Empty, "XQST0093"));

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Cycle_OfVariables_UnderLaterLevels_IsXQDY0054WhenRead(XQueryVersion version) =>
        await Assert
            .That(Run(Import + "$l:v", CyclicVariables(), version: version))
            .IsEqualTo((string.Empty, "XQDY0054"));

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Cycle_OfVariables_UnderLaterLevels_IsNoErrorWhenNothingReadsThem(XQueryVersion version) =>
        await Assert.That(Run(Import + "1", CyclicVariables(), version: version)).IsEqualTo(("1", string.Empty));

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Cycle_OfTwoModulesOfOneNamespace_UnderLaterLevels_ReturnsTheValue(XQueryVersion version)
    {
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
                Library(
                    "l",
                    Lib,
                    $"import module namespace l = \"{Lib}\"; declare variable $l:w := 1; declare variable $l:w2 := l:f();"
                ),
                byHint: false
            );

        await Assert
            .That(Run($"import module namespace l = \"{Lib}\"; $l:w2", resolver, version: version))
            .IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task Cycle_OfAVariableThatReadsItselfThroughAnImportedFunction_UnderXQuery30_IsXQDY0054()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "lib.xq",
            Library("l", Lib, "declare variable $l:v := l:f(); declare function l:f() { $l:v };")
        );

        await Assert
            .That(Run(Import + "$l:v", resolver, version: XQueryVersion.V30))
            .IsEqualTo((string.Empty, "XQDY0054"));
    }

    [Test]
    public async Task Import_WithSeveralHints_UnderXQuery30_ImportsEveryModule()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(Lib, "one.xq", Library("l", Lib, "declare variable $l:one := 1;"))
            .Add(Lib, "two.xq", Library("l", Lib, "declare variable $l:two := 2;"));
        var result = Run(
            $"import module namespace m = \"{Lib}\" at \"one.xq\", \"two.xq\"; $m:one + $m:two",
            resolver,
            version: XQueryVersion.V30
        );

        await Assert.That(result).IsEqualTo(("3", string.Empty));
        await Assert.That(resolver.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Import_WithSeveralHints_UnderXQuery30_ToleratesAMissingHint()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "one.xq",
            Library("l", Lib, "declare variable $l:one := 1;")
        );
        var result = Run(
            $"import module namespace m = \"{Lib}\" at \"missing.xq\", \"one.xq\"; $m:one",
            resolver,
            version: XQueryVersion.V30
        );

        await Assert.That(result).IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task Import_WithSeveralHints_UnderXQuery30_WhereNoneResolves_IsXQST0059() =>
        await Assert
            .That(
                Run(
                    $"import module namespace m = \"{Lib}\" at \"a.xq\", \"b.xq\"; 1",
                    new InMemoryModuleResolver(),
                    version: XQueryVersion.V30
                )
            )
            .IsEqualTo((string.Empty, "XQST0059"));

    [Test]
    public async Task Import_WithSeveralHints_WithoutAResolver_IsDenied() =>
        await Assert
            .That(
                Run($"import module namespace m = \"{Lib}\" at \"a.xq\", \"b.xq\"; 1", null, version: XQueryVersion.V31)
            )
            .IsEqualTo((string.Empty, "XQST0059"));

    [Test]
    public async Task Import_WithTheSameModuleUnderTwoHints_ImportsItOnce()
    {
        var shared = Library("l", Lib, "declare variable $l:one := 1;");
        var resolver = new InMemoryModuleResolver();
        _ = resolver.Add(Lib, "one.xq", shared);

        // A second hint that serves the same location must not declare the module twice (no XQST0049).
        var result = Run(
            $"import module namespace m = \"{Lib}\" at \"one.xq\", \"one.xq\"; $m:one",
            resolver,
            version: XQueryVersion.V30
        );

        await Assert.That(result).IsEqualTo(("1", string.Empty));
    }

    [Test]
    public async Task Import_WithSeveralHints_ThatDeclareTheSameVariable_IsXQST0049() =>
        await Assert
            .That(
                Run(
                    $"import module namespace m = \"{Lib}\" at \"one.xq\", \"two.xq\"; 1",
                    new InMemoryModuleResolver()
                        .Add(Lib, "one.xq", Library("l", Lib, "declare variable $l:v := 1;"))
                        .Add(Lib, "two.xq", Library("l", Lib, "declare variable $l:v := 2;")),
                    version: XQueryVersion.V30
                )
            )
            .IsEqualTo((string.Empty, "XQST0049"));

    [Test]
    public async Task Import_WithSeveralHints_ThatDeclareTheSameFunction_IsXQST0034() =>
        await Assert
            .That(
                Run(
                    $"import module namespace m = \"{Lib}\" at \"one.xq\", \"two.xq\"; 1",
                    new InMemoryModuleResolver()
                        .Add(Lib, "one.xq", Library("l", Lib, "declare function l:f() { 1 };"))
                        .Add(Lib, "two.xq", Library("l", Lib, "declare function l:f() { 2 };")),
                    version: XQueryVersion.V30
                )
            )
            .IsEqualTo((string.Empty, "XQST0034"));

    [Test]
    public async Task Import_WithSeveralHints_CountsEveryModuleAgainstTheLimit()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(Lib, "one.xq", Library("l", Lib, "declare variable $l:one := 1;"))
            .Add(Lib, "two.xq", Library("l", Lib, "declare variable $l:two := 2;"));
        var (value, code) = Run(
            $"import module namespace m = \"{Lib}\" at \"one.xq\", \"two.xq\"; 1",
            resolver,
            new XQueryModuleOptions(maxModuleCount: 1),
            XQueryVersion.V30
        );

        await Assert.That(code).IsNotEqualTo(string.Empty);
        await Assert.That(value).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Import_WithSeveralHints_UnderXQuery10_StopsAtTheFirstHit()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(Lib, "one.xq", Library("l", Lib, "declare variable $l:one := 1;"))
            .Add(Lib, "two.xq", Library("l", Lib, "declare variable $l:two := 2;"));
        var (_, code) = Run(
            $"import module namespace m = \"{Lib}\" at \"one.xq\", \"two.xq\"; $m:two",
            resolver,
            version: XQueryVersion.V10
        );

        await Assert.That(code).IsNotEqualTo(string.Empty);
        await Assert.That(resolver.Requests.Count).IsEqualTo(1);
    }

    // An import of a namespace sees every loaded module of that namespace, also one that another module brought in (XQuery 3.1, section 4.12.2).
    private static InMemoryModuleResolver TransitiveSameNamespace() =>
        new InMemoryModuleResolver()
            .Add(Lib, "impl1.xq", Library("l", Lib, "declare function l:f1() { 'one' };"))
            .Add(
                Lib,
                "impl2.xq",
                Library("l", Lib, "declare function l:f2() { 'two' }; declare %private function l:p() { 'p' };")
            )
            .Add(
                Other,
                "other.xq",
                Library(
                    "o",
                    Other,
                    $"import module namespace l = \"{Lib}\" at \"impl2.xq\"; declare function o:g() {{ l:f2() }};"
                )
            );

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task Import_OfANamespace_SeesTheModulesOfThatNamespaceThatAnotherModuleLoaded(XQueryVersion version) =>
        await Assert
            .That(
                Run(
                    $"import module namespace l = \"{Lib}\" at \"impl1.xq\"; import module namespace o = \"{Other}\" at \"other.xq\"; (l:f1(), l:f2(), o:g())",
                    TransitiveSameNamespace(),
                    version: version
                )
            )
            .IsEqualTo(("one two two", string.Empty));

    [Test]
    public async Task Import_OfANamespace_DoesNotSeeAModuleOfANamespaceItDoesNotImport() =>
        await Assert
            .That(
                Run(
                    $"import module namespace l = \"{Lib}\" at \"impl1.xq\"; import module namespace o = \"{Other}\" at \"other.xq\"; o:g() + 1, l:f2()",
                    new InMemoryModuleResolver()
                        .Add(Lib, "impl1.xq", Library("l", Lib, "declare function l:f1() { 'one' };"))
                        .Add(Other, "other.xq", Library("o", Other, "declare function o:g() { 1 };")),
                    version: XQueryVersion.V31
                )
            )
            .IsEqualTo((string.Empty, "XPST0017"));

    [Test]
    public async Task Import_WithSeveralHints_OfModulesThatDeclareTheirVersion_ImportsBoth()
    {
        const string one =
            "xquery version \"1.0\"; module namespace impl = \"urn:synthetic:lib\"; declare function impl:f1($a as xs:string) as xs:string { $a };";
        const string two =
            "xquery version \"1.0\"; module namespace impl = \"urn:synthetic:lib\"; declare function impl:f1($a as xs:string, $b as xs:string) as xs:string { fn:concat($a, $b) };";
        var resolver = new InMemoryModuleResolver().Add(Lib, "one.xq", one).Add(Lib, "two.xq", two);

        await Assert
            .That(
                Run(
                    $"import module namespace impl = \"{Lib}\" at \"one.xq\", \"two.xq\"; (impl:f1('hello'), impl:f1('hello', 'world'))",
                    resolver,
                    version: XQueryVersion.V31
                )
            )
            .IsEqualTo(("hello helloworld", string.Empty));
    }
}
