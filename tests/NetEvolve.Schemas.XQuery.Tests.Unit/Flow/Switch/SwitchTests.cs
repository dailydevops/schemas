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

    // XQuery 4.0: a case operand is an expression whose items are compared one by one, and the comparison is contextual equality (fn:compare returns zero, NaN equals NaN).
    [Test]
    [Arguments(
        "switch (\"Goose\") case \"Cow\" return \"Moo\" case \"Duck\", \"Goose\" return \"Quack\" default return \"?\"",
        "Quack"
    )]
    [Arguments(
        "switch (\"Duck\") case \"Cow\" return \"Moo\" case \"Duck\", \"Goose\" return \"Quack\" default return \"?\"",
        "Quack"
    )]
    [Arguments(
        "switch (\"Cat\") case \"Cow\" return \"Moo\" case \"Duck\", \"Goose\" return \"Quack\" default return \"?\"",
        "?"
    )]
    [Arguments("switch (3) case (1, 2, 3) return \"in\" default return \"out\"", "in")]
    [Arguments("switch (4) case (1, 2, 3) return \"in\" default return \"out\"", "out")]
    [Arguments("switch (3) case 1 to 5 return \"in\" default return \"out\"", "in")]
    [Arguments("switch (2) case (1, 2) case 3 return \"in\" default return \"out\"", "in")]
    [Arguments("switch (3) case (1, 2) case 3 return \"in\" default return \"out\"", "in")]
    [Arguments("switch (1) case (1, \"a\") return \"in\" default return \"out\"", "in")]
    [Arguments("switch (xs:double('NaN')) case (1, xs:double('NaN')) return \"nan\" default return \"out\"", "nan")]
    [Arguments("switch (()) case (1, 2) return \"in\" case () return \"empty\" default return \"out\"", "empty")]
    [Arguments("switch (1) case (()) return \"empty\" default return \"out\"", "out")]
    [Arguments("switch (<a>5</a>) case (5, \"5\") return \"in\" default return \"out\"", "in")]
    public async Task Switch40_CaseOperandWithSeveralItems_MatchesWhenAnyItemMatches(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (1) { case 1 return \"a\" case 2 return \"b\" default return \"c\" }", "a")]
    [Arguments("switch (2) { case 1 return \"a\" case 2 return \"b\" default return \"c\" }", "b")]
    [Arguments("switch (3) { case 1 return \"a\" case 2 return \"b\" default return \"c\" }", "c")]
    [Arguments("switch (2) { case 1 case 2 return \"a\" default return \"c\" }", "a")]
    [Arguments("switch (2) { case 1, 2 return \"a\" default return \"c\" }", "a")]
    [Arguments("switch (1) case 1 return \"a\" case 2 return \"b\" default return \"c\"", "a")]
    [Arguments("switch(1){case 1 return \"a\" default return \"c\"}", "a")]
    [Arguments("switch (1) { (: c :) case (: c :) 1 return (: c :) \"a\" (: c :) default return \"c\" (: c :) }", "a")]
    public async Task Switch40_BracedAndUnbracedForms_Evaluate(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (1) { case 2 return \"b\" }", "")]
    [Arguments("switch (()) { case 2 return \"b\" }", "")]
    [Arguments("switch (1) { case 1 return \"a\" }", "a")]
    [Arguments("count(switch (1) { case 2 return \"b\" })", "0")]
    [Arguments("(switch (1) { case 2 return \"b\" }, 7)", "7")]
    [Arguments("switch (2) { case 1 return \"a\" case 2 return \"b\" }", "b")]
    public async Task Switch40_BracedWithoutDefault_ReturnsTheEmptySequenceWhenNothingMatches(
        string query,
        string expected
    ) => await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (1) case 1 return \"a\"")]
    [Arguments("switch (1) case 1 return \"a\" case 2 return \"b\"")]
    [Arguments("switch (1) { }")]
    [Arguments("switch (1) { default return 0 }")]
    [Arguments("switch (1) { case 1 return 1 default return 0")]
    [Arguments("switch (1) { case 1 return 1 default return 0 } }")]
    [Arguments("switch (1) { case 1 return 1 case return 2 }")]
    [Arguments("switch (1) { case 1 return 1 default $d return $d }")]
    [Arguments("switch (1) { case 1 return 1 default return 0 default return 2 }")]
    [Arguments("switch (1) { case 1 return 1 default }")]
    [Arguments("switch (1) { case 1 return 1 default return }")]
    public async Task Switch40_IncompleteForm_IsASyntaxError(string query) =>
        await Assert.That(Run40(query).Code).IsEqualTo("XPST0003");

    // Without a comparand the switch value is the boolean true; the case values are atomized and compared, and their effective boolean value is not taken.
    [Test]
    [Arguments("switch () { case 1 gt 2 return \"gt\" case 1 lt 2 return \"lt\" default return \"ne\" }", "lt")]
    [Arguments("switch () { case 1 gt 2 return \"gt\" case 2 gt 3 return \"gt\" default return \"none\" }", "none")]
    [Arguments("switch () case 1 eq 1 return \"y\" default return \"n\"", "y")]
    [Arguments("switch () { case 1 eq 1 return \"y\" }", "y")]
    [Arguments("switch () { case 1 eq 2 return \"y\" }", "")]
    [Arguments("switch () { case 1 eq 2, 3 eq 3 return \"y\" default return \"n\" }", "y")]
    [Arguments("switch () { case (1 eq 2, 3 eq 4) return \"y\" default return \"n\" }", "n")]
    [Arguments("switch () { case true() return \"t\" default return \"n\" }", "t")]
    [Arguments("switch () { case false() return \"f\" default return \"n\" }", "n")]
    [Arguments("switch () { case 1 return \"one\" default return \"n\" }", "n")]
    [Arguments("switch () { case \"true\" return \"s\" default return \"n\" }", "n")]
    [Arguments("switch () { case <a/> return \"node\" default return \"n\" }", "n")]
    [Arguments("switch () { case () return \"empty\" default return \"n\" }", "n")]
    [Arguments("switch () { case xs:untypedAtomic('true') return \"u\" default return \"n\" }", "n")]
    [Arguments(
        "let $a := 1, $b := 2 return switch () { case $a lt $b return \"lesser\" case $a gt $b return \"greater\" default return \"equal\" }",
        "lesser"
    )]
    public async Task Switch40_OmittedComparand_ComparesTheCaseValuesWithTrue(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch ((1, 2)) { case 1 return \"a\" default return \"d\" }")]
    [Arguments("switch ((1, 2)) { case (1, 2) return \"a\" default return \"d\" }")]
    [Arguments("switch ((1, 2)) case () return \"a\" default return \"d\"")]
    [Arguments("switch ((1, 2)) { case 1 return \"a\" }")]
    public async Task Switch40_ComparandWithSeveralItems_RaisesXPTY0004(string query) =>
        await Assert.That(Run40(query).Code).IsEqualTo("XPTY0004");

    // The comparand is evaluated first and once, the case operands in source order, and an operand behind the match is never evaluated.
    [Test]
    [Arguments("switch (1) { case 1 case error() return \"ok\" default return \"d\" }", "ok")]
    [Arguments("switch (1) { case 1 return \"ok\" case error() return \"no\" default return error() }", "ok")]
    [Arguments("switch (2) { case 1 return error() case 2 return \"ok\" case error() return error() }", "ok")]
    [Arguments("switch (3) { case 1 return error() case 2 return error() }", "")]
    [Arguments("switch () { case 1 eq 1 return \"ok\" case error() return error() }", "ok")]
    public async Task Switch40_OperandsAndBranchesBehindTheMatch_AreNotEvaluated(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("switch (error()) { case 1 return 1 }")]
    [Arguments("switch (1) { case 1, error() return \"ok\" default return \"d\" }")]
    [Arguments("switch (1) { case (1, error()) return \"ok\" default return \"d\" }")]
    [Arguments("switch (1) { case error() return 1 case 1 return 2 }")]
    [Arguments("switch (1) { case (2, error()) return 1 case 1 return 2 }")]
    [Arguments("switch (1) { case 1 return error() }")]
    [Arguments("switch () { case error() return 1 default return 2 }")]
    public async Task Switch40_ErrorsBeforeOrInTheEffectiveCase_Propagate(string query) =>
        await Assert.That(Run40(query).Code).IsNotEqualTo(string.Empty);

    [Test]
    [Arguments("switch (1) { case 1 return switch (2) { case 2 return \"inner\" } }", "inner")]
    [Arguments("switch (1) { case 1 return switch (2) { case 3 return \"inner\" } }", "")]
    [Arguments(
        "switch (1) { case 1 return switch (3) { case 3 return \"a\" default return \"b\" } default return \"c\" }",
        "a"
    )]
    [Arguments(
        "switch (2) case 1 return switch (1) { case 1 return \"a\" } case 2 return \"b\" default return \"c\"",
        "b"
    )]
    [Arguments(
        "switch (3) case 1 return switch (1) { case 1 return \"a\" } case 2 return \"b\" default return \"c\"",
        "c"
    )]
    [Arguments("switch (1) case 1 return switch (1) { case 1 return \"a\" } default return \"c\"", "a")]
    [Arguments("switch (2) case 1 return \"a\" default return switch (2) { case 2 return \"b\" }", "b")]
    [Arguments("(switch (1) { case 1 return \"a\" }, \"z\")", "a z")]
    [Arguments(
        "for $i in 1 to 3 return switch ($i) { case 1 return \"a\" case 2 return \"b\" default return \"c\" }",
        "a b c"
    )]
    [Arguments(
        "declare function local:f($x) { switch ($x) { case 1, 2 return \"low\" default return \"high\" } }; local:f(1), local:f(2), local:f(3)",
        "low low high"
    )]
    [Arguments(
        "declare function local:f($x) { switch ($x) { case 1 return \"one\" } }; (local:f(1), local:f(2), \"end\")",
        "one end"
    )]
    [Arguments("declare variable $v := switch (1) { case 1 return \"a\" }; $v", "a")]
    public async Task Switch40_BracedFormComposesWithOtherExpressions(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    // Under XQuery 3.0 the 4.0 forms are not read and the 3.0 behavior is unchanged.
    [Test]
    [Arguments("switch (1) { case 1 return \"a\" default return \"b\" }", "XPST0003")]
    [Arguments("switch () case 1 return \"a\" default return \"b\"", "XPST0003")]
    [Arguments("switch (2) case 1, 2 return \"a\" default return \"b\"", "XPST0003")]
    [Arguments("switch (1) case 1 return \"a\"", "XPST0003")]
    [Arguments("switch (1) case (1, 2) return \"a\" default return \"b\"", "XPTY0004")]
    public async Task Switch30_Version40Forms_AreNotRead(string query, string code) =>
        await Assert.That(Run30(query).Code).IsEqualTo(code);

    private static (string Value, string Code) Run40(string query)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: XQueryVersion.V40);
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
