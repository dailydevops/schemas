namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Switch;

using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

/// <summary>The switch expression of XQuery 3.0, section 3.16: atomization, <c>eq</c>-based matching with NaN equal to NaN, and lazy branches.</summary>
public class SwitchTests
{
    [Test]
    [Arguments("switch (1) case 1 return \"one\" case 2 return \"two\" default return \"other\"", "one")]
    [Arguments("switch (2) case 1 return \"one\" case 2 return \"two\" default return \"other\"", "two")]
    [Arguments("switch (3) case 1 return \"one\" case 2 return \"two\" default return \"other\"", "other")]
    [Arguments("switch (\"b\") case \"a\" return 1 case \"b\" return 2 default return 3", "2")]
    [Arguments("switch (1) case 1.0 return \"eq\" default return \"ne\"", "eq")]
    [Arguments("switch (1) case 1.0e0 return \"eq\" default return \"ne\"", "eq")]
    [Arguments("switch (true()) case false() return 0 case true() return 1 default return 2", "1")]
    [Arguments("switch (1) case 1 return \"first\" case 1 return \"second\" default return \"d\"", "first")]
    public async Task Switch_MatchingCase_ReturnsItsBranch(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (3) case 1 case 2 case 3 return \"low\" case 4 return \"four\" default return \"d\"", "low")]
    [Arguments("switch (4) case 1 case 2 case 3 return \"low\" case 4 return \"four\" default return \"d\"", "four")]
    [Arguments("switch (9) case 1 case 2 case 3 return \"low\" case 4 return \"four\" default return \"d\"", "d")]
    [Arguments("switch (\"x\") case \"a\" case \"x\" return 1 default return 2", "1")]
    public async Task Switch_SeveralCaseOperandsPerBranch_AnyOfThemMatches(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (()) case () return \"empty\" default return \"d\"", "empty")]
    [Arguments("switch (()) case 1 return \"one\" default return \"d\"", "d")]
    [Arguments("switch (1) case () return \"empty\" default return \"d\"", "d")]
    [Arguments("switch (()) case 1 case () return \"empty\" default return \"d\"", "empty")]
    [Arguments("switch (()) case (()) return \"empty\" default return \"d\"", "empty")]
    [Arguments("switch (()) case 1 return \"one\" default return \"d\"", "d")]
    public async Task Switch_EmptyOperand_MatchesOnlyAnEmptyCase(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (xs:double('NaN')) case xs:double('NaN') return \"nan\" default return \"d\"", "nan")]
    [Arguments("switch (xs:float('NaN')) case xs:double('NaN') return \"nan\" default return \"d\"", "nan")]
    [Arguments("switch (xs:double('NaN')) case 1 return \"one\" default return \"d\"", "d")]
    [Arguments("switch (1) case xs:double('NaN') return \"nan\" default return \"d\"", "d")]
    [Arguments("switch (xs:double('INF')) case xs:double('INF') return \"inf\" default return \"d\"", "inf")]
    public async Task Switch_NaN_MatchesNaN(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    // Values that cannot be compared with eq are different, not an error.
    [Test]
    [Arguments("switch (1) case \"1\" return \"string\" default return \"d\"", "d")]
    [Arguments("switch (\"1\") case 1 return \"one\" default return \"d\"", "d")]
    [Arguments("switch (true()) case 1 return \"one\" default return \"d\"", "d")]
    [Arguments("switch (xs:untypedAtomic('a')) case \"a\" return \"s\" default return \"d\"", "s")]
    [Arguments("switch (xs:date('2020-01-01')) case xs:date('2020-01-01') return \"y\" default return \"n\"", "y")]
    [Arguments("switch (xs:date('2020-01-01')) case \"2020-01-01\" return \"y\" default return \"n\"", "n")]
    public async Task Switch_IncomparableValues_AreNotEqual(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "switch (<a>5</a>) case 5 return \"number\" case \"5\" return \"string\" default return \"d\"",
        "string"
    )]
    [Arguments("switch (data(<a>5</a>)) case \"5\" return \"string\" default return \"d\"", "string")]
    [Arguments("switch ((1)) case (1) return \"paren\" default return \"d\"", "paren")]
    [Arguments(
        "switch (xs:untypedAtomic('1')) case xs:untypedAtomic('1') return \"same\" default return \"d\"",
        "same"
    )]
    public async Task Switch_Operands_AreAtomized(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch ((1, 2)) case 1 return \"one\" default return \"d\"")]
    [Arguments("switch ((1, 2)) case () return \"empty\" default return \"d\"")]
    [Arguments("switch (1) case (1, 2) return \"one\" default return \"d\"")]
    [Arguments("switch (3) case 1 case (1, 2) return \"one\" default return \"d\"")]
    [Arguments("switch (3) case 3 case (1, 2) return \"one\" default return \"d\"", false)]
    public async Task Switch_MoreThanOneItem_RaisesXPTY0004(string query, bool raises = true) =>
        await Assert.That(Run30(query).Code).IsEqualTo(raises ? "XPTY0004" : string.Empty);

    // Only the chosen branch runs; the others, and the case operands behind the match, are not evaluated.
    [Test]
    [Arguments("switch (1) case 1 return \"ok\" case 2 return error() default return error()", "ok")]
    [Arguments("switch (2) case 1 return error() case 2 return \"ok\" default return error()", "ok")]
    [Arguments("switch (3) case 1 return error() case 2 return error() default return \"ok\"", "ok")]
    [Arguments("switch (1) case 1 case error() return \"ok\" default return \"d\"", "ok")]
    [Arguments("switch (1) case 1 return \"ok\" case error() return \"no\" default return \"d\"", "ok")]
    [Arguments("switch (1) case 1 return \"ok\" case (1, 2) return \"no\" default return \"d\"", "ok")]
    [Arguments("switch (1) case 1 return \"ok\" case 1 div 0 return \"no\" default return \"d\"", "ok")]
    public async Task Switch_OtherBranches_RaiseNoError(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (1) case 1 return error() default return \"d\"")]
    [Arguments("switch (2) case 1 return \"d\" default return error()")]
    [Arguments("switch (error()) case 1 return \"d\" default return \"d\"")]
    public async Task Switch_ChosenBranchOrOperand_RaisesItsError(string query) =>
        await Assert.That(Run30(query).Code).IsNotEqualTo(string.Empty);

    [Test]
    [Arguments("switch (1) case 1 return (1, 2, 3) default return 0", "1 2 3")]
    [Arguments("switch (1) case 1 return () default return 0", "")]
    [Arguments("switch (2) case 1 return 0 default return (4, 5)", "4 5")]
    [Arguments(
        "switch (1) case 1 return switch (2) case 2 return \"inner\" default return \"x\" default return \"y\"",
        "inner"
    )]
    [Arguments(
        "for $i in (1, 2, 3) return switch ($i) case 1 return \"a\" case 2 return \"b\" default return \"c\"",
        "a b c"
    )]
    [Arguments("let $v := 7 return switch ($v) case 7 return $v * 2 default return 0", "14")]
    [Arguments(
        "declare function local:f($x) { switch ($x) case 1 return \"one\" default return \"many\" }; local:f(1), local:f(2)",
        "one many"
    )]
    public async Task Switch_ComposesWithOtherExpressions(string query, string expected) =>
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (1) default return 0")]
    [Arguments("switch (1) case 1 return 1")]
    [Arguments("switch (1) case return 1 default return 0")]
    [Arguments("switch (1) case 1 default return 0")]
    [Arguments("switch (1) case 1 return default return 0")]
    [Arguments("switch () case 1 return 1 default return 0")]
    [Arguments("switch (1) case 1 return 1 default $d return $d")]
    public async Task Switch_IncompleteForm_IsASyntaxError(string query) =>
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");

    // `switch` is no keyword under XQuery 1.0, so the form is not read there.
    [Test]
    public async Task Switch_UnderVersion10_IsNotRead() =>
        await Assert.That(Run("switch (1) case 1 return \"one\" default return \"d\"").Code).IsNotEqualTo(string.Empty);

    [Test]
    [Arguments("switch (1) case 1 return \"a\" default return \"b\"", "a")]
    public async Task Switch_InAPrologVariable_Evaluates(string expression, string expected) =>
        await Assert.That(Run30($"declare variable $v := {expression}; $v")).IsEqualTo((expected, string.Empty));

    private static (string Value, string Code) Run30(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V30);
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
