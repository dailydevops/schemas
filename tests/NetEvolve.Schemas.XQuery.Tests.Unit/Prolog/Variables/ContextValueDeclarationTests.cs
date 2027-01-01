namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Variables;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Modules;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Modules.ModuleFixture;

/// <summary>The context value declaration (XQuery 4.0 draft, "Context Value Declaration") with synthetic queries.</summary>
public class ContextValueDeclarationTests
{
    private const string Lib = "urn:lib";

    private static (string Value, string Code) RunAt(
        XQueryVersion level,
        string query,
        XdmItem? hostItem = null,
        NetEvolve.Schemas.XQuery.Modules.IXQueryModuleResolver? resolver = null
    )
    {
        var compiled = XQueryCompiler.TryCompile(query, resolver: resolver, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            if (hostItem is { } item)
            {
                context.SetContextItem(item);
            }

            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }

    private static (string Value, string Code) Run40(
        string query,
        XdmItem? hostItem = null,
        NetEvolve.Schemas.XQuery.Modules.IXQueryModuleResolver? resolver = null
    ) => RunAt(XQueryVersion.V40, query, hostItem, resolver);

    private static XdmItem Number(long value) => XdmItem.FromInteger(value);

    [Test]
    [Arguments("declare context value := (1, 2, 3); sum(.)", "6")]
    [Arguments("declare context value := (1, 2, 3); (count(.), position(), last())", "3 1 1")]
    [Arguments("declare context value as xs:integer+ := 1 to 4; count(.)", "4")]
    [Arguments("declare context value as xs:integer* := (); count(.)", "0")]
    [Arguments("declare context value := 3; . + 4", "7")]
    [Arguments("declare context value := (<a>x</a>, <a>y</a>); string-join(./string(), '-')", "x-y")]
    [Arguments("declare context value := (1, 2); declare variable $n := count(.); $n", "2")]
    public async Task Value_BecomesTheContextValueOfTheBodyAndTheVariables(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare context value external := (1, 2); .", "5")]
    [Arguments("declare context value as xs:integer+ external := (1, 2); .", "5")]
    public async Task HostValue_WinsOverTheDefault(string query, string expected) =>
        await Assert.That(Run40(query, Number(5))).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare context value := (map { 'x': 1 }, map { 'x': 2 }); ?x", "1 2")]
    [Arguments("declare context value := ([10, 20], [30]); ?1", "10 30")]
    [Arguments("declare context value := ([10, 20], [30]); ?*", "10 20 30")]
    [Arguments("declare context value := (map { 'x': 1 }, map { 'x': 2 }); count(?x)", "2")]
    [Arguments(
        "declare context value := (map { 'x': 1, 1: 'p', 2: 'q' }, map { 'x': 2, 1: 'P', 2: 'Q' }); ?(?x)",
        "p q P Q"
    )]
    [Arguments("declare context value := (); ?x", "")]
    [Arguments("declare context value := map { 'x': 7 }; ?x", "7")]
    public async Task UnaryLookup_ReadsEveryItemOfAContextValueThatIsASequence_InVersion40(
        string query,
        string expected
    ) => await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare context value := (map { 'x': 1 }, 5); ?x")]
    [Arguments("declare context value := (1, 2); ?x")]
    public async Task UnaryLookup_RaisesXpty0004_WhenAnItemOfTheContextValueIsNoMapOrArray(string query) =>
        await Assert.That(Run40(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    public async Task UnaryLookup_WithoutAContextValue_RaisesXpdy0002() =>
        await Assert.That(Run40("?x")).IsEqualTo((string.Empty, "XPDY0002"));

    [Test]
    public async Task UnaryLookup_OnASingleContextItem_IsUnchangedInVersion31() =>
        await Assert
            .That(RunAt(XQueryVersion.V31, "declare context item := map { 'x': 3 }; ?x"))
            .IsEqualTo(("3", string.Empty));

    [Test]
    public async Task Default_IsUsedWithoutAHostValue() =>
        await Assert.That(Run40("declare context value external := (1, 2); .")).IsEqualTo(("1 2", string.Empty));

    [Test]
    [Arguments("declare context value as xs:double := 1; . instance of xs:double")]
    [Arguments(
        "declare context value as xs:double* external := (1, 2); every $v in . satisfies $v instance of xs:double"
    )]
    [Arguments("declare context item as xs:double := 1; . instance of xs:double")]
    public async Task Value_IsCoercedToTheDeclaredType(string query) =>
        await Assert.That(Run40(query)).IsEqualTo(("true", string.Empty));

    [Test]
    public async Task HostValue_IsCoercedToTheDeclaredType() =>
        await Assert
            .That(Run40("declare context value as xs:double external; . instance of xs:double", Number(1)))
            .IsEqualTo(("true", string.Empty));

    [Test]
    [Arguments("declare context value external; 1", "1", "")]
    [Arguments("declare context value as xs:integer external; 1", "1", "")]
    [Arguments("declare context value external; .", "", "XPDY0002")]
    [Arguments("declare context value := 'x'; declare context value := 'y'; .", "", "XQST0099")]
    [Arguments("declare context item := 1; declare context value := 2; .", "", "XQST0099")]
    [Arguments("declare context value as xs:integer := 'x'; .", "", "XPTY0004")]
    [Arguments("declare context value as xs:integer := (1, 2); .", "", "XPTY0004")]
    [Arguments("declare context item := (1 to 2); .", "", "XPTY0004")]
    [Arguments("declare context value := . ; .", "", "XPDY0002")]
    [Arguments("declare context value; .", "", "XPST0003")]
    [Arguments("declare context value as := 1; .", "", "XPST0003")]
    public async Task AbsentValuesAndErrors(string query, string value, string code) =>
        await Assert.That(Run40(query)).IsEqualTo((value, code));

    [Test]
    [Arguments(XQueryVersion.V30)]
    [Arguments(XQueryVersion.V31)]
    public async Task ContextValue_BelowVersion40_IsAnXPST0003(XQueryVersion level) =>
        await Assert.That(RunAt(level, "declare context value := 1; .")).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task CoercedValue_AboveTheSequenceSizeLimit_IsAnError()
    {
        // The array is one item; the coercion atomizes it into three.
        var compiled = XQueryCompiler.TryCompile(
            "declare context value as xs:integer* := [1, 2, 3]; 1",
            version: XQueryVersion.V40
        );
        using var context = new XPathEvaluationContext { Limits = XPathLimits.Default.WithMaxSequenceSize(2) };

        await Assert
            .That(() => compiled.Program!.Evaluate(context))
            .Throws<XPathException>()
            .And.Member(
                e => e.Diagnostic.Code,
                code => code.IsEqualTo(XPathLimitErrors.SequenceSizeExceeded.ToString())
            );
    }

    [Test]
    public async Task LibraryModule_WithAValue_IsAnXQST0113()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "a.xq",
            Library("l", Lib, "declare context value external := (1, 2);")
        );

        await Assert
            .That(Run40($"import module namespace l = \"{Lib}\" at \"a.xq\"; 1", resolver: resolver))
            .IsEqualTo((string.Empty, "XQST0113"));
    }

    [Test]
    public async Task LibraryType_IsMatchedWithoutCoercionAfterTheMainModule()
    {
        var resolver = new InMemoryModuleResolver().Add(
            Lib,
            "a.xq",
            Library("l", Lib, "declare context value as xs:integer+ external;")
        );
        var prolog = $"import module namespace l = \"{Lib}\" at \"a.xq\";";

        await Assert
            .That(Run40($"{prolog} declare context value := (1, 2); count(.)", resolver: resolver))
            .IsEqualTo(("2", string.Empty));
        await Assert
            .That(Run40($"{prolog} declare context value as xs:double* := (1, 2); .", resolver: resolver))
            .IsEqualTo((string.Empty, "XPTY0004"));
    }
}
