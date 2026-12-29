namespace NetEvolve.Schemas.XQuery.Tests.Unit.Modules;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.ModuleFixture;

/// <summary>Library modules and <c>import module</c> through an in-memory resolver (XQuery 1.0, sections 4.2 and 4.11) with synthetic modules.</summary>
public class ModuleImportTests
{
    private const string Import = $"import module namespace l = \"{Lib}\" at \"lib.xq\"; ";

    private static InMemoryModuleResolver Resolver(string libraryProlog) =>
        new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, libraryProlog));

    [Test]
    public async Task Import_OfAVariableAndAFunction_MakesThemVisibleUnderTheModulePrefix() =>
        await Assert
            .That(
                Run(
                    Import + "(l:answer(), $l:base)",
                    Resolver("declare variable $l:base := 40; declare function l:answer() { $l:base + 2 };")
                )
            )
            .IsEqualTo(("42 40", string.Empty));

    [Test]
    public async Task Import_UsesItsOwnPrefixForTheTargetNamespace() =>
        await Assert
            .That(
                Run(
                    $"import module namespace x = \"{Lib}\" at \"lib.xq\"; x:f()",
                    Resolver("declare function l:f() { 'ok' };")
                )
            )
            .IsEqualTo(("ok", string.Empty));

    [Test]
    public async Task Import_ByNamespaceOnly_AsksTheResolverOnceWithoutAHint()
    {
        var resolver = Resolver("declare function l:f() { 'ok' };");
        var result = Run($"import module namespace l = \"{Lib}\"; l:f()", resolver);

        await Assert.That(result).IsEqualTo(("ok", string.Empty));
        await Assert.That(resolver.Requests.Count).IsEqualTo(1);
        await Assert.That(resolver.Requests[0].LocationHint).IsNull();
        await Assert.That(resolver.Requests[0].TargetNamespace).IsEqualTo(Lib);
    }

    [Test]
    public async Task Import_WithSeveralHints_TriesThemInOrderAndStopsAtTheFirstHit()
    {
        var resolver = Resolver("declare function l:f() { 'first' };")
            .Add(Lib, "second.xq", Library("l", Lib, "declare function l:f() { 'second' };"));
        var result = Run(
            $"import module namespace l = \"{Lib}\" at \"missing.xq\", \"lib.xq\", \"second.xq\"; l:f()",
            resolver
        );

        await Assert.That(result).IsEqualTo(("first", string.Empty));
        await Assert.That(resolver.Requests.Count).IsEqualTo(2);
        await Assert.That(resolver.Requests[0].LocationHint).IsEqualTo("missing.xq");
        await Assert.That(resolver.Requests[1].LocationHint).IsEqualTo("lib.xq");
    }

    [Test]
    public async Task Import_WhereNoHintResolves_IsXQST0059()
    {
        var resolver = Resolver("declare function l:f() { 1 };");
        var result = Run($"import module namespace l = \"{Lib}\" at \"a.xq\", \"b.xq\"; 1", resolver);

        await Assert.That(result).IsEqualTo((string.Empty, "XQST0059"));
        await Assert.That(resolver.Requests.Count).IsEqualTo(2);
    }

    [Test]
    public async Task Import_PassesTheBaseUriOfTheImportingModule()
    {
        var resolver = Resolver("declare function l:f() { 1 };");
        _ = Run("declare base-uri \"urn:synthetic:base\"; " + Import + "l:f()", resolver);

        await Assert.That(resolver.Requests[0].BaseUri).IsEqualTo("urn:synthetic:base");
    }

    [Test]
    public async Task Import_WithoutAResolver_IsDeniedWithXQST0059() =>
        await Assert.That(Run(Import + "l:f()", null)).IsEqualTo((string.Empty, "XQST0059"));

    [Test]
    public async Task Import_WithAResolverThatFindsNothing_IsDeniedWithXQST0059() =>
        await Assert.That(Run(Import + "1", new InMemoryModuleResolver())).IsEqualTo((string.Empty, "XQST0059"));

    [Test]
    public async Task Import_OfAFileLocation_WithoutAResolver_ReadsNothingAndIsDenied()
    {
        const string query =
            "import module namespace l = \"urn:synthetic:file\" at \"file:///synthetic/never/read.xq\"; 1";

        await Assert.That(Run(query, null)).IsEqualTo((string.Empty, "XQST0059"));
        await Assert
            .That(Run("import module namespace l = \"urn:synthetic:net\" at \"http://localhost:1/x.xq\"; 1", null))
            .IsEqualTo((string.Empty, "XQST0059"));
    }

    [Test]
    public async Task Import_OfAFileLocation_ReachesTheResolverVerbatimAndNothingElse()
    {
        var resolver = new InMemoryModuleResolver();
        _ = Run(
            "import module namespace l = \"urn:synthetic:file\" at \"file:///synthetic/never/read.xq\"; 1",
            resolver
        );

        await Assert.That(resolver.Requests.Count).IsEqualTo(1);
        await Assert.That(resolver.Requests[0].LocationHint).IsEqualTo("file:///synthetic/never/read.xq");
    }

    [Test]
    public async Task Import_OfAModuleWithAnotherTargetNamespace_IsXQST0059() =>
        await Assert
            .That(
                Run(
                    Import + "1",
                    new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("o", Other, "declare variable $o:v := 1;"))
                )
            )
            .IsEqualTo((string.Empty, "XQST0059"));

    [Test]
    public async Task Import_OfAMainModule_IsXQST0059() =>
        await Assert
            .That(Run(Import + "1", new InMemoryModuleResolver().Add(Lib, "lib.xq", "1 + 1")))
            .IsEqualTo((string.Empty, "XQST0059"));

    [Test]
    public async Task Import_OfAModuleWithASyntaxError_ReportsTheSyntaxError() =>
        await Assert
            .That(Run(Import + "1", Resolver("declare variable $l:v := ;")))
            .IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task Import_OfSeveralModulesOfOneNamespace_ImportsAllOfThem() =>
        await Assert
            .That(
                Run(
                    $"import module namespace l = \"{Lib}\"; (l:a(), l:b())",
                    new InMemoryModuleResolver()
                        .Add(Lib, "a.xq", Library("l", Lib, "declare function l:a() { 1 };"), byHint: false)
                        .Add(Lib, "b.xq", Library("l", Lib, "declare function l:b() { 2 };"), byHint: false)
                )
            )
            .IsEqualTo(("1 2", string.Empty));

    [Test]
    public async Task Import_OfSeveralModulesThatDeclareTheSameVariable_IsXQST0049() =>
        await Assert
            .That(
                Run(
                    $"import module namespace l = \"{Lib}\"; 1",
                    new InMemoryModuleResolver()
                        .Add(Lib, "a.xq", Library("l", Lib, "declare variable $l:v := 1;"), byHint: false)
                        .Add(Lib, "b.xq", Library("l", Lib, "declare variable $l:v := 2;"), byHint: false)
                )
            )
            .IsEqualTo((string.Empty, "XQST0049"));

    [Test]
    public async Task Import_OfSeveralModulesThatDeclareTheSameFunction_IsXQST0034() =>
        await Assert
            .That(
                Run(
                    $"import module namespace l = \"{Lib}\"; 1",
                    new InMemoryModuleResolver()
                        .Add(Lib, "a.xq", Library("l", Lib, "declare function l:f() { 1 };"), byHint: false)
                        .Add(Lib, "b.xq", Library("l", Lib, "declare function l:f() { 2 };"), byHint: false)
                )
            )
            .IsEqualTo((string.Empty, "XQST0034"));

    [Test]
    public async Task Import_OfAVariableThatTheImporterDeclaresAgain_IsXQST0049() =>
        await Assert
            .That(Run(Import + "declare variable $l:base := 1; 1", Resolver("declare variable $l:base := 40;")))
            .IsEqualTo((string.Empty, "XQST0049"));

    [Test]
    public async Task Import_OfAFunctionThatTheImporterDeclaresAgain_IsXQST0034() =>
        await Assert
            .That(Run(Import + "declare function l:f() { 2 }; 1", Resolver("declare function l:f() { 1 };")))
            .IsEqualTo((string.Empty, "XQST0034"));

    [Test]
    public async Task Import_OfTheSameModuleFromTwoImporters_LoadsItOnce()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 5; declare function l:f() { $l:v };"))
            .Add(
                Other,
                "other.xq",
                Library(
                    "o",
                    Other,
                    $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare function o:g() {{ l:f() + 1 }};"
                )
            );
        var result = Run(
            Import + $"import module namespace o = \"{Other}\" at \"other.xq\"; (l:f(), o:g(), $l:v)",
            resolver
        );

        await Assert.That(result).IsEqualTo(("5 6 5", string.Empty));
    }

    [Test]
    public async Task Import_OfALibraryWithGlobalsAndFunctions_Works_WhenTheMainModuleDeclaresNone() =>
        await Assert
            .That(
                Run(
                    Import + "for $i in (1, 2) return l:times($i)",
                    Resolver("declare variable $l:k := 10; declare function l:times($x) { $x * $l:k };")
                )
            )
            .IsEqualTo(("10 20", string.Empty));

    [Test]
    public async Task Import_OfAnExternalVariable_ReadsTheValueOfTheHostByName()
    {
        var compiled = XQueryCompiler.TryCompile(
            Import + "$l:ext + 1",
            null,
            Resolver("declare variable $l:ext external;")
        );
        using var context = new XPathEvaluationContext();
        context.Variables.Set(new XPathQName(Lib, "ext"), XdmSequence.Create(XdmItem.FromInteger(41)));

        await Assert.That(compiled.Success).IsTrue();
        await Assert.That(Render(compiled.Program!.Evaluate(context))).IsEqualTo("42");
    }

    [Test]
    public async Task Import_OfVariablesAcrossModules_ComputesALazyChain() =>
        await Assert
            .That(
                Run(
                    Import + $"import module namespace o = \"{Other}\" at \"other.xq\"; $o:w",
                    new InMemoryModuleResolver()
                        .Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 20;"))
                        .Add(
                            Other,
                            "other.xq",
                            Library(
                                "o",
                                Other,
                                $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare variable $o:w := $l:v + 1;"
                            )
                        )
                )
            )
            .IsEqualTo(("21", string.Empty));

    [Test]
    public async Task Import_IsNotTransitive_TheImportersOfAnImporterSeeNothingOfTheSecondLevel()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 1; declare function l:f() { 1 };"))
            .Add(
                Other,
                "other.xq",
                Library(
                    "o",
                    Other,
                    $"import module namespace l = \"{Lib}\" at \"lib.xq\"; declare function o:g() {{ 2 }};"
                )
            );
        var prolog = $"import module namespace o = \"{Other}\" at \"other.xq\"; ";

        await Assert.That(Run(prolog + "o:g()", resolver)).IsEqualTo(("2", string.Empty));
        await Assert
            .That(Run(prolog + "declare namespace l = \"" + Lib + "\"; l:f()", resolver))
            .IsEqualTo((string.Empty, "XPST0017"));
        await Assert
            .That(Run(prolog + "declare namespace l = \"" + Lib + "\"; $l:v", resolver))
            .IsEqualTo((string.Empty, "XPST0008"));
    }

    [Test]
    public async Task LibraryModule_AsTheQuery_IsASyntaxError() =>
        await Assert
            .That(Run($"module namespace example = \"http://example.com/\"; \"an expression\"", null))
            .IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task LibraryModule_WithAQueryBody_IsASyntaxError() =>
        await Assert
            .That(
                Run(
                    Import + "1",
                    new InMemoryModuleResolver().Add(Lib, "lib.xq", Library("l", Lib, "declare variable $l:v := 1; 42"))
                )
            )
            .IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("declare default order empty greatest; ", "", "2 1 | 1 2")]
    [Arguments("", "declare default order empty greatest; ", "1 2 | 2 1")]
    public async Task Import_DefaultOrderOfEmptySequences_IsThatOfTheDeclaringModule(
        string libraryOrder,
        string mainOrder,
        string expected
    )
    {
        const string sort = "for $p in (1, 2) order by (if ($p eq 1) then () else $p) return $p";
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "lib.xq",
            Library("l", Lib, libraryOrder + "declare function l:sort() { " + sort + " };")
        );

        var result = Run($"import module namespace l = \"{Lib}\"; {mainOrder}(l:sort(), \"|\", {sort})", resolver);

        await Assert.That(result).IsEqualTo((expected, string.Empty));
    }
}
