namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Functions;

using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>XQuery 4.0 declares and calls functions in no namespace; XQuery 3.1 and lower keep the static errors XQST0045 and XQST0060.</summary>
public class NoNamespaceFunctionTests
{
    private const string Ns = "http://www.example.com/ns";

    [Test]
    [Arguments("declare function foo($n as xs:integer) { $n }; string(foo(4))", "4")]
    [Arguments("declare function foo() { 1 }; string(foo#0())", "1")]
    [Arguments("declare function a($x) { b($x * 2) }; declare function b($x) { $x + 1 }; string(a(5))", "11")]
    [Arguments("declare function a($x) { b#1($x * 2) }; declare function b($x) { $x + 1 }; string(a(5))", "11")]
    [Arguments("declare function Q{}f() { 7 }; string(Q{}f())", "7")]
    [Arguments("declare function Q{}f() { 7 }; string(f())", "7")]
    [Arguments("declare default function namespace ''; declare function foo() { 1 }; fn:string(foo())", "1")]
    [Arguments("declare default function namespace ''; declare function foo() { 1 }; 1", "1")]
    public async Task Function_InNoNamespace_UnderVersion40_IsDeclaredAndCalled(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    public async Task Function_NamedEmptySequence_UnderVersion40_IsDeclaredAndCalled() =>
        await Assert
            .That(RunAt("declare function empty-sequence() { fn:true() }; string(empty-sequence())", XQueryVersion.V40))
            .IsEqualTo(("true", string.Empty));

    [Test]
    [Arguments("declare function abs($x as xs:integer) as xs:integer { $x + 3 }; string(abs(5))", "8")]
    [Arguments("declare function abs($x as xs:integer) as xs:integer { $x + 3 }; string(abs#1(5))", "8")]
    [Arguments("declare function abs($x as xs:integer, $y as xs:integer) { $x + $y }; string(abs(-5))", "5")]
    [Arguments("declare function abs($x as xs:integer) as xs:integer { $x + 3 }; string(fn:abs(-5))", "5")]
    [Arguments(
        "declare function abs($x as xs:integer) as xs:integer { $x + 3 }; string(Q{http://www.w3.org/2005/xpath-functions}abs(-5))",
        "5"
    )]
    [Arguments("declare function data($v) { 'user' }; string-join((data(1), string(abs(-1))), ' ')", "user 1")]
    public async Task Function_InNoNamespace_ShadowsTheFunctionOfTheSameNameOnlyForUnprefixedNames(
        string query,
        string value
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments("declare function last() { 2 }; string((10, 20, 30)[last()])", "20")]
    [Arguments("declare function position() { 3 }; string((10, 20, 30)[position()])", "30")]
    [Arguments("declare function position() { 3 }; string-join(((10, 20, 30)[position() = 1]) ! string(), ' ')", "")]
    public async Task Function_InNoNamespace_ShadowingAPositionFunction_IsCalledInAPredicate(
        string query,
        string value
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments(
        $"declare default function namespace '{Ns}'; declare function f() {{ 'namespace' }}; declare function Q{{}}f() {{ 'no-namespace' }}; f()",
        "namespace"
    )]
    [Arguments(
        $"declare default function namespace '{Ns}'; declare function f() {{ 'namespace' }}; declare function Q{{}}f() {{ 'no-namespace' }}; f#0()",
        "namespace"
    )]
    [Arguments(
        $"declare default function namespace '{Ns}'; declare function f() {{ 'namespace' }}; declare function Q{{}}f() {{ 'no-namespace' }}; Q{{}}f()",
        "no-namespace"
    )]
    public async Task DefaultFunctionNamespace_Declared_IsTheNamespaceOfUnprefixedNames(string query, string value) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((value, string.Empty));

    [Test]
    [Arguments($"declare default function namespace '{Ns}'; declare function Q{{}}f() {{ 'x' }}; f()")]
    [Arguments($"declare default function namespace '{Ns}'; declare function Q{{}}f() {{ 'x' }}; f#0()")]
    public async Task DefaultFunctionNamespace_Declared_DoesNotFindAFunctionInNoNamespace(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo("XPST0017");

    [Test]
    [Arguments("declare function foo() { 1 }; foo()", XQueryVersion.V10, "XQST0045")]
    [Arguments("declare function foo() { 1 }; foo()", XQueryVersion.V30, "XQST0045")]
    [Arguments("declare function foo() { 1 }; foo()", XQueryVersion.V31, "XQST0045")]
    [Arguments("declare function abs($x) { 1 }; 1", XQueryVersion.V31, "XQST0045")]
    [Arguments("declare default function namespace ''; declare function foo() { 1 }; 1", XQueryVersion.V10, "XQST0060")]
    [Arguments("declare default function namespace ''; declare function foo() { 1 }; 1", XQueryVersion.V30, "XQST0060")]
    [Arguments("declare default function namespace ''; declare function foo() { 1 }; 1", XQueryVersion.V31, "XQST0060")]
    [Arguments("declare function Q{}foo() { 1 }; 1", XQueryVersion.V31, "XQST0060")]
    public async Task Function_InNoNamespace_UnderLowerVersions_KeepsTheStaticError(
        string query,
        XQueryVersion version,
        string code
    ) => await Assert.That(RunAt(query, version).Code).IsEqualTo(code);

    [Test]
    [Arguments("declare function Q{http://www.w3.org/2005/xpath-functions}foo() { 1 }; 1", "XQST0045")]
    [Arguments("declare function xml:foo() { 1 }; 1", "XQST0045")]
    [Arguments("declare function xs:foo() { 1 }; 1", "XQST0045")]
    public async Task Function_InAReservedNamespace_UnderVersion40_IsStillXQST0045(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(code);

    [Test]
    public async Task PrivateFunction_InNoNamespace_OfALibraryModule_IsCalledInTheModule()
    {
        var resolver = new InMemoryModuleResolver().Add(
            ModuleFixture.Lib,
            "lib.xq",
            ModuleFixture.Library(
                "l",
                ModuleFixture.Lib,
                "declare %private function abs($x) { -$x }; declare variable $l:x := abs(23);"
            )
        );

        await Assert
            .That(
                ModuleFixture.Run(
                    $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; string($l:x)",
                    resolver,
                    version: XQueryVersion.V40
                )
            )
            .IsEqualTo(("-23", string.Empty));
    }

    [Test]
    public async Task PrivateFunction_InNoNamespace_OfALibraryModule_IsNotSeenByTheImporter()
    {
        var resolver = new InMemoryModuleResolver().Add(
            ModuleFixture.Lib,
            "lib.xq",
            ModuleFixture.Library(
                "l",
                ModuleFixture.Lib,
                "declare %private function f() { 1 }; declare variable $l:x := f();"
            )
        );

        await Assert
            .That(
                ModuleFixture.Run(
                    $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; f()",
                    resolver,
                    version: XQueryVersion.V40
                )
            )
            .IsEqualTo((string.Empty, "XPST0017"));
    }

    [Test]
    [Arguments("declare function f() { 1 };")]
    [Arguments("declare %public function f() { 1 };")]
    [Arguments("declare function Q{}f() { 1 };")]
    public async Task PublicFunction_InNoNamespace_OfALibraryModule_IsXQST0048(string declaration)
    {
        var resolver = new InMemoryModuleResolver().Add(
            ModuleFixture.Lib,
            "lib.xq",
            ModuleFixture.Library("l", ModuleFixture.Lib, declaration)
        );

        await Assert
            .That(
                ModuleFixture.Run(
                    $"import module namespace l = \"{ModuleFixture.Lib}\" at \"lib.xq\"; 1",
                    resolver,
                    version: XQueryVersion.V40
                )
            )
            .IsEqualTo((string.Empty, "XQST0048"));
    }
}
