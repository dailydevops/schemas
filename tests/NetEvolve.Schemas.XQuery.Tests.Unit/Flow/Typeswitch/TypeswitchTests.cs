namespace NetEvolve.Schemas.XQuery.Tests.Unit.Flow.Typeswitch;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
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
