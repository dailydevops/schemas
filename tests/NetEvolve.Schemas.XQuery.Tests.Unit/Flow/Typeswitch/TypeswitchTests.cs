namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Typeswitch;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Flow.Typeswitch;
using NetEvolve.Schemas.XQuery.Syntax;
using NetEvolve.Schemas.XQuery.Tests.Unit.Compilation;
using NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Compilation.QueryFixture;

public class TypeswitchTests
{
    [Test]
    [Arguments("typeswitch (1) case xs:string return \"s\" case xs:integer return \"i\" default return \"d\"", "i")]
    [Arguments(
        "typeswitch (1) case xs:decimal return \"first\" case xs:integer return \"second\" default return \"d\"",
        "first"
    )]
    [Arguments("typeswitch (\"a\") case xs:integer return 1 case xs:string return 2 default return 3", "2")]
    [Arguments("typeswitch (1.5e0) case xs:integer return 1 case xs:string return 2 default return 3", "3")]
    [Arguments("typeswitch (()) case xs:integer return 1 case empty-sequence() return 2 default return 3", "2")]
    [Arguments("typeswitch ((1, 2)) case xs:integer return 1 case xs:integer+ return 2 default return 3", "2")]
    public async Task Typeswitch_FirstMatchingCaseWins_ElseDefault(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("typeswitch (5) case $i as xs:integer return $i + 1 default return 0", "6")]
    [Arguments(
        "typeswitch (\"x\") case $i as xs:integer return $i case $s as xs:string return concat($s, \"y\") default return 0",
        "xy"
    )]
    [Arguments("typeswitch ((1, 2)) case $s as xs:integer* return count($s) default return 0", "2")]
    [Arguments("typeswitch (()) case $o as xs:integer? return count($o) default return 9", "0")]
    [Arguments("typeswitch (true()) case xs:integer return 1 default $d return $d", "true")]
    [Arguments("typeswitch (3) case xs:string return 1 default $d return $d * 2", "6")]
    [Arguments("typeswitch (1) case $v as xs:integer return $v case $v as xs:string return $v default return 0", "1")]
    [Arguments(
        "typeswitch (\"a\") case $v as xs:integer return $v case $v as xs:string return concat($v, $v) default return 0",
        "aa"
    )]
    public async Task Typeswitch_CaseAndDefaultVariables_AreBoundToTheOperand(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("typeswitch (1) case node() return \"n\" case item() return \"i\" default return \"d\"", "i")]
    public async Task Typeswitch_CaseOnANodeKindTest_RejectsAnAtomicValue(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    // The context item is a node of <r xmlns:p="urn:p"><p:c p:a="1">t</p:c></r>; the constructors are not part of this work package.
    [Test]
    [Arguments(
        0,
        "typeswitch (.) case element() return \"e\" case document-node() return \"doc\" default return \"d\"",
        "doc"
    )]
    [Arguments(1, "typeswitch (.) case text() return \"t\" case element() return \"e\" default return \"d\"", "e")]
    [Arguments(1, "typeswitch (.) case element(c) return \"c\" case element(r) return \"r\" default return \"d\"", "r")]
    [Arguments(2, "typeswitch (.) case element(r) return \"r\" case node() return \"n\" default return \"d\"", "n")]
    [Arguments(3, "typeswitch (.) case element() return \"e\" case text() return \"t\" default return \"d\"", "t")]
    [Arguments(
        4,
        "typeswitch (.) case element() return \"e\" case attribute() return \"at\" default return \"d\"",
        "at"
    )]
    [Arguments(4, "typeswitch (.) case attribute(b) return \"b\" default return \"d\"", "d")]
    [Arguments(2, "typeswitch (.) case $n as element() return name($n) default return \"d\"", "p:c")]
    public async Task Typeswitch_CaseOnANodeKindTest_MatchesTheNode(int node, string query, string expected)
    {
        var document = ConstructionTestSupport.SourceTree();
        var item = node switch
        {
            0 => document,
            1 => document.Child(0),
            2 => document.Child(0).Child(0),
            3 => document.Child(0).Child(0).Child(0),
            _ => document.Child(0).Child(0).FirstAttribute,
        };
        var compiled = XQueryCompiler.TryCompile(query);
        using var context = new XPathEvaluationContext();
        context.SetContextItem(XdmItem.FromNode(new XPathNode(item)));

        var result = Render(compiled.Program!.Evaluate(context));

        await Assert.That(result).IsEqualTo(expected);
    }

    [Test]
    public async Task Typeswitch_TheOperandIsEvaluatedOnce()
    {
        var before = TestOnlyExtensions.CountedEvaluations;

        var result = Run(
            "typeswitch (xqtest-counted()) case xs:integer return 1 case xs:decimal return 2 case xs:string return 3 default return 4"
        );

        await Assert.That(result).IsEqualTo(("3", string.Empty));
        await Assert.That(TestOnlyExtensions.CountedEvaluations - before).IsEqualTo(1);
    }

    [Test]
    public async Task Typeswitch_TheOperandIsEvaluatedOnceWhenTheDefaultRuns()
    {
        var before = TestOnlyExtensions.CountedEvaluations;

        var result = Run("typeswitch (xqtest-counted()) case xs:integer return 1 default $d return $d");

        await Assert.That(result).IsEqualTo(("counted", string.Empty));
        await Assert.That(TestOnlyExtensions.CountedEvaluations - before).IsEqualTo(1);
    }

    [Test]
    [Arguments("typeswitch (1) case $v as xs:integer return 1 default return $v", "XPST0008")]
    [Arguments("typeswitch (1) case $v as xs:string return 1 case xs:integer return $v default return 0", "XPST0008")]
    [Arguments("typeswitch (1) case xs:integer return 1 default $d return 0 , $d", "XPST0008")]
    [Arguments("typeswitch (1) case $v as xs:integer return 1 default return 0, $v", "XPST0008")]
    [Arguments("typeswitch ($v) case $v as xs:integer return 1 default return 0", "XPST0008")]
    [Arguments("typeswitch (1) case xs:integer return 1", "XPST0003")]
    [Arguments("typeswitch (1) default return 1 case xs:integer return 2", "XPST0003")]
    [Arguments("typeswitch (1) default return", "XPST0003")]
    [Arguments("typeswitch () default return 1", "XPST0003")]
    [Arguments("typeswitch (1) case xs:integer 1 default return 0", "XPST0003")]
    [Arguments("typeswitch (1) case $v xs:integer return 1 default return 0", "XPST0003")]
    [Arguments("typeswitch (1) case xs:integer return 1 default $ return 0", "XPST0003")]
    public async Task Typeswitch_StaticErrors_UseTheSpecifiedCodes(string query, string code) =>
        await Assert.That(Run(query).Code).IsEqualTo(code);

    [Test]
    public async Task Typeswitch_VariablesAreNotLeftBehindAndTheOuterBindingIsRestored()
    {
        await Assert
            .That(Run("let $v := 7 return (typeswitch (1) case $v as xs:integer return $v + 1 default return 0, $v)"))
            .IsEqualTo(("2 7", string.Empty));
        await Assert
            .That(Run("let $d := 7 return (typeswitch (\"a\") case xs:integer return 0 default $d return $d, $d)"))
            .IsEqualTo(("a 7", string.Empty));
    }

    [Test]
    [Arguments("typeswitch (1) case xs:integer return 1 default return 2", "1")]
    [Arguments(
        "for $i in (1, \"a\", 2.5) return typeswitch ($i) case xs:integer return \"i\" case xs:string return \"s\" default return \"o\"",
        "i s o"
    )]
    [Arguments(
        "typeswitch (typeswitch (1) case xs:integer return \"a\" default return \"b\") case xs:string return \"outer\" default return \"no\"",
        "outer"
    )]
    [Arguments("(: c :) typeswitch (1) (: c :) case (: c :) xs:integer (: c :) return (: c :) 5 default return 6", "5")]
    public async Task Typeswitch_ComposesWithOtherExpressions(string query, string expected) =>
        await Assert.That(Run(query)).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Typeswitch_SyntaxNode_ExposesItsChildrenAndAcceptsVisitors()
    {
        var parsed = XQueryParser.TryParse(
            "typeswitch (1) case $a as xs:integer return 2 case xs:string return 3 default $d return 4",
            out var module,
            out _,
            XPathStaticContext.Default.MaxRecursionDepth
        );
        var node = (TypeswitchExpression)module!.Body;
        var visitor = new CountingVisitor();
        var resultVisitor = new CountingResultVisitor();

        node.Accept(visitor);
        var result = node.Accept(resultVisitor);

        await Assert.That(parsed).IsTrue();
        await Assert.That(node.Cases.Count).IsEqualTo(2);
        await Assert.That(node.Cases[0].Variable).IsNotNull();
        await Assert.That(node.Cases[1].Variable).IsNull();
        await Assert.That(node.DefaultVariable).IsNotNull();
        await Assert.That(node.Children.Count).IsEqualTo(6);
        await Assert.That(visitor.Visited).IsEqualTo(1);
        await Assert.That(result).IsEqualTo(1);
    }

    // XQuery 4.0: the clauses may be enclosed in curly brackets, and the default clause is then optional.
    [Test]
    [Arguments("typeswitch (1) { case xs:string return \"s\" case xs:integer return \"i\" default return \"d\" }", "i")]
    [Arguments(
        "typeswitch (1.5) { case xs:string return \"s\" case xs:integer return \"i\" default return \"d\" }",
        "d"
    )]
    [Arguments("typeswitch (1) { case xs:string return \"s\" case xs:integer return \"i\" }", "i")]
    [Arguments("typeswitch (1.5) { case xs:string return \"s\" case xs:integer return \"i\" }", "")]
    [Arguments("typeswitch (()) { case xs:integer return \"i\" }", "")]
    [Arguments("typeswitch (()) { case empty-sequence() return \"e\" }", "e")]
    [Arguments("count(typeswitch (1.5) { case xs:string return \"s\" })", "0")]
    [Arguments("(typeswitch (1.5) { case xs:string return \"s\" }, 7)", "7")]
    [Arguments("typeswitch (1) { case $i as xs:integer return $i + 1 }", "2")]
    [Arguments("typeswitch (\"x\") { case $i as xs:integer return $i default $d return concat($d, $d) }", "xx")]
    [Arguments("typeswitch(1){case xs:integer return \"i\"}", "i")]
    [Arguments("typeswitch (1) case xs:string return \"s\" case xs:integer return \"i\" default return \"d\"", "i")]
    [Arguments("typeswitch (1) { (: c :) case (: c :) xs:integer (: c :) return (: c :) 5 (: c :) }", "5")]
    public async Task Typeswitch40_BracedForm_Evaluates(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("typeswitch (1) case xs:integer return 1")]
    [Arguments("typeswitch (1) case $i as xs:integer return $i")]
    [Arguments("typeswitch (1) { }")]
    [Arguments("typeswitch (1) { default return 0 }")]
    [Arguments("typeswitch (1) { default $d return $d }")]
    [Arguments("typeswitch (1) { case xs:integer return 1 default return 0")]
    [Arguments("typeswitch (1) { case xs:integer return 1 default return 0 } }")]
    [Arguments("typeswitch (1) { case xs:integer return 1 default return 0 default return 2 }")]
    [Arguments("typeswitch (1) { case xs:integer return 1 default }")]
    [Arguments("typeswitch (1) { case xs:integer return 1 default $ return 0 }")]
    [Arguments("typeswitch (1) { case xs:integer | return 1 }")]
    [Arguments("typeswitch (1) { case | xs:integer return 1 }")]
    [Arguments("typeswitch (1) { case $v xs:string | xs:integer return 1 }")]
    public async Task Typeswitch40_IncompleteForm_IsASyntaxError(string query) =>
        await Assert.That(Run40(query).Code).IsEqualTo("XPST0003");

    // XQuery 4.0: a case clause names a union of sequence types and matches when the value matches any of them.
    [Test]
    [Arguments("typeswitch (1) case xs:string | xs:integer return \"u\" default return \"d\"", "u")]
    [Arguments("typeswitch (\"a\") case xs:string | xs:integer return \"u\" default return \"d\"", "u")]
    [Arguments("typeswitch (true()) case xs:string | xs:integer return \"u\" default return \"d\"", "d")]
    [Arguments("typeswitch (true()) case xs:string | xs:integer | xs:boolean return \"u\" default return \"d\"", "u")]
    [Arguments("typeswitch (true()) case xs:string|xs:integer|xs:boolean return \"u\" default return \"d\"", "u")]
    [Arguments("typeswitch ((1, 2)) case xs:string | xs:integer+ return \"u\" default return \"d\"", "u")]
    [Arguments("typeswitch ((1, 2)) case xs:string | xs:integer return \"u\" default return \"d\"", "d")]
    [Arguments("typeswitch (()) case xs:string | empty-sequence() return \"u\" default return \"d\"", "u")]
    [Arguments("typeswitch (()) case xs:string+ | xs:integer* return \"u\" default return \"d\"", "u")]
    [Arguments("typeswitch (1) case xs:string? | xs:integer? return \"u\" default return \"d\"", "u")]
    [Arguments("typeswitch (<a/>) case xs:string | element() return \"u\" default return \"d\"", "u")]
    [Arguments(
        "typeswitch (1) case xs:string | xs:boolean return \"first\" case xs:integer | xs:double return \"second\" default return \"d\"",
        "second"
    )]
    [Arguments("typeswitch (1) { case xs:string | xs:boolean return \"u\" }", "")]
    [Arguments("typeswitch (1) { case xs:string | xs:integer return \"u\" }", "u")]
    public async Task Typeswitch40_UnionOfTypes_MatchesWhenAnyTypeMatches(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("typeswitch (1) case $v as xs:string | xs:integer return $v + 1 default return 0", "2")]
    [Arguments("typeswitch (\"a\") case $v as xs:string | xs:integer return concat($v, \"b\") default return 0", "ab")]
    [Arguments("typeswitch (1) { case $v as xs:string | xs:integer return $v }", "1")]
    [Arguments("typeswitch ((1, \"a\")) case $v as xs:integer* | xs:string* return count($v) default return 0", "0")]
    [Arguments("typeswitch ((1, 2)) case $v as xs:string* | xs:integer* return count($v) default return 0", "2")]
    [Arguments("typeswitch (true()) case $v as xs:string | xs:integer return $v default $d return not($d)", "false")]
    [Arguments(
        "typeswitch (1) case $v as xs:string | xs:boolean return $v case $v as xs:integer | xs:double return $v * 3 default return 0",
        "3"
    )]
    public async Task Typeswitch40_UnionWithAVariable_BindsTheWholeValue(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    // XQuery 4.0 item types in a case clause.
    [Test]
    [Arguments("typeswitch (map { 'a': 1 }) { case map(*) return \"map\" default return \"d\" }", "map")]
    [Arguments(
        "typeswitch (map { 'a': 1 }) { case map(xs:string, xs:integer) return \"map\" default return \"d\" }",
        "map"
    )]
    [Arguments(
        "typeswitch (map { 'a': 1 }) { case map(xs:string, xs:string) return \"map\" default return \"d\" }",
        "d"
    )]
    [Arguments("typeswitch (map { 'a': 1 }) { case array(*) return \"array\" case map(*) return \"map\" }", "map")]
    [Arguments("typeswitch ([1, 2]) { case array(*) return \"array\" default return \"d\" }", "array")]
    [Arguments("typeswitch ([1, 2]) { case array(xs:integer) return \"array\" default return \"d\" }", "array")]
    [Arguments("typeswitch ([1, 2]) { case array(xs:string) return \"array\" default return \"d\" }", "d")]
    [Arguments("typeswitch ([1, 2]) { case map(*) return \"map\" }", "")]
    [Arguments(
        "typeswitch (map { 'a': 1 }) { case record(a as xs:integer) return \"rec\" default return \"d\" }",
        "rec"
    )]
    [Arguments(
        "typeswitch (map { 'a': 'x' }) { case record(a as xs:integer) return \"rec\" default return \"d\" }",
        "d"
    )]
    [Arguments(
        "typeswitch (map { 'a': 1, 'b': 2 }) { case record(a as xs:integer) return \"rec\" default return \"d\" }",
        "d"
    )]
    [Arguments("typeswitch (map { }) { case record(a as xs:integer) return \"rec\" default return \"d\" }", "d")]
    [Arguments("typeswitch (\"red\") { case enum('red', 'green') return \"enum\" default return \"d\" }", "enum")]
    [Arguments("typeswitch (\"blue\") { case enum('red', 'green') return \"enum\" default return \"d\" }", "d")]
    [Arguments("typeswitch (1) { case enum('red', 'green') return \"enum\" }", "")]
    [Arguments("typeswitch (1) { case (xs:string | xs:integer) return \"choice\" default return \"d\" }", "choice")]
    [Arguments("typeswitch (true()) { case (xs:string | xs:integer) return \"choice\" default return \"d\" }", "d")]
    [Arguments(
        "typeswitch ((1, \"a\")) { case (xs:string | xs:integer)+ return \"choice\" default return \"d\" }",
        "choice"
    )]
    [Arguments(
        "typeswitch (true()) { case (xs:string | xs:integer) | xs:boolean return \"u\" default return \"d\" }",
        "u"
    )]
    [Arguments("typeswitch (map { 'a': 1 }) { case $m as record(a as xs:integer) return $m?a + 1 }", "2")]
    [Arguments("typeswitch ([1, 2]) { case $a as array(xs:integer) return array:size($a) }", "2")]
    [Arguments(
        "typeswitch (map { 'a': 1 }) { case array(*) | map(*) return \"either\" default return \"d\" }",
        "either"
    )]
    [Arguments("typeswitch ([1]) { case array(*) | map(*) return \"either\" default return \"d\" }", "either")]
    [Arguments("typeswitch (fn:true#0) { case function(*) return \"fn\" default return \"d\" }", "fn")]
    public async Task Typeswitch40_ItemTypesOfXQuery40_AreMatched(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments(
        "typeswitch (1) { case $v as xs:integer return $v case $v as xs:string return $v default return 0 }",
        "1"
    )]
    [Arguments(
        "typeswitch (1) { case xs:integer return typeswitch (\"a\") { case xs:string return \"inner\" } }",
        "inner"
    )]
    [Arguments("typeswitch (1) { case xs:integer return typeswitch (\"a\") { case xs:integer return \"inner\" } }", "")]
    [Arguments(
        "typeswitch (1) case xs:string return \"s\" default return typeswitch (2) { case xs:integer return \"i\" }",
        "i"
    )]
    [Arguments(
        "typeswitch (\"a\") case xs:string return typeswitch (2) { case xs:integer return \"i\" } case xs:integer return \"n\" default return \"d\"",
        "i"
    )]
    [Arguments(
        "typeswitch (1) case xs:string return typeswitch (2) { case xs:integer return \"i\" } case xs:integer return \"n\" default return \"d\"",
        "n"
    )]
    [Arguments(
        "for $i in (1, \"a\", 2.5) return typeswitch ($i) { case xs:integer return \"i\" case xs:string return \"s\" }",
        "i s"
    )]
    [Arguments(
        "declare function local:f($x) { typeswitch ($x) { case xs:integer | xs:decimal return \"num\" } }; (local:f(1), local:f(\"a\"), \"end\")",
        "num end"
    )]
    [Arguments("let $v := 7 return (typeswitch (1) { case $v as xs:integer return $v + 1 }, $v)", "2 7")]
    public async Task Typeswitch40_BracedFormComposesWithOtherExpressions(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("typeswitch (1) { case xs:integer return 1 case xs:string return error() default return error() }", "1")]
    [Arguments(
        "typeswitch (\"a\") { case xs:integer return error() case xs:string return 2 default return error() }",
        "2"
    )]
    [Arguments("typeswitch (1.5) { case xs:integer return error() }", "")]
    public async Task Typeswitch40_OnlyTheEffectiveCaseIsEvaluated(string query, string expected) =>
        await Assert.That(Run40(query)).IsEqualTo((expected, string.Empty));

    // The 1.0 form is unchanged, and the 4.0 forms are not read under the lower levels.
    [Test]
    [Arguments("typeswitch (1) { case xs:integer return 1 default return 0 }")]
    [Arguments("typeswitch (1) { case xs:integer return 1 }")]
    public async Task Typeswitch_Version40Forms_AreNotReadUnderTheLowerLevels(string query)
    {
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");
        await Assert.That(Run31(query).Code).IsEqualTo("XPST0003");
    }

    // XQuery 3.0 and 3.1 read a union of sequence types in a case clause, XQuery 1.0 does not.
    [Test]
    [Arguments("typeswitch (1) case xs:string | xs:integer return 1 default return 0")]
    [Arguments("typeswitch (1) case $v as xs:string | xs:integer return $v default return 0")]
    public async Task Typeswitch_UnionOfTypes_IsNotReadUnderXQuery10(string query) =>
        await Assert.That(Run(query).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("typeswitch (<e/>) case $i as xs:integer | xs:string return $i default $v return 0", "0")]
    [Arguments("typeswitch (<e/>) case xs:integer | xs:string return 1 default $v return 0", "0")]
    [Arguments("typeswitch (47) case $i as xs:integer | xs:string return $i default $v return 0", "47")]
    [Arguments("typeswitch (47) case $i as xs:string | xs:integer return $i default $v return 0", "47")]
    [Arguments(
        "typeswitch (47) case $i as xs:string | xs:integer return $i case $i as xs:integer return $i + 1 default $v return 0",
        "47"
    )]
    [Arguments("typeswitch (xs:integer(47)) case $i as xs:decimal | xs:integer return $i default $v return 0", "47")]
    [Arguments(
        "for $x in (<e/>, 1, \"x\") return typeswitch ($x) case $i as xs:integer | xs:boolean | element() return 1 default $v return 0",
        "1 1 0"
    )]
    public async Task Typeswitch_UnionOfTypes_IsReadUnderXQuery30And31(string query, string expected)
    {
        await Assert.That(Run30(query)).IsEqualTo((expected, string.Empty));
        await Assert.That(Run31(query)).IsEqualTo((expected, string.Empty));
    }

    [Test]
    [Arguments("typeswitch (1) case xs:string | return 1 default return 0")]
    [Arguments("typeswitch (1) case | xs:integer return 1 default return 0")]
    public async Task Typeswitch_IncompleteUnion_IsASyntaxErrorUnderXQuery30And31(string query)
    {
        await Assert.That(Run30(query).Code).IsEqualTo("XPST0003");
        await Assert.That(Run31(query).Code).IsEqualTo("XPST0003");
    }

    [Test]
    public async Task Typeswitch40_SyntaxNode_ExposesEveryTypeOfAUnionAsAChild()
    {
        var parsed = XQueryParser.TryParse(
            "typeswitch (1) { case $a as xs:integer | xs:string | xs:boolean return 2 }",
            out var module,
            out _,
            XPathStaticContext.Default.MaxRecursionDepth,
            LanguageLevel.Apply(XPathStaticContext.Default, XQueryVersion.V40)
        );
        var node = (TypeswitchExpression)module!.Body;

        await Assert.That(parsed).IsTrue();
        await Assert.That(node.Cases.Count).IsEqualTo(1);
        await Assert.That(node.Cases[0].Types.Count).IsEqualTo(3);
        await Assert.That(node.DefaultResult).IsNull();

        // The operand, the three types, and the return expression.
        await Assert.That(node.Children.Count).IsEqualTo(5);
    }

    private static (string Value, string Code) Run40(string query) => RunAt(query, XQueryVersion.V40);

    private static (string Value, string Code) Run30(string query) => RunAt(query, XQueryVersion.V30);

    private static (string Value, string Code) Run31(string query) => RunAt(query, XQueryVersion.V31);

    private static (string Value, string Code) RunAt(string query, XQueryVersion version)
    {
        var compiled = XQueryCompiler.TryCompile(query, version: version);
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

    private sealed class CountingVisitor : SyntaxVisitor
    {
        public int Visited { get; private set; }

        public override void VisitExtension(SyntaxNode node) => Visited++;
    }

    private sealed class CountingResultVisitor : SyntaxVisitor<int>
    {
        public override int VisitExtension(SyntaxNode node) => 1;
    }
}
