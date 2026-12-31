namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flwor.Destructuring;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The sequence, array, and map destructuring forms of the <see langword="let"/> clause under XQuery 4.0.</summary>
public class LetDestructuringTests
{
    [Test]
    [Arguments("let $($a, $b) := (1, 2) return $a", "1")]
    [Arguments("let $($a, $b) := (1, 2) return $b", "2")]
    [Arguments("let $($a, $b) := (1, 2, 3, 4) return $b", "2 3 4")]
    [Arguments("let $($a) := (1, 2, 3) return $a", "1 2 3")]
    [Arguments("let $($a, $b, $c) := (1, 2) return ($a, $b, count($c))", "1 2 0")]
    [Arguments("let $($a, $b) := () return (count($a), count($b))", "0 0")]
    [Arguments("let $($a as xs:integer, $b as xs:integer*) := (1, 2, 3) return $b", "2 3")]
    [Arguments("let $($a, $b) as xs:integer* := (1, 2) return $b", "2")]
    public async Task SequenceForm_BindsTheItemsAndTheRest(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("let $[$a, $b] := [1, 2] return $a", "1")]
    [Arguments("let $[$a, $b] := [1, 2] return $b", "2")]
    [Arguments("let $[$a, $b] := [(1, 2), (3, 4)] return $b", "3 4")]
    [Arguments("let $[$a, $b] := [1, 2, 3] return $b", "2")]
    [Arguments("let $[$a] := [()] return count($a)", "0")]
    [Arguments("let $[$a as xs:integer, $b as xs:integer*] := [1, (2, 3)] return $b", "2 3")]
    [Arguments("let $[$a, $b] as array(xs:integer) := [1, 2] return $a + $b", "3")]
    public async Task ArrayForm_BindsTheMembers(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("let ${$a, $b} := map { 'a': 1, 'b': 2 } return $a + $b", "3")]
    [Arguments("let ${$a} := map { 'a': (1, 2) } return $a", "1 2")]
    [Arguments("let ${$a, $b} := map { 'a': 1, 'c': 3 } return count($b)", "0")]
    [Arguments("let ${$a, $b} := map { } return (count($a), count($b))", "0 0")]
    [Arguments("let ${$a as xs:integer, $b as xs:integer*} := map { 'a': 1, 'b': (2, 3) } return $b", "2 3")]
    [Arguments("let ${$a, $b} as map(xs:string, xs:integer) := map { 'a': 1, 'b': 2 } return $a + $b", "3")]
    public async Task MapForm_BindsTheEntriesByLocalName_AndAMissingKeyBindsTheEmptySequence(
        string query,
        string expected
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "let ${$a, $b} as record(a as xs:integer, b as xs:integer) := map { 'a': 1, 'b': 2 } return $a + $b",
        "3"
    )]
    public async Task MapForm_WithARecordType_BindsTheFields(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("let ${$a, $b} as record(a as xs:integer, b as xs:integer) := map { 'a': 1 } return $a")]
    [Arguments("let ${$a} as record(a as xs:string) := map { 'a': 1 } return $a")]
    public async Task MapForm_WithARecordType_AMissingFieldIsATypeError(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("let $[$a, $b] := [1] return $b", "FOAY0001")]
    [Arguments("let $[$a] := [] return $a", "FOAY0001")]
    [Arguments("let $[$a, $b] := (1, 2) return $a", "XPTY0004")]
    [Arguments("let $[$a] := 1 return $a", "XPTY0004")]
    [Arguments("let $[$a] := map { 'a': 1 } return $a", "XPTY0004")]
    [Arguments("let $[$a as xs:string] := [1] return $a", "XPTY0004")]
    [Arguments("let ${$a} := (1, 2) return $a", "XPTY0004")]
    [Arguments("let ${$a} := 1 return $a", "XPTY0004")]
    [Arguments("let ${$a} := [1] return $a", "XPTY0004")]
    [Arguments("let ${$a as xs:string} := map { 'a': 1 } return $a", "XPTY0004")]
    [Arguments("let $($a as xs:string, $b) := (1, 2) return $a", "XPTY0004")]
    [Arguments("let $($a, $b as xs:integer) := (1) return $b", "XPTY0004")]
    [Arguments("let $($a, $b) as xs:integer+ := () return $a", "XPTY0004")]
    [Arguments("let $($a, $b) := ($a, 1) return $b", "XPST0008")]
    [Arguments("let $($a, $b) := (1, 2) return $zz", "XPST0008")]
    public async Task Destructuring_WithAValueThatDoesNotFit_RaisesTheError(string query, string code) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo(code);

    // The coerced value of a declared type has to be a single array or map, whatever the declared type allows.
    [Test]
    [Arguments("let $[$a] as array(*)? := () return $a")]
    [Arguments("let $[$a] as array(*)* := ([1], [2]) return 1")]
    [Arguments("let $[$a] as item() := map { 1: 2 } return $a")]
    [Arguments("let ${$a} as map(*)? := () return 1")]
    [Arguments("let ${$a} as item() := [1] return 1")]
    public async Task Destructuring_WithoutASingleContainer_RaisesXPTY0004(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo("XPTY0004");

    [Test]
    [Arguments("let $() := (1, 2) return 1")]
    [Arguments("let $[] := [1] return 1")]
    [Arguments("let ${} := map { } return 1")]
    [Arguments("let $($a, ) := (1, 2) return 1")]
    [Arguments("let $($a) := (1, 2)")]
    [Arguments("let $($a, $b) (1, 2) return 1")]
    public async Task Destructuring_WithoutVariablesOrReturn_IsASyntaxError(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V40).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("let $($a, $b) := (1, 2) return $a")]
    [Arguments("let $[$a, $b] := [1, 2] return $a")]
    [Arguments("let ${$a, $b} := map { 'a': 1 } return $a")]
    public async Task Destructuring_UnderEarlierVersions_IsASyntaxError(string query)
    {
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V30).Code).IsEqualTo("XPST0003");
        await Assert.That(RunAt(query, XQueryVersion.V31).Code).IsEqualTo("XPST0003");
    }

    [Test]
    [Arguments(
        "let $x := 1, $($a, $b) := (2, 3), $[$c] := [4], ${$d} := map { 'd': 5 } return ($x, $a, $b, $c, $d)",
        "1 2 3 4 5"
    )]
    [Arguments("let $a := 10, $($b, $c) := ($a, $a + 1) return $c", "11")]
    [Arguments("let $a := 'outer' return (let $($a, $b) := (1, 2) return $a, $a)", "1 outer")]
    [Arguments("let $($a, $b) := (1, 2), $c := $a + $b return $c", "3")]
    [Arguments("for $i in 1 to 3 let $($a, $b) := ($i, $i * 10) where $a gt 1 return $b", "20 30")]
    [Arguments("for $i in 1 to 3 let $[$a, $b] := [$i, $i * 10] order by $a descending return $b", "30 20 10")]
    [Arguments("let ${$a} := map { 'a': 1 } let ${$a} := map { 'a': $a + 1 } return $a", "2")]
    [Arguments("let $($a, $b) := (1, 2) let $($c, $d) := ($b, $a) return ($c, $d)", "2 1")]
    public async Task Destructuring_ComposesWithTheOtherClauses(string query, string expected) =>
        await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Destructuring_DoesNotLeakTheTemporaryVariable() =>
        await Assert
            .That(RunAt("let $($a, $b) := (1, 2) return (let $c := 1 return $c, $a)", XQueryVersion.V40))
            .IsEqualTo(("1 1", string.Empty));

    private static (string Value, string Code) RunAt(string query, XQueryVersion level)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: level);
        if (!compiled.Success)
        {
            return (string.Empty, compiled.Diagnostic.Code);
        }

        try
        {
            using var context = new XPathEvaluationContext();
            return (Render(compiled.Program!.Evaluate(context)), string.Empty);
        }
        catch (XPathException failure)
        {
            return (string.Empty, failure.Diagnostic.Code);
        }
    }
}
