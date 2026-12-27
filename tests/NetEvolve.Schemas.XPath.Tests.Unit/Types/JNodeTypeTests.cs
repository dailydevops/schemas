namespace NetEvolve.Schemas.XPath.Tests.Unit.Types;

using System;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Matching and subtyping of <c>jnode(...)</c> and the split of <c>node()</c> and <c>xnode()</c> (XPath 4.0, "JNode Types" and
/// "Subtyping JNodes"; qt4cg/qtspecs commit f0c99407), on synthetic maps and arrays.
/// </summary>
public class JNodeTypeTests
{
    private static readonly XPathStaticContext _statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("xs", TypeFixture.Xs)
        .WithNamespace("p", "urn:p")
        .Build();

    private static SequenceType ParseType(string type)
    {
        var text = $"() instance of {type}";
        return XPathParser.TryParse(text.AsSpan(), XPathVersion.V40, out var expression, out var diagnostic)
            ? ((InstanceOfExpression)expression!).Type
            : throw new InvalidOperationException(diagnostic.Code);
    }

    private static SequenceTypeMatcher Matcher(string type) => SequenceTypeMatcher.Create(ParseType(type), _statics);

    private static bool Subtype(string sub, string super) =>
        SequenceTypeInfo.Bind(ParseType(sub), _statics).IsSubtypeOf(SequenceTypeInfo.Bind(ParseType(super), _statics));

    private static XdmItem Text(string value) => XdmItem.FromString(value);

    private static XdmSequence MapValue() =>
        XdmSequence.Create(XdmItem.FromFunction(XdmMap.Empty.Put(Text("a"), XdmSequence.Create(Text("x")))));

    // A root over a map with the entry a and its child, and a root over an array with two members.
    private static XPathJNode MapRoot() => XPathJNode.Create(MapValue());

    private static XPathJNode ArrayRoot() =>
        XPathJNode.Create(
            XdmSequence.Create(
                XdmArray.Create([XdmSequence.Create(XdmItem.FromInteger(7)), XdmSequence.Create(Text("m"))]).ToItem()
            )
        );

    private static XdmItem Item(in XPathJNode node) => XdmItem.FromJNode(in node);

    private static XdmSequence Seq(in XPathJNode node) => XdmSequence.Create(Item(in node));

    private static XPathJNode FirstChild(in XPathJNode node)
    {
        foreach (var child in node.Children())
        {
            return child;
        }

        throw new InvalidOperationException();
    }

    [Test]
    [Arguments("jnode()", true)]
    [Arguments("jnode(*)", true)]
    [Arguments("jnode(())", true)]
    [Arguments("jnode(a)", false)]
    [Arguments("jnode(*, map(*))", true)]
    [Arguments("jnode(*, array(*))", false)]
    [Arguments("jnode((), map(*))", true)]
    [Arguments("jnode((), map(xs:string, xs:string*))", true)]
    [Arguments("jnode((), map(xs:string, xs:integer))", false)]
    [Arguments("jnode(*, item())", true)]
    [Arguments("node()", true)]
    [Arguments("xnode()", false)]
    [Arguments("item()", true)]
    [Arguments("xs:string", false)]
    public async Task Matches_RootOverAMap(string type, bool expected) =>
        await Assert.That(Matcher(type).Matches(Seq(MapRoot()))).IsEqualTo(expected);

    [Test]
    [Arguments("jnode(*)", true)]
    [Arguments("jnode(())", false)]
    [Arguments("jnode(a)", true)]
    [Arguments("jnode('a')", true)]
    [Arguments("jnode(b)", false)]
    [Arguments("jnode(1)", false)]
    [Arguments("jnode(a, xs:string)", true)]
    [Arguments("jnode(a, xs:integer)", false)]
    [Arguments("jnode(*, xs:string+)", true)]
    [Arguments("jnode(*, empty-sequence())", false)]
    [Arguments("jnode(a, xs:anyAtomicType)", true)]
    public async Task Matches_ChildOfAMapRoot(string type, bool expected)
    {
        var root = MapRoot();
        var child = FirstChild(root);

        await Assert.That(Matcher(type).Matches(Seq(child))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("jnode(1)", true)]
    [Arguments("jnode(1.0)", true)]
    [Arguments("jnode(1e0)", true)]
    [Arguments("jnode(2)", false)]
    [Arguments("jnode('1')", false)]
    [Arguments("jnode(1, xs:integer)", true)]
    [Arguments("jnode(1, xs:string)", false)]
    [Arguments("jnode(-1)", false)]
    public async Task Matches_ChildOfAnArrayRoot_ByNumericKey(string type, bool expected)
    {
        var root = ArrayRoot();
        var child = FirstChild(root);

        await Assert.That(Matcher(type).Matches(Seq(child))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("node()", true)]
    [Arguments("node()*", true)]
    [Arguments("xnode()", false)]
    [Arguments("jnode()", true)]
    [Arguments("(jnode() | xnode())", true)]
    [Arguments("(xnode() | xs:integer)", false)]
    public async Task Matches_NodeCoversJNodes_XNodeDoesNot(string type, bool expected) =>
        await Assert.That(Matcher(type).Matches(Seq(MapRoot()))).IsEqualTo(expected);

    [Test]
    [Arguments("node()", true)]
    [Arguments("xnode()", true)]
    [Arguments("jnode()", false)]
    [Arguments("jnode(*)", false)]
    [Arguments("element()", true)]
    [Arguments("text()", false)]
    public async Task Matches_AnElementNode_OnlyOnTheXNodeSideOfTheSplit(string type, bool expected) =>
        await Assert.That(Matcher(type).Matches(XdmSequence.Create(TypeFixture.Node("a")))).IsEqualTo(expected);

    [Test]
    [Arguments("jnode()", 1, true)]
    [Arguments("jnode()?", 1, true)]
    [Arguments("jnode()?", 2, false)]
    [Arguments("jnode()", 2, false)]
    [Arguments("jnode()*", 2, true)]
    [Arguments("jnode()+", 2, true)]
    [Arguments("jnode()+", 0, false)]
    [Arguments("jnode()*", 0, true)]
    public async Task Matches_Occurrence(string type, int count, bool expected)
    {
        var items = new XdmItem[count];
        for (var i = 0; i < count; i++)
        {
            items[i] = Item(i == 0 ? MapRoot() : ArrayRoot());
        }

        await Assert.That(Matcher(type).Matches(XdmSequence.Create(items))).IsEqualTo(expected);
    }

    [Test]
    [Arguments("1")]
    [Arguments("'a'")]
    [Arguments("map { 'a': 1 }")]
    [Arguments("[ 1 ]")]
    [Arguments("()")]
    public async Task InstanceOf_AValue_IsNoJNode(string value) =>
        await Assert
            .That(FunctionItemFixture.Run($"{value} instance of jnode()", version: XPathVersion.V40))
            .IsEqualTo("boolean:False");

    [Test]
    [Arguments("jtree(map { 'a': 1 }) instance of jnode()", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of jnode(())", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of jnode(*)", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of jnode(a)", "boolean:False")]
    [Arguments("jtree(map { 'a': 1 }) instance of jnode((), map(*))", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of jnode((), map(xs:string, xs:integer))", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of jnode((), array(*))", "boolean:False")]
    [Arguments("jtree([ 1, 2 ]) instance of jnode((), array(xs:integer))", "boolean:True")]
    [Arguments("jtree(1) instance of jnode((), xs:integer)", "boolean:True")]
    [Arguments("jtree((1, 2)) instance of jnode((), xs:integer+)", "boolean:True")]
    [Arguments("jtree(()) instance of jnode((), empty-sequence())", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of node()", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of xnode()", "boolean:False")]
    [Arguments("jtree(map { 'a': 1 }) instance of (jnode() | xnode())", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) treat as jnode(*) instance of jnode()", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of jnode()+", "boolean:True")]
    [Arguments("jtree(map { 'a': 1 }) instance of function(*)", "boolean:False")]
    [Arguments("jtree(map { 'a': 1 }) instance of map(*)", "boolean:False")]
    [Arguments("jtree(map { 'a': 1 }) instance of xs:anyAtomicType", "boolean:False")]
    public async Task InstanceOf_JTree_Evaluates(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    public async Task TreatAs_JNodeType_RaisesXPDY0050WhenTheValueDoesNotMatch() =>
        await Assert
            .That(FunctionItemFixture.Code("1 treat as jnode()", version: XPathVersion.V40))
            .IsEqualTo("XPDY0050");

    [Test]
    public async Task TreatAs_JNodeType_KeepsTheMatchingValue() =>
        await Assert
            .That(FunctionItemFixture.Code("jtree([ 1 ]) treat as jnode(())", version: XPathVersion.V40))
            .IsEmpty();

    [Test]
    [Arguments("jnode(k)", "jnode(*)", true)]
    [Arguments("jnode(k)", "jnode()", true)]
    [Arguments("jnode(*)", "jnode()", true)]
    [Arguments("jnode(())", "jnode(*)", true)]
    [Arguments("jnode(())", "jnode()", true)]
    [Arguments("jnode(*)", "jnode(())", false)]
    [Arguments("jnode()", "jnode(*)", true)]
    [Arguments("jnode(*)", "jnode(k)", false)]
    [Arguments("jnode(k)", "jnode(j)", false)]
    [Arguments("jnode(k)", "jnode(k)", true)]
    [Arguments("jnode('k')", "jnode(k)", true)]
    [Arguments("jnode(1)", "jnode(1.0)", true)]
    [Arguments("jnode(k, xs:integer)", "jnode(k, xs:decimal)", true)]
    [Arguments("jnode(k, xs:decimal)", "jnode(k, xs:integer)", false)]
    [Arguments("jnode(k, xs:integer)", "jnode(*, xs:decimal)", true)]
    [Arguments("jnode(*, xs:integer)", "jnode(k, xs:integer)", false)]
    [Arguments("jnode(k, xs:integer)", "jnode(k)", true)]
    [Arguments("jnode(k)", "jnode(k, xs:integer)", false)]
    [Arguments("jnode(k, xs:integer)", "jnode()", true)]
    [Arguments("jnode((), map(*))", "jnode(*, item()*)", true)]
    [Arguments("jnode()", "node()", true)]
    [Arguments("jnode(k)", "node()", true)]
    [Arguments("node()", "jnode()", false)]
    [Arguments("xnode()", "node()", true)]
    [Arguments("node()", "xnode()", false)]
    [Arguments("jnode()", "xnode()", false)]
    [Arguments("xnode()", "jnode()", false)]
    [Arguments("element()", "node()", true)]
    [Arguments("element()", "xnode()", true)]
    [Arguments("text()", "xnode()", true)]
    [Arguments("xnode()", "element()", false)]
    [Arguments("jnode()", "item()", true)]
    [Arguments("jnode()", "xs:anyAtomicType", false)]
    [Arguments("jnode()", "function(*)", false)]
    [Arguments("jnode()", "map(*)", false)]
    [Arguments("jnode()*", "node()*", true)]
    [Arguments("jnode()", "jnode()?", true)]
    [Arguments("jnode()?", "jnode()", false)]
    public async Task IsSubtypeOf_FollowsTheSubtypingRulesOfJNodes(string sub, string super, bool expected) =>
        await Assert.That(Subtype(sub, super)).IsEqualTo(expected);

    [Test]
    [Arguments("jnode(k)", "jnode(k)")]
    [Arguments("jnode(*, xs:string)", "jnode(*, xs:string)")]
    public async Task IsSubtypeOf_IsReflexive(string sub, string super) =>
        await Assert.That(Subtype(sub, super)).IsTrue();

    // fn:name takes XNodes only until the node functions are extended to JNodes, so its parameter is node() and xnode() at once.
    [Test]
    [Arguments("name#1 instance of function(xnode()?) as xs:string", "boolean:True")]
    [Arguments("name#1 instance of fn(xnode()?) as xs:string", "boolean:True")]
    [Arguments("name#1 instance of function(node()?) as xs:string", "boolean:True")]
    [Arguments("name#1 instance of function(element()?) as xs:string", "boolean:False")]
    [Arguments("name#1 instance of function(jnode()?) as xs:string", "boolean:False")]
    [Arguments("name#1 instance of function(xnode()) as xs:string", "boolean:False")]
    public async Task InstanceOf_FunctionTestWithNodeParameter_Evaluates(string expression, string expected) =>
        await Assert.That(FunctionItemFixture.Run(expression, version: XPathVersion.V40)).IsEqualTo(expected);

    [Test]
    public async Task Bind_JNodeTypeWithAnUnknownValueType_FailsWithXPST0051()
    {
        var exception = Assert.Throws<XPathException>(() => Matcher("jnode(*, xs:nope)"));

        await Assert.That(exception.Diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0051);
    }

    // A map with a boolean key, a QName key in no namespace, a QName key in a namespace, and a string key.
    private static XPathJNode KeyedRoot() =>
        XPathJNode.Create(
            XdmSequence.Create(
                XdmItem.FromFunction(
                    XdmMap
                        .Empty.Put(XdmItem.FromBoolean(true), XdmSequence.Create(XdmItem.FromInteger(1)))
                        .Put(
                            XdmItem.FromQName(new XdmQName(new XsdQName(null, "a"), null)),
                            XdmSequence.Create(XdmItem.FromInteger(2))
                        )
                        .Put(
                            XdmItem.FromQName(new XdmQName(new XsdQName("urn:p", "b"), "q")),
                            XdmSequence.Create(XdmItem.FromInteger(3))
                        )
                        .Put(Text("a"), XdmSequence.Create(XdmItem.FromInteger(4)))
                )
            )
        );

    [Test]
    [Arguments("jnode(true())", 1, true)]
    [Arguments("jnode(false())", 1, false)]
    [Arguments("jnode(#a)", 2, true)]
    [Arguments("jnode(#a)", 4, false)]
    [Arguments("jnode(a)", 4, true)]
    [Arguments("jnode(#p:b)", 3, true)]
    [Arguments("jnode(#Q{urn:p}b)", 3, true)]
    [Arguments("jnode(#Q{urn:other}b)", 3, false)]
    [Arguments("jnode(true(), xs:integer)", 1, true)]
    [Arguments("jnode(#a, xs:string)", 2, false)]
    public async Task Matches_ChildOfAMapRoot_ByBooleanAndQNameKey(string type, int value, bool expected)
    {
        var matcher = Matcher(type);
        var matched = false;
        foreach (var child in KeyedRoot().Children())
        {
            if (child.Value.Count == 1 && child.Value[0].TryGetInteger(out var number) && number == value)
            {
                matched = matcher.Matches(Seq(child));
            }
        }

        await Assert.That(matched).IsEqualTo(expected);
    }

    [Test]
    public async Task Bind_QNameConstantWithAnUnboundPrefix_FailsWithXPST0081()
    {
        var exception = Assert.Throws<XPathException>(() => Matcher("jnode(#zz:nope)"));

        await Assert.That(exception.Diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0081);
    }

    [Test]
    [Arguments("jnode(true())", "jnode(true())", true)]
    [Arguments("jnode(true())", "jnode(false())", false)]
    [Arguments("jnode(#a)", "jnode(#a)", true)]
    [Arguments("jnode(#a)", "jnode(#b)", false)]
    [Arguments("jnode(#a)", "jnode(a)", false)]
    [Arguments("jnode(true())", "jnode()", true)]
    public async Task IsSubtype_BooleanAndQNameConstants(string sub, string super, bool expected) =>
        await Assert.That(Subtype(sub, super)).IsEqualTo(expected);

    [Test]
    public async Task Bind_JNodeTypeWithAnUnboundPrefix_FailsWithXPST0081()
    {
        var exception = Assert.Throws<XPathException>(() => Matcher("jnode(*, zz:nope)"));

        await Assert.That(exception.Diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0081);
    }

    [Test]
    public async Task Coercion_OfAJNodeArgument_ToNodeTypeInAUserFunction_KeepsTheJNode() =>
        await Assert
            .That(
                FunctionItemFixture.Run(
                    "(function($n as node()) as xs:boolean { $n instance of jnode() })(jtree(map { 'a': 1 }))",
                    version: XPathVersion.V40
                )
            )
            .IsEqualTo("boolean:True");
}
