namespace NetEvolve.Schemas.XQuery.Tests.Unit.Prolog.Functions;

using NetEvolve.Schemas.XQuery.Api;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>
/// Under XQuery 4.0 a user-defined function reads the part of the focus that its defaults read, so two partial applications of it with
/// identical bound values are equivalent when that part is the same; a function that reads more of the focus stays "not equivalent".
/// </summary>
public class PartialApplicationEquivalenceTests
{
    [Test]
    [Arguments(
        "declare function local:f($a, $b := .) { $a + $b }; let $f := (1, 1) ! local:f(?) return string(deep-equal($f[1], $f[2]))",
        "true"
    )]
    [Arguments(
        "declare function local:f($a, $b := 1) { $a + $b }; let $f := (1, 2) ! local:f(?) return string(deep-equal($f[1], $f[2]))",
        "true"
    )]
    [Arguments(
        "declare function local:f($a, $b) { $a + $b }; let $f := (1, 2) ! local:f(?, 2) return string(deep-equal($f[1], $f[2]))",
        "true"
    )]
    [Arguments(
        "declare function local:f($a, $b := .) { $a + $b }; let $f := (1, 2) ! local:f(?) return string(deep-equal($f[1], $f[2]))",
        "false"
    )]
    [Arguments(
        "declare function local:f($a, $b := position()) { $a + $b }; let $f := (1, 1) ! local:f(?) return string(deep-equal($f[1], $f[2]))",
        "false"
    )]
    [Arguments(
        "declare function local:f($a, $b := (., 1)[1]) { $a + $b }; let $f := (1, 1) ! local:f(?) return string(deep-equal($f[1], $f[2]))",
        "false"
    )]
    public async Task DeepEqual_OfPartialApplications_UnderVersion40_ComparesTheFocusThatTheDefaultsRead(
        string query,
        string expected
    ) => await Assert.That(RunAt(query, XQueryVersion.V40)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "declare function local:f($a, $b) { $a + $b }; let $f := (1, 1) ! local:f(?, 2) return string(deep-equal($f[1], $f[2]))"
    )]
    public async Task DeepEqual_OfPartialApplications_UnderVersion31_StaysUnchanged(string query) =>
        await Assert.That(RunAt(query, XQueryVersion.V31)).IsEqualTo((string.Empty, "FOTY0015"));
}
