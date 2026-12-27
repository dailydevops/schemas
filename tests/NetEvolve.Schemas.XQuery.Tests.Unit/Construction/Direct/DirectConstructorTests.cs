namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct;

using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Core;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed.ComputedTestSupport;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Direct.DirectTestSupport;

/// <summary>Direct element and attribute constructors (XQuery 1.0, section 3.7.1): content, attribute values, escapes, references, namespaces.</summary>
public class DirectConstructorTests
{
    [Test]
    [Arguments("<a/>", "<a></a>")]
    [Arguments("<a></a>", "<a></a>")]
    [Arguments("<a>text</a>", "<a>[text]</a>")]
    [Arguments("<a><b/><c>x</c></a>", "<a><b></b><c>[x]</c></a>")]
    [Arguments("<a><b><c><d>deep</d></c></b></a>", "<a><b><c><d>[deep]</d></c></b></a>")]
    [Arguments("<a  b = \"1\"  />", "<a b=\"1\"></a>")]
    [Arguments("<a\n\tb='1'\r\n/>", "<a b=\"1\"></a>")]
    [Arguments("<a></a >", "<a></a>")]
    [Arguments("<a>x</a\n>", "<a>[x]</a>")]
    [Arguments("<for/>", "<for></for>")]
    [Arguments("<return>x</return>", "<return>[x]</return>")]
    [Arguments("<div/>", "<div></div>")]
    [Arguments("<element/>", "<element></element>")]
    [Arguments("<a-b.c_d/>", "<a-b.c_d></a-b.c_d>")]
    [Arguments("<a>x\ny</a>", "<a>[x\ny]</a>")]
    [Arguments("<a>x\r\ny</a>", "<a>[x\ny]</a>")]
    public async Task Element_WithLiteralContent_BuildsTheElement(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a b=\"1\"/>", "<a b=\"1\"></a>")]
    [Arguments("<a b='1' c=\"2\"/>", "<a b=\"1\" c=\"2\"></a>")]
    [Arguments("<a b=\"\"/>", "<a b=\"\"></a>")]
    [Arguments("<a b=\"x{1 + 1}y\"/>", "<a b=\"x2y\"></a>")]
    [Arguments("<a b=\"{1, 2, 3}\"/>", "<a b=\"1 2 3\"></a>")]
    [Arguments("<a b=\"{()}\"/>", "<a b=\"\"></a>")]
    [Arguments("<a b=\"{1}{2}\"/>", "<a b=\"12\"></a>")]
    [Arguments("<a b=\"{1} {2}\"/>", "<a b=\"1 2\"></a>")]
    [Arguments("<a b=\"{{x}}\"/>", "<a b=\"{x}\"></a>")]
    [Arguments("<a b=\"a&quot;&quot;b\"/>", "<a b=\"a\"\"b\"></a>")]
    [Arguments("<a b=\"a\"\"b\"/>", "<a b=\"a\"b\"></a>")]
    [Arguments("<a b='it''s'/>", "<a b=\"it's\"></a>")]
    [Arguments("<a b=\"&lt;&amp;&gt;&apos;\"/>", "<a b=\"<&>'\"></a>")]
    [Arguments("<a b=\"&#65;&#x42;\"/>", "<a b=\"AB\"></a>")]
    [Arguments("<a b=\"{ <c>x</c>, <d>y</d> }\"/>", "<a b=\"x y\"></a>")]
    [Arguments("<a b=\"{ 'a', 'b' }{ 'c' }\"/>", "<a b=\"a bc\"></a>")]
    [Arguments("<a b=\"{ \"}\" }\"/>", "<a b=\"}\"></a>")]
    [Arguments("<a p:b=\"1\"/>", "<a p:b=\"1\"></a>")]
    [Arguments("for $i in 1 to 2 return <a n=\"{$i}\"/>", "<a n=\"1\"></a> <a n=\"2\"></a>")]
    public async Task Attribute_WithMixedLiteralAndEnclosedContent_BuildsTheValue(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    // Attribute value normalization (3.7.1.1): a literal tab or line end becomes a space, a character reference does not.
    [Test]
    [Arguments("<a b=\"x\ty\nz\"/>", "<a b=\"x y z\"></a>")]
    [Arguments("<a b=\"x\r\ny\"/>", "<a b=\"x y\"></a>")]
    [Arguments("<a b=\"x&#10;y\"/>", "<a b=\"x\ny\"></a>")]
    [Arguments("<a b=\"x&#9;y\"/>", "<a b=\"x\ty\"></a>")]
    [Arguments("<a b=\"{ 'x&#10;y' }\"/>", "<a b=\"x\ny\"></a>")]
    public async Task Attribute_Value_IsNormalized(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a>{{x}}</a>", "<a>[{x}]</a>")]
    [Arguments("<a>{{</a>", "<a>[{]</a>")]
    [Arguments("<a>}}</a>", "<a>[}]</a>")]
    [Arguments("<a>x{{y}}z</a>", "<a>[x{y}z]</a>")]
    [Arguments("<a>&lt;&gt;&amp;&quot;&apos;</a>", "<a>[<>&\"']</a>")]
    [Arguments("<a>&#65;&#x42;&#x1F600;</a>", "<a>[AB\U0001F600]</a>")]
    [Arguments("<a>{ \"}\" }</a>", "<a>[}]</a>")]
    [Arguments("<a>{ \"<b>\" }</a>", "<a>[<b>]</a>")]
    public async Task Element_WithEscapesAndReferences_BuildsTheText(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a>{1}</a>", "<a>[1]</a>")]
    [Arguments("<a>{1, 2}</a>", "<a>[1 2]</a>")]
    [Arguments("<a>{1}{2}</a>", "<a>[12]</a>")]
    [Arguments("<a>t{1}u</a>", "<a>[t1u]</a>")]
    [Arguments("<a>{ <b/> }</a>", "<a><b></b></a>")]
    [Arguments("<a>{ <b>x</b>, <c/> }</a>", "<a><b>[x]</b><c></c></a>")]
    [Arguments("<a>{ (1, <b/>, 2) }</a>", "<a>[1]<b></b>[2]</a>")]
    [Arguments("<a>{ \"x\" }{ <b/> }</a>", "<a>[x]<b></b></a>")]
    [Arguments("<a>{ <b>{ 1 + 1 }</b> }</a>", "<a><b>[2]</b></a>")]
    [Arguments("<a>{ 1 < 2 }</a>", "<a>[true]</a>")]
    [Arguments("<a>{ () }</a>", "<a></a>")]
    [Arguments("<a x=\"1\">{ attribute y {\"2\"} }</a>", "<a x=\"1\" y=\"2\"></a>")]
    [Arguments("<a>{ attribute y {\"2\"} }</a>", "<a y=\"2\"></a>")]
    [Arguments("<a>{ for $i in 1 to 3 return <b>{$i}</b> }</a>", "<a><b>[1]</b><b>[2]</b><b>[3]</b></a>")]
    public async Task Element_WithEnclosedExpressions_BuildsTheContent(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments("(1, 2, 3)[. = <a>2</a>]", "2")]
    [Arguments("count(<a><b/><b/></a>/b)", "2")]
    [Arguments("string(<a>x<b>y</b></a>)", "xy")]
    [Arguments("string(data(<a b=\"1\"/>/@b))", "1")]
    [Arguments("if (1 < 2) then <a/> else <b/>", "<a></a>")]
    [Arguments("for $i in 1 to 2 return <a>{$i}</a>", "<a>[1]</a> <a>[2]</a>")]
    [Arguments("<a/> = <a/>", "true")]
    [Arguments("1 < 2", "true")]
    [Arguments("let $x := 1 return $x < 2", "true")]
    [Arguments("(<a/>, <b/>)[2]", "<b></b>")]
    [Arguments("<a/> instance of element()", "true")]
    [Arguments("<a b=\"1\"/>/@b instance of attribute()", "true")]
    [Arguments("name(<p:a/>)", "p:a")]
    [Arguments("count((<a/>, <b/>)[. is .])", "2")]
    public async Task Constructor_InAnyPrimaryPosition_Works(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("<a xmlns:z=\"urn:z\">{ namespace-uri(<z:b/>) }</a>", "<a>[urn:z]</a>")]
    [Arguments("<a xmlns:z=\"urn:z\">{ element z:c {} }</a>", "<a><z:c></z:c></a>")]
    [Arguments("<a xmlns:z=\"urn:z\" z:q=\"1\"/>", "<a z:q=\"1\"></a>")]
    [Arguments("string(namespace-uri((<a xmlns=\"urn:d\"><b/></a>)/*))", "urn:d")]
    [Arguments("string(namespace-uri(<a xmlns=\"urn:d\"/>))", "urn:d")]
    [Arguments("string(namespace-uri(<p:a/>))", "urn:p")]
    [Arguments("string(namespace-uri(<a xmlns:p=\"urn:other\"><p:b/></a>/*))", "urn:other")]
    [Arguments("string(namespace-uri(<a xmlns=\"urn:d\">{ <b/> }</a>/*))", "urn:d")]
    [Arguments("string(namespace-uri-from-QName(node-name(<a xmlns=\"urn:d\" b=\"1\"/>/@b)))", "")]
    [Arguments("<a xmlns=\"\"><b/></a>", "<a><b></b></a>")]
    public async Task NamespaceDeclarationAttributes_ScopeNamesAndEnclosedExpressions(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task NamespaceDeclarationAttribute_IsInScopeOnTheElementAndItsChildren()
    {
        var (node, code) = EvalNode("<a xmlns:x=\"urn:x\"><x:b/></a>");

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(node!.Value.InScope()).Contains("x=urn:x");
        await Assert.That(node.Value.FirstChild.InScope()).Contains("x=urn:x");
    }

    [Test]
    [Arguments("preserve, no-inherit")]
    [Arguments("preserve, inherit")]
    public async Task NestedElement_DoesNotInheritTheNamespacesThatOnlyTheParentNameAndAttributesUse(string modes)
    {
        var (node, code) = EvalNode(
            "declare namespace a = \"urn:a\"; declare namespace b = \"urn:b\"; declare copy-namespaces "
                + modes
                + "; <a:outer b:attr=\"1\" xmlns:c=\"urn:c\"><inner/></a:outer>"
        );

        await Assert.That(code).IsEqualTo(string.Empty);

        var outer = node!.Value.InScope();
        await Assert.That(outer).Contains("a=urn:a");
        await Assert.That(outer).Contains("b=urn:b");
        await Assert.That(outer).Contains("c=urn:c");

        var inner = node.Value.FirstChild.InScope();
        await Assert.That(inner).Contains("c=urn:c");
        await Assert.That(inner).DoesNotContain("a=urn:a");
        await Assert.That(inner).DoesNotContain("b=urn:b");
    }

    [Test]
    public async Task NamespaceDeclarationAttribute_WithoutUse_StaysInTheInScopeNamespaces()
    {
        var (node, code) = EvalNode("<a xmlns:unused=\"urn:u\"/>");

        await Assert.That(code).IsEqualTo(string.Empty);
        await Assert.That(node!.Value.InScope()).Contains("unused=urn:u");
    }

    [Test]
    public async Task NamespaceDeclarationAttribute_EndsWithItsElement()
    {
        var (_, code) = Eval("(<a xmlns:z=\"urn:z\"/>, <z:b/>)");

        await Assert.That(code).IsEqualTo("XPST0081");
    }

    [Test]
    public async Task NamespaceDeclarationAttribute_IsNotAnAttributeNode() =>
        await Assert.That(Eval("count(<a xmlns:z=\"urn:z\" b=\"1\"/>/@*)").Value).IsEqualTo("1");

    [Test]
    public async Task Element_NameWithTheDefaultElementNamespace_TakesTheNamespace()
    {
        var context = XPath
            .Context.XPathStaticContext.Default.ToBuilder()
            .WithDefaultElementNamespace("urn:def")
            .Build();

        await Assert.That(Eval("string(namespace-uri(<a/>))", context).Value).IsEqualTo("urn:def");
        await Assert.That(Eval("string(namespace-uri(<a b=\"1\"/>/@b))", context).Value).IsEqualTo(string.Empty);
    }

    [Test]
    [Arguments("<a xmlns:p=\"{1}\"/>", "XQST0022")]
    [Arguments("<a xmlns=\"x{1}\"/>", "XQST0022")]
    [Arguments("<a x=\"1\" x=\"2\"/>", "XQST0040")]
    [Arguments("<a xmlns:s=\"urn:p\" xmlns:r=\"urn:p\" s:x=\"1\" r:x=\"2\"/>", "XQST0040")]
    [Arguments("<a xmlns:p=\"u\" xmlns:p=\"v\"/>", "XQST0071")]
    [Arguments("<a xmlns=\"u\" xmlns=\"v\"/>", "XQST0071")]
    [Arguments("<a xmlns:xml=\"urn:x\"/>", "XQST0070")]
    [Arguments("<a xmlns:xmlns=\"urn:x\"/>", "XQST0070")]
    [Arguments("<a xmlns:p=\"http://www.w3.org/XML/1998/namespace\"/>", "XQST0070")]
    [Arguments("<a xmlns:p=\"\"/>", "XQST0085")]
    [Arguments("<z:a/>", "XPST0081")]
    [Arguments("<a z:x=\"1\"/>", "XPST0081")]
    [Arguments("<a>t{ attribute y {\"2\"} }</a>", "XQTY0024")]
    [Arguments("<a>{ <b/>, attribute y {\"2\"} }</a>", "XQTY0024")]
    [Arguments("<a>&#0;</a>", "XQST0090")]
    [Arguments("<a>&#xD800;</a>", "XQST0090")]
    [Arguments("<a>&#x110000;</a>", "XQST0090")]
    [Arguments("<a b=\"&#0;\"/>", "XQST0090")]
    public async Task Constructor_WithAnError_RaisesTheCode(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes()).Code).IsEqualTo(code);

    [Test]
    [Arguments("<a></b>")]
    [Arguments("<a>")]
    [Arguments("<a/")]
    [Arguments("<a")]
    [Arguments("<a b")]
    [Arguments("<a b=")]
    [Arguments("<a b=\"1")]
    [Arguments("<a b=\"1/>")]
    [Arguments("<a b=1/>")]
    [Arguments("<a b=\"1\"c=\"2\"/>")]
    [Arguments("<a b=\"<\"/>")]
    [Arguments("<a b=\"}\"/>")]
    [Arguments("<a b=\"{\"/>")]
    [Arguments("<a b=\"{1\"/>")]
    [Arguments("<a b=\"&bogus;\"/>")]
    [Arguments("<a>}</a>")]
    [Arguments("<a>{</a>")]
    [Arguments("<a>{1</a>")]
    [Arguments("<a>{}</a>")]
    [Arguments("<a>&bogus;</a>")]
    [Arguments("<a>&lt</a>")]
    [Arguments("<a>&#;</a>")]
    [Arguments("<a>&</a>")]
    [Arguments("<a><b></a></b>")]
    [Arguments("<a></a></a>")]
    [Arguments("< a/>")]
    [Arguments("<a:/>")]
    [Arguments("<a:b:c/>")]
    [Arguments("<1/>")]
    [Arguments("<a/><b/>")]
    [Arguments("<a>{1}}</a>")]
    [Arguments("<a b=\"1\" b2/>")]
    [Arguments("<a></ a>")]
    [Arguments("<!-- c -->")]
    [Arguments("<?pi?>")]
    [Arguments("<a><![CDATA[x]]></a>")]
    public async Task Constructor_ThatIsNotWellFormed_RaisesXPST0003(string query) =>
        await Assert.That(Eval(query, WithPrefixes()).Code).IsEqualTo("XPST0003");

    [Test]
    [Arguments("<a> <b/> </a>", "<a><b></b></a>")]
    [Arguments("<a>  </a>", "<a></a>")]
    [Arguments("<a>\n\t <b/>\n</a>", "<a><b></b></a>")]
    [Arguments("<a> {1} </a>", "<a>[1]</a>")]
    [Arguments("<a> x </a>", "<a>[ x ]</a>")]
    [Arguments("<a>&#x20;<b/></a>", "<a>[ ]<b></b></a>")]
    [Arguments("<a>&#32;</a>", "<a>[ ]</a>")]
    [Arguments("<a>{\" \"}</a>", "<a>[ ]</a>")]
    [Arguments("<a> {{ </a>", "<a>[ { ]</a>")]
    [Arguments("<a><b/> <c/></a>", "<a><b></b><c></c></a>")]
    public async Task BoundaryWhitespace_Stripped_IsDropped(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a> <b/> </a>", "<a>[ ]<b></b>[ ]</a>")]
    [Arguments("<a>  </a>", "<a>[  ]</a>")]
    [Arguments("<a> {1} </a>", "<a>[ 1 ]</a>")]
    [Arguments("<a> x </a>", "<a>[ x ]</a>")]
    [Arguments("<a>&#x20;<b/></a>", "<a>[ ]<b></b></a>")]
    [Arguments("<a><b/> <c/></a>", "<a><b></b>[ ]<c></c></a>")]
    public async Task BoundaryWhitespace_Preserved_IsKept(string query, string expected) =>
        await Assert.That(Eval(query, Preserving()).Value).IsEqualTo(expected);

    // The declarations of an element are in scope for the whole element, wherever the attribute stands.
    [Test]
    [Arguments("<a z:q=\"1\" xmlns:z=\"urn:z\"/>", "<a z:q=\"1\"></a>")]
    [Arguments("<a b=\"{ namespace-uri(<z:c/>) }\" xmlns:z=\"urn:z\"/>", "<a b=\"urn:z\"></a>")]
    [Arguments("for $i in 1 to 2 return <a xmlns:z=\"u\">{ $i }</a>", "<a>[1]</a> <a>[2]</a>")]
    [Arguments("let $v := 5 return <a xmlns:z=\"u\"><z:b c=\"{ $v }\"/></a>", "<a><z:b c=\"5\"></z:b></a>")]
    [Arguments(
        "<a xmlns:x=\"u\">{ <b xmlns:y=\"v\">{ element x:c {}, element y:d {} }</b> }</a>",
        "<a><b><x:c></x:c><y:d></y:d></b></a>"
    )]
    [Arguments("<a>{1}it's (: x</a>", "<a>[1it's (: x]</a>")]
    [Arguments("<a><b/>it's</a>", "<a><b></b>[it's]</a>")]
    [Arguments("<a>\"quoted\" and 'apostrophes'</a>", "<a>[\"quoted\" and 'apostrophes']</a>")]
    [Arguments("<a>{ 1 }'</a>", "<a>[1']</a>")]
    public async Task Constructor_ScopesAndTheTextAroundEnclosedExpressions_AreRead(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments("<a xmlns:z=\"u\">{ <b> <c/> </b> }</a>", "<a><b>[ ]<c></c>[ ]</b></a>")]
    [Arguments("<a> <b xmlns:z=\"u\"> <c/> </b> </a>", "<a>[ ]<b>[ ]<c></c>[ ]</b>[ ]</a>")]
    public async Task BoundaryWhitespace_Preserved_SurvivesDerivedNamespaceScopes(string query, string expected) =>
        await Assert.That(Eval(query, Preserving()).Value).IsEqualTo(expected);

    // The prefix xml may be bound to its own namespace (3.7.1.2); the declaration adds nothing to the element. xml:id is normalized like an ID.
    [Test]
    [Arguments("<e xmlns:xml=\"http://www.w3.org/XML/1998/namespace\"/>", "<e></e>")]
    [Arguments("<e xml:id=\" ab  c\td \"/>", "<e xml:id=\"ab c d\"></e>")]
    [Arguments("<elem xml:id=\" a{'b c d',' '}\"/>", "<elem xml:id=\"ab c d\"></elem>")]
    [Arguments("string(exactly-one(<e xml:id=\" ab c d \"/>/@*))", "ab c d")]
    [Arguments("<e other=\" ab  c \"/>", "<e other=\" ab  c \"></e>")]
    public async Task XmlNamespaceAndXmlId_FollowTheRulesOfTheSpecification(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    [Arguments(
        "<e xmlns:xml=\"http://www.w3.org/XML/1998/namespace\" xmlns:xml=\"http://www.w3.org/XML/1998/namespace\"/>",
        "XQST0071"
    )]
    [Arguments("<e xmlns:p=\"http://www.w3.org/2000/xmlns/\"/>", "XQST0070")]
    [Arguments("<e xmlns=\"http://www.w3.org/XML/1998/namespace\"/>", "XQST0070")]
    public async Task ReservedNamespaceDeclarations_RaiseTheCode(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes()).Code).IsEqualTo(code);

    // A direct constructor is a step of a path, also right behind a leading slash (the leading lone slash constraint, A.3.1).
    [Test]
    [Arguments("let $d := document { <a/> } return count($d[/<a/>])", "1")]
    [Arguments("count((<a/>)/<b/>)", "1")]
    [Arguments("count(<a/>/<b>{1}</b>)", "1")]
    [Arguments("let $d := document { <a/> } return count($d//<b/>)", "2")]
    [Arguments("let $d := document { <a/> } return count($d[/ <a/>])", "1")]
    public async Task Constructor_AsAStep_IsRead(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("let $d := document { <a/> } return $d[/ < 5]")]
    [Arguments("let $d := document { <a/> } return $d[/ < a]")]
    [Arguments("let $d := document { <a/> } return $d[/ < /b]")]
    [Arguments("let $d := document { <a/> } return $d[/<a div 3]")]
    public async Task LeadingSlashBeforeLessThan_ThatIsNoConstructor_RaisesXPST0003(string query) =>
        await Assert.That(Eval(query, WithPrefixes()).Code).IsEqualTo("XPST0003");

    // Section 3.7.4: the namespaces that an enclosing constructor declares are in scope for a constructor inside an enclosed expression.
    [Test]
    [Arguments("<a xmlns:x=\"u\">{ \"x\" = in-scope-prefixes(<b/>) }</a>", "<a>[true]</a>")]
    [Arguments("\"x\" = in-scope-prefixes(<a xmlns:x=\"u\">{ <b/> }</a>/b)", "true")]
    [Arguments("\"x\" = in-scope-prefixes(<b/>)", "false")]
    public async Task EnclosingNamespaceDeclarations_AreInScopeForAConstructorInAnEnclosedExpression(
        string query,
        string expected
    ) => await Assert.That(Eval(query, WithPrefixes()).Value).IsEqualTo(expected);

    [Test]
    public async Task NamespaceDeclarationAttribute_WithAnInvalidUri_RaisesXQST0046() =>
        await Assert.That(Eval("<a xmlns:p=\"http:\\\\invalid>URI\\\\someURI\"/>").Code).IsEqualTo("XQST0046");

    [Test]
    public async Task BoundarySpace_DefaultsToStrip() =>
        await Assert
            .That(DirectConstructorSettings.GetBoundarySpace(XPath.Context.XPathStaticContext.Default))
            .IsEqualTo(BoundarySpaceMode.Strip);

    [Test]
    public async Task Constructor_EveryEvaluation_CreatesANewNode() =>
        await Assert.That(Eval("for $i in 1 to 2 return <a/> is <a/>").Value).IsEqualTo("false false");

    [Test]
    public async Task Constructor_DocumentOrder_FollowsConstruction() =>
        await Assert.That(Eval("let $a := <a><b/><c/></a> return $a/b << $a/c").Value).IsEqualTo("true");
}
