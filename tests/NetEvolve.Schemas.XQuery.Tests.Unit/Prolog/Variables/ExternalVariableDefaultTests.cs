namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Variables;

using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.ContextItem.ContextItemFixture;

/// <summary>The default value of an external variable (XQuery 3.0, section 4.14) with synthetic queries.</summary>
public class ExternalVariableDefaultTests
{
    private static (string Value, string Code) Run30With(
        string query,
        params (string Name, XdmSequence Value)[] values
    ) => Run30(query, null, null, values);

    [Test]
    [Arguments("declare variable $ext external := 0; <a>{$ext}</a>/string()", "0")]
    [Arguments("declare variable $ext as xs:integer external := 0; $ext", "0")]
    [Arguments("declare variable $ext as xs:integer* external := (0, 1, 2); sum($ext)", "3")]
    [Arguments("declare variable $var as xs:integer := 17; declare variable $ext external := $var; $ext", "17")]
    [Arguments("declare variable $x as xs:decimal external := xs:integer(10); $x", "10")]
    [Arguments("declare variable $x external := 10; declare variable $y external := 18 + $x; $y", "28")]
    [Arguments("declare variable $ext as xs:date external := current-date(); $ext instance of xs:date", "true")]
    public async Task Default_WithoutAHostValue_IsUsed(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("declare variable $ext external := 0; $ext", "5")]
    [Arguments("declare variable $ext as xs:integer external := 0; $ext", "5")]
    [Arguments("declare variable $var := 17; declare variable $ext as xs:integer external := $var; $ext", "5")]
    public async Task HostValue_WinsOverTheDefault(string query, string expected) =>
        await Assert.That(Run30With(query, ("ext", Integer(5)))).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Default_IsNotEvaluatedWhenTheHostBindsTheVariable() =>
        await Assert
            .That(Run30With("declare variable $ext external := error(); $ext", ("ext", Integer(5))))
            .IsEqualTo(("5", string.Empty));

    [Test]
    public async Task HostValue_IsCheckedAgainstTheDeclaredType() =>
        await Assert
            .That(
                Run30With(
                    "declare variable $ext as xs:integer external := 0; $ext",
                    ("ext", XdmSequence.Create(XdmItem.FromString("x")))
                )
            )
            .IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    [Arguments("declare variable $ext as xs:integer external := 'x'; $ext")]
    [Arguments("declare variable $ext as xs:string external := (); $ext")]
    [Arguments("declare variable $ext as xs:double external := 1; $ext")]
    public async Task Default_NotMatchingTheDeclaredType_IsAnXPTY0004(string query) =>
        await Assert.That(Run30(query)).IsEqualTo((string.Empty, "XPTY0004"));

    [Test]
    public async Task Default_NotMatchingTheType_IsNoErrorWhenTheHostBindsTheVariable() =>
        await Assert
            .That(Run30With("declare variable $ext as xs:integer external := 'x'; $ext", ("ext", Integer(3))))
            .IsEqualTo(("3", string.Empty));

    [Test]
    [Arguments("declare variable $ext as xs:integer* external := 0,1,2; $ext")]
    [Arguments("declare variable $ext as xs:integer* external := ; 1")]
    public async Task Default_ThatIsNotAnExprSingle_IsAnXPST0003(string query) =>
        await Assert.That(Run30(query)).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task Default_UnderVersion10_IsAnXPST0003() =>
        await Assert.That(Run("declare variable $ext external := 0; $ext")).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    public async Task External_WithoutADefaultAndWithoutAHostValue_IsAnXPDY0002() =>
        await Assert.That(Run30("declare variable $x external; $x")).IsEqualTo((string.Empty, "XPDY0002"));

    [Test]
    public async Task Default_ReferencingAnUndeclaredVariable_IsAnXPST0008() =>
        await Assert.That(Run30("declare variable $x external := $a + 10; $x")).IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    [Arguments(
        "declare variable $a := 1; declare variable $x external := $a + $b; declare variable $b external := 2; $x",
        "3"
    )]
    [Arguments("declare variable $x := $y + 1; declare variable $y := 1; $x", "2")]
    public async Task Initializer_SeesTheVariablesDeclaredLater(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task CycleThroughADefault_IsAnXQDY0054() =>
        await Assert
            .That(Run30("declare variable $a := $x; declare variable $x external := $a + 2; $x"))
            .IsEqualTo((string.Empty, "XQDY0054"));

    [Test]
    public async Task CycleThroughADefault_IsBrokenByAHostValue() =>
        await Assert
            .That(Run30With("declare variable $a := $x; declare variable $x external := $a + 2; $a", ("x", Integer(5))))
            .IsEqualTo(("5", string.Empty));

    [Test]
    public async Task VariableThatReferencesItself_IsAnXPST0008UnderVersion30() =>
        await Assert.That(Run30("declare variable $a := $a + 1; $a")).IsEqualTo((string.Empty, "XPST0008"));

    [Test]
    public async Task Default_SeesTheContextItemOfTheHost() =>
        await Assert
            .That(Run30("declare variable $x external := . + 1; $x", XdmItem.FromInteger(4)))
            .IsEqualTo(("5", string.Empty));

    [Test]
    public async Task Default_ReadsTheContextItemDeclaration()
    {
        await Assert
            .That(Run30("declare variable $x external := position(); declare context item := <a/>; $x"))
            .IsEqualTo(("1", string.Empty));
        await Assert
            .That(Run30("declare variable $x external := last(); declare context item := <a/>; $x"))
            .IsEqualTo(("1", string.Empty));
    }
}
