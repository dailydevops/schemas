namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.ContextItem;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.ModuleFixture;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.ContextItem.ContextItemFixture;

/// <summary>The context item declaration (XQuery 3.0, section 4.15) with synthetic queries.</summary>
public class ContextItemDeclarationTests
{
    private const string Lib = "urn:lib";

    private static XdmItem Number(long value) => XdmItem.FromInteger(value);

    [Test]
    [Arguments("declare context item := 3; . + 4", "7")]
    [Arguments("declare context item as xs:integer := 3; . + 4", "7")]
    [Arguments("declare context item := 'ab'; string-length()", "2")]
    [Arguments("declare context item := <a>bananas</a>; string-length()", "7")]
    [Arguments("declare context item := <a id=\"qwerty\">bananas</a>; string-length(@id)", "6")]
    [Arguments("declare context item as node() := <a/>; name()", "a")]
    [Arguments("declare context item := 3; declare variable $a := . + 1; $a", "4")]
    [Arguments("declare variable $a := . + 5; declare context item := 17; $a", "22")]
    [Arguments("declare context item := 'x'; declare variable $a := .; 1[$a]", "1")]
    public async Task Initializer_BecomesTheContextItemOfTheBodyAndTheVariables(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare context item := 3; (position(), last())", "1 1")]
    [Arguments("declare variable $x external := position(); declare context item := 3; $x", "1")]
    public async Task ContextItem_HasPositionOneAndSizeOne(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task External_WithAHostItem_TakesTheHostItemOverTheDefault() =>
        await Assert.That(Run30("declare context item external := 17; .", Number(5))).IsEqualTo(("5", string.Empty));

    [Test]
    [Arguments("declare context item external := 17; . = 17", "true")]
    [Arguments("declare context item as xs:integer external := 17; . = 17", "true")]
    public async Task External_WithoutAHostItem_UsesTheDefault(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task ItemWithoutExternal_IgnoresTheHostItem() =>
        await Assert.That(Run30("declare context item := 17; .", Number(5))).IsEqualTo(("17", string.Empty));

    [Test]
    public async Task External_WithHostItemAndWithoutDefault_UsesTheHostItem() =>
        await Assert
            .That(Run30("declare context item as xs:integer external; . + 1", Number(5)))
            .IsEqualTo(("6", string.Empty));

    [Test]
    [Arguments("declare context item external; .")]
    [Arguments("declare context item as xs:double external; . = 17")]
    public async Task External_WithoutAHostItemAndWithoutDefault_IsAnXPDY0002(string query) =>
        await Assert.That(Run30(query)).IsEqualTo((string.Empty, "XPDY0002"));

    [Test]
    public async Task External_DefaultIsNotEvaluatedWhenTheHostBindsTheItem() =>
        await Assert
            .That(Run30("declare context item external := error(); .", Number(5)))
            .IsEqualTo(("5", string.Empty));

    [Test]
    public async Task ExternalHostItem_NotMatchingTheType_IsAnXPTY0004() =>
        await Assert
            .That(Run30("declare context item as xs:integer external; .", XdmItem.FromString("London")))
            .IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare context item as xs:integer := 'London'; .")]
    [Arguments("declare context item as xs:string := 2; .")]
    [Arguments("declare context item as xs:integer := current-date(); .")]
    [Arguments("declare context item as xs:integer := <a>23</a>; .")]
    [Arguments("declare context item as xs:anyURI := 'http://www.w3.org/'; .")]
    [Arguments("declare context item as xs:double := 1.234; .")]
    [Arguments("declare context item as xs:double external := 17; . = 17")]
    public async Task InitialValue_NotMatchingTheType_IsAnXPTY0004WithoutConversion(string query) =>
        await Assert.That(Run30(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare context item := (1 to 17)[20]; .")]
    [Arguments("declare context item := (1 to 17)[position() gt 5]; .")]
    [Arguments("declare context item := 15 to 25; . = 17")]
    [Arguments("declare context item := (); . = 17")]
    public async Task InitialValue_ThatIsNotOneItem_IsAnXPTY0004(string query) =>
        await Assert.That(Run30(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare context item as xs:integer := (1 to 17)[position() = 5]; .", "5")]
    [Arguments("declare context item as item() := 5; .", "5")]
    public async Task InitialValue_MatchingTheType_Evaluates(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare context item as xs:integer+ := (1 to 17)[position() = 5]; .")]
    [Arguments("declare context item as xs:integer* := 1; .")]
    [Arguments("declare context item as xs:integer? := 1; .")]
    [Arguments("declare context item as empty-sequence() := (); .")]
    [Arguments("declare context item as := 1; .")]
    [Arguments("declare context item external :=; .")]
    [Arguments("declare context item := 1, 2; .")]
    public async Task DeclarationThatIsNotSyntactic_IsAnXPST0003(string query) =>
        await Assert.That(Run30(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("declare context item := 1; declare context item := 2; .")]
    [Arguments("declare context item as xs:double external; declare context item as xs:integer := 15; . = 17")]
    [Arguments("declare context item external; declare variable $a := 1; declare context item external; $a")]
    public async Task SecondDeclaration_IsAnXQST0099(string query) =>
        await Assert.That(Run30(query)).IsEqualTo((string.Empty, "XQST0099"));

    [Test]
    [Arguments("declare context item := last() + 1; .")]
    [Arguments("declare context item := position() + 1; .")]
    [Arguments("declare context item := . + 1; .")]
    public async Task Initializer_ThatNeedsAFocus_IsAnXPDY0002(string query) =>
        await Assert.That(Run30(query)).IsEqualTo((string.Empty, "XPDY0002"));

    [Test]
    public async Task Initializer_ThatNeedsAFocus_IsAnXPDY0002EvenWithAHostItem() =>
        await Assert.That(Run30("declare context item := . + 1; .", Number(1))).IsEqualTo((string.Empty, "XPDY0002"));

    [Test]
    public async Task Initializer_ThatDependsOnAVariableThatNeedsTheItem_IsAnXPDY0002() =>
        await Assert
            .That(
                Run30(
                    "declare variable $y := (1, 2, 3)[. = 2]; declare context item := $y[9]; declare variable $x external := if (./*) then position() else 0; ($x, $y)"
                )
            )
            .IsEqualTo((string.Empty, "XPDY0002"));

    [Test]
    public async Task DeclarationUnderVersion10_IsAnXPST0003() =>
        await Assert.That(Run("declare context item := 3; .")).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task ContextItemDeclaration_InAFunctionBody_SeesTheDeclaredItem() =>
        await Assert
            .That(Run30("declare context item := 3; declare function local:f() { . + 1 }; local:f()"))
            .IsEqualTo(("4", string.Empty));

    [Test]
    public async Task HostFocus_IsRestoredAfterTheEvaluation()
    {
        var compiled = XQueryCompiler.TryCompile("declare context item := 3; . + 1", version: XQueryVersion.V30);
        var probe = XPathExpression.TryCompile(".", XPathStaticContext.Default);
        using var context = new XPathEvaluationContext();

        var first = Render(compiled.Program!.Evaluate(context));
        var after = probe.Expression!.TryEvaluate(context);

        await Assert.That(first).IsEqualTo("4");
        await Assert.That(after.Diagnostic.Code).IsEqualTo("XPDY0002");
    }

    [Test]
    public async Task HostFocus_IsRestoredAfterAFailedEvaluation()
    {
        var compiled = XQueryCompiler.TryCompile(
            "declare context item as xs:integer := 'x'; .",
            version: XQueryVersion.V30
        );
        using var context = new XPathEvaluationContext();
        context.SetContextItem(Number(9));

        var result = compiled.Program!.TryEvaluate(context);
        var probe = XPathExpression.TryCompile(".", XPathStaticContext.Default).Expression!.Evaluate(context);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPTY0004");
        await Assert.That(Render(probe)).IsEqualTo("9");
    }

    [Test]
    public async Task TryEvaluate_ReportsAContextItemErrorWithoutThrowing()
    {
        var compiled = XQueryCompiler.TryCompile("declare context item external; .", version: XQueryVersion.V30);
        using var context = new XPathEvaluationContext();

        var result = compiled.Program!.TryEvaluate(context);

        await Assert.That(result.Diagnostic.Code).IsEqualTo("XPDY0002");
    }

    [Test]
    public async Task Result_OfAConstructedNode_SurvivesTheContextItemScope()
    {
        var compiled = XQueryCompiler.TryCompile(
            "declare context item := <a>x</a>; (., string(.) || '!')",
            version: XQueryVersion.V30
        );
        using var context = new XPathEvaluationContext();

        var value = compiled.Program!.Evaluate(context);

        await Assert.That(value.Count).IsEqualTo(2);
        await Assert.That(value[1].TryGetString(out var text) ? text : null).IsEqualTo("x!");
    }

    [Test]
    public async Task LibraryModule_WithAnInitialValue_IsAnXQST0113()
    {
        var resolver = new InMemoryModuleResolver()
            .Add(Lib, "a.xq", Library("l", Lib, "declare context item external := 17;"))
            .Add("urn:lib3", "b.xq", Library("m", "urn:lib3", "declare context item as xs:integer := 17;"));

        await Assert
            .That(Run30($"import module namespace l = \"{Lib}\" at \"a.xq\"; . = 17", null, resolver))
            .IsEqualTo((string.Empty, "XQST0113"));
        await Assert
            .That(Run30("import module namespace m = \"urn:lib3\" at \"b.xq\"; . = 17", null, resolver))
            .IsEqualTo((string.Empty, "XQST0113"));
    }

    [Test]
    public async Task LibraryModule_WithTwoDeclarations_IsAnXQST0099()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "a.xq",
            Library("l", Lib, "declare context item external; declare context item external;")
        );

        await Assert
            .That(Run30($"import module namespace l = \"{Lib}\" at \"a.xq\"; 1", null, resolver))
            .IsEqualTo((string.Empty, "XQST0099"));
    }

    [Test]
    public async Task LibraryType_IsCheckedAgainstTheHostItem()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "a.xq",
            Library("l", Lib, "declare context item as xs:integer external;")
        );
        const string query = $"import module namespace l = \"{Lib}\" at \"a.xq\"; . + 1";

        await Assert.That(Run30(query, Number(4), resolver)).IsEqualTo(("5", string.Empty));
        await Assert.That(Run30(query, XdmItem.FromString("x"), resolver)).IsEqualTo((string.Empty, "XPTY0004"));
    }

    [Test]
    public async Task LibraryType_IsCheckedAgainstTheDeclaredItemOfTheMainModule()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "a.xq",
            Library("l", Lib, "declare context item as xs:string external;")
        );
        var prolog = $"import module namespace l = \"{Lib}\" at \"a.xq\";";

        await Assert
            .That(Run30($"{prolog} declare context item as xs:string := 'a'; .", null, resolver))
            .IsEqualTo(("a", string.Empty));
        await Assert
            .That(Run30($"{prolog} declare context item as xs:integer := 23; . eq 23", null, resolver))
            .IsEqualTo((string.Empty, "XPTY0004"));
    }

    [Test]
    public async Task LibraryVariable_SeesTheContextItemOfTheProgram()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "a.xq",
            Library("l", Lib, "declare context item as xs:integer external; declare variable $l:v := . + 1;")
        );

        await Assert
            .That(Run30($"import module namespace l = \"{Lib}\" at \"a.xq\"; $l:v", Number(4), resolver))
            .IsEqualTo(("5", string.Empty));
    }
}
