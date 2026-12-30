namespace NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed;

using NetEvolve.Schemas.XPath.Context;
using static NetEvolve.Schemas.XQuery.Tests.Unit.Construction.Computed.ComputedTestSupport;

/// <summary>Computed constructors (XQuery 1.0, section 3.7.3): <c>element</c>, <c>attribute</c>, <c>document</c>, <c>text</c>, <c>comment</c>, and <c>processing-instruction</c>.</summary>
public class ComputedConstructorTests
{
    [Test]
    [Arguments("element a {}", "<a></a>")]
    [Arguments("element a {1, 2}", "<a>[1 2]</a>")]
    [Arguments("element a {\"x\", \"y\"}", "<a>[x y]</a>")]
    [Arguments("element {\"a\"} {\"x\"}", "<a>[x]</a>")]
    [Arguments("element {\"p:a\"} {}", "<p:a></p:a>")]
    [Arguments("element {xs:QName(\"p:a\")} {}", "<p:a></p:a>")]
    [Arguments("element {concat(\"a\", \"b\")} {}", "<ab></ab>")]
    [Arguments("element {xs:untypedAtomic(\"u\")} {}", "<u></u>")]
    [Arguments("element a { attribute b {\"1\"}, \"t\" }", "<a b=\"1\">[t]</a>")]
    [Arguments("element a { element b {}, element c {}, \"t\" }", "<a><b></b><c></c>[t]</a>")]
    [Arguments(
        "element a { attribute b { 1 + 1 }, for $i in 1 to 2 return element c { $i } }",
        "<a b=\"2\"><c>[1]</c><c>[2]</c></a>"
    )]
    [Arguments("element a {()}", "<a></a>")]
    [Arguments("element element {}", "<element></element>")]
    [Arguments("element div {1}", "<div>[1]</div>")]
    [Arguments("element return {}", "<return></return>")]
    [Arguments("element for {}", "<for></for>")]
    [Arguments("element text {}", "<text></text>")]
    [Arguments("element comment {}", "<comment></comment>")]
    [Arguments("element document {}", "<document></document>")]
    [Arguments("element a { 1 } instance of element()", "true")]
    [Arguments("if (true()) then element a {} else element b {}", "<a></a>")]
    [Arguments("count(element a { element b {}, element c {} }/*)", "2")]
    [Arguments("name(element p:a {})", "p:a")]
    public async Task Element_Constructor_BuildsTheElement(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("attribute a {1, 2, 3}", "@a=1 2 3")]
    [Arguments("attribute a {(1, \"x\", 2.5)}", "@a=1 x 2.5")]
    [Arguments("attribute a {()}", "@a=")]
    [Arguments("attribute a {}", "@a=")]
    [Arguments("attribute {\"a\"} {\"x\"}", "@a=x")]
    [Arguments("attribute {\"p:a\"} {\"x\"}", "@p:a=x")]
    [Arguments("attribute {xs:QName(\"q:a\")} {\"x\"}", "@q:a=x")]
    [Arguments("attribute a { element b {\"x\"}, element c {\"y\"} }", "@a=x y")]
    [Arguments("attribute a { \"x\", element b {\"y\"}, \"z\" }", "@a=x y z")]
    [Arguments("attribute a { (\"a\", \"b\"), (\"c\") }", "@a=a b c")]
    [Arguments("attribute for {\"x\"}", "@for=x")]
    [Arguments("attribute a {\"1\"} instance of attribute()", "true")]
    public async Task Attribute_Constructor_AtomizesAndJoinsTheContentBySpace(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("prefix-from-QName(node-name(attribute {QName(\"urn:x\", \"a\")} {()}))", "ns1")]
    [Arguments(
        "name(attribute {QName(\"http://www.w3.org/XML/1998/namespace\", \"space\")} {\"default\"})",
        "xml:space"
    )]
    [Arguments(
        "name(element e { attribute {QName(\"http://www.w3.org/XML/1998/namespace\", \"space\")} {\"default\"} }/@*)",
        "xml:space"
    )]
    [Arguments(
        "name(element e { attribute {QName(\"urn:x\", \"a\")} {1}, attribute {QName(\"urn:y\", \"b\")} {2} }/@*[2])",
        "ns2:b"
    )]
    public async Task Attribute_NamespaceWithoutPrefix_GetsAPrefix(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("document {()}", "#doc()")]
    [Arguments("document {\"t\"}", "#doc([t])")]
    [Arguments("document { element a {}, element b {} }", "#doc(<a></a><b></b>)")]
    [Arguments("document { 1, 2, element a {}, 3 }", "#doc([1 2]<a></a>[3])")]
    [Arguments("document { comment {\"c\"}, element a {} }", "#doc(<!--c--><a></a>)")]
    [Arguments("document { element a {} } instance of document-node()", "true")]
    [Arguments("document { element a { \"t\" } }/a/string()", "t")]
    [Arguments("count(document { element a {} }/node())", "1")]
    public async Task Document_Constructor_BuildsTheDocument(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("text {\"a\"}", "[a]")]
    [Arguments("text {\"a\", 1}", "[a 1]")]
    [Arguments("text {(1, 2, 3)}", "[1 2 3]")]
    [Arguments("text { element a {\"x\"}, element b {\"y\"} }", "[x y]")]
    [Arguments("count(text {()})", "0")]
    [Arguments("count(text {\"\"})", "1")]
    [Arguments("string-length(text {\"\"})", "0")]
    [Arguments("text {\"\"} instance of text()", "true")]
    [Arguments("count(text {(\"\", \"\")})", "1")]
    [Arguments("string-length(text {(\"\", \"\")})", "1")]
    [Arguments("count(element a { text {\"\"} }/text())", "0")]
    [Arguments("text {\"a\"} instance of text()", "true")]
    [Arguments("count(element a {\"t\"}/text())", "1")]
    public async Task Text_Constructor_BuildsTheTextNode(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("comment {\"x\"}", "<!--x-->")]
    [Arguments("comment {\"x\", \"y\"}", "<!--x y-->")]
    [Arguments("comment {()}", "<!---->")]
    [Arguments("comment {\"\"}", "<!---->")]
    [Arguments("comment {1, 2}", "<!--1 2-->")]
    [Arguments("comment {\"a-b\"}", "<!--a-b-->")]
    [Arguments("comment {\"x\"} instance of comment()", "true")]
    [Arguments("count(element a { comment {\"c\"} }/comment())", "1")]
    public async Task Comment_Constructor_BuildsTheComment(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("processing-instruction t {\"c\"}", "<?t c?>")]
    [Arguments("processing-instruction t {}", "<?t ?>")]
    [Arguments("processing-instruction {\"t\"} {\"  c\"}", "<?t c?>")]
    [Arguments("processing-instruction {\"t\"} {\"a\", \"b\"}", "<?t a b?>")]
    [Arguments("processing-instruction {concat(\"t\", \"1\")} {1, 2}", "<?t1 1 2?>")]
    [Arguments("processing-instruction {xs:untypedAtomic(\"t\")} {}", "<?t ?>")]
    [Arguments("processing-instruction t {\"c\"} instance of processing-instruction()", "true")]
    [Arguments("processing-instruction if {\"c\"}", "<?if c?>")]
    public async Task ProcessingInstruction_Constructor_BuildsTheInstruction(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    [Arguments("element {\"1a\"} {}", "XQDY0074")]
    [Arguments("element {\"a b\"} {}", "XQDY0074")]
    [Arguments("element {\"\"} {}", "XQDY0074")]
    [Arguments("element {\"r:a\"} {}", "XQDY0074")]
    [Arguments("attribute {\"r:a\"} {}", "XQDY0074")]
    [Arguments("attribute {\"a:b:c\"} {}", "XQDY0074")]
    [Arguments("element {1} {}", "XPTY0004")]
    [Arguments("element {true()} {}", "XPTY0004")]
    [Arguments("element {()} {}", "XPTY0004")]
    [Arguments("element {(\"a\", \"b\")} {}", "XPTY0004")]
    [Arguments("attribute {1} {}", "XPTY0004")]
    [Arguments("attribute {()} {}", "XPTY0004")]
    [Arguments("element {element a {}} {}", "XQDY0074")]
    public async Task ComputedName_Invalid_RaisesTheNameError(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("element r:a {}", "XPST0081")]
    [Arguments("attribute r:a {}", "XPST0081")]
    [Arguments("processing-instruction r:a {}", "XPST0003")]
    public async Task LiteralName_UndeclaredPrefix_IsAStaticError(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("attribute xmlns {\"u\"}", "XQDY0044")]
    [Arguments("attribute {\"xmlns\"} {\"u\"}", "XQDY0044")]
    [Arguments("attribute {xs:QName(\"xmlns\")} {\"u\"}", "XQDY0044")]
    [Arguments("attribute {QName(\"http://www.w3.org/2000/xmlns/\", \"a\")} {\"u\"}", "XQDY0044")]
    [Arguments("attribute {QName(\"http://www.w3.org/2000/xmlns/\", \"xmlns:a\")} {\"u\"}", "XQDY0044")]
    public async Task Attribute_XmlnsName_RaisesXQDY0044(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("element {QName(\"http://www.w3.org/2000/xmlns/\", \"a\")} {}", "XQDY0096")]
    [Arguments("element {QName(\"http://www.w3.org/2000/xmlns/\", \"xmlns:a\")} {}", "XQDY0096")]
    [Arguments("element {QName(\"urn:x\", \"xmlns:a\")} {}", "XQDY0096")]
    public async Task Element_XmlnsName_RaisesXQDY0096(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("processing-instruction xml {\"c\"}", "XQDY0064")]
    [Arguments("processing-instruction XmL {\"c\"}", "XQDY0064")]
    [Arguments("processing-instruction {\"xml\"} {\"c\"}", "XQDY0064")]
    [Arguments("processing-instruction {\"XML\"} {}", "XQDY0064")]
    [Arguments("processing-instruction {\"a b\"} {}", "XQDY0041")]
    [Arguments("processing-instruction {\"\"} {}", "XQDY0041")]
    [Arguments("processing-instruction {\"p:a\"} {}", "XQDY0041")]
    [Arguments("processing-instruction {1} {}", "XPTY0004")]
    [Arguments("processing-instruction {()} {}", "XPTY0004")]
    [Arguments("processing-instruction {(\"a\", \"b\")} {}", "XPTY0004")]
    [Arguments("processing-instruction {xs:QName(\"t\")} {}", "XPTY0004")]
    [Arguments("processing-instruction t {\"a?>b\"}", "XQDY0026")]
    public async Task ProcessingInstruction_InvalidTargetOrContent_RaisesTheError(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("comment {\"a--b\"}", "XQDY0072")]
    [Arguments("comment {\"a-\"}", "XQDY0072")]
    [Arguments("comment {\"-\"}", "XQDY0072")]
    [Arguments("comment {\"x\", \"y-\"}", "XQDY0072")]
    public async Task Comment_InvalidContent_RaisesXQDY0072(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("document {attribute a {\"1\"}}", "XPTY0004")]
    [Arguments("document { element a {}, attribute b {\"1\"} }", "XPTY0004")]
    [Arguments("element a { \"t\", attribute b {\"1\"} }", "XQTY0024")]
    public async Task Content_AttributeNotAllowed_RaisesTheError(string query, string code) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((string.Empty, code));

    [Test]
    [Arguments("element {} {}")]
    [Arguments("element a")]
    [Arguments("element a {")]
    [Arguments("element a { 1")]
    [Arguments("element {\"a\"}")]
    [Arguments("element {\"a\" {}")]
    [Arguments("document {}")]
    [Arguments("text {}")]
    [Arguments("comment {}")]
    [Arguments("attribute {} {}")]
    [Arguments("attribute a")]
    [Arguments("processing-instruction {} {}")]
    [Arguments("element a {} }")]
    [Arguments("element 1 {}")]
    [Arguments("element a:b:c {}")]
    public async Task Constructor_Malformed_IsASyntaxError(string query) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((string.Empty, "XPST0003"));

    [Test]
    [Arguments("let $e := element a {} return $e is $e", "true")]
    [Arguments("element a { 1 } is element a { 1 }", "false")]
    [Arguments("count(for $i in (1, 2) return element a {})", "2")]
    [Arguments("let $x := for $i in (1, 2) return element a {} return $x[1] is $x[2]", "false")]
    [Arguments("let $a := element a {} let $b := element a {} return ($a << $b, $a >> $b)", "true false")]
    [Arguments("count(element a {} | element a {})", "2")]
    [Arguments("1 + count(element a {})", "2")]
    [Arguments("count((element a {}, element b {}))", "2")]
    [Arguments("count(element a {}/self::a)", "1")]
    [Arguments("element a { 1 }/text() = 1", "true")]
    [Arguments("let $x := element a { element element {} } return name($x/element)", "element")]
    [Arguments("let $element := 5 return $element", "5")]
    [Arguments("count(element a {} [1])", "1")]
    [Arguments("element a { 1 } eq element b { 1 }", "true")]
    public async Task Constructor_InsideLargerExpressions_KeepsIdentityAndPrecedence(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));

    [Test]
    public async Task Names_UnprefixedLiteralAndStringNames_FollowTheDefaultNamespaces()
    {
        var context = XPathStaticContext
            .Default.ToBuilder()
            .WithNamespace("p", "urn:p")
            .WithDefaultElementNamespace("urn:d")
            .Build();

        await Assert.That(Eval("string(namespace-uri(element a {}))", context)).IsEqualTo(("urn:d", string.Empty));
        await Assert
            .That(Eval("string(namespace-uri(element {\"a\"} {}))", context))
            .IsEqualTo(("urn:d", string.Empty));
        await Assert.That(Eval("string(namespace-uri(element p:a {}))", context)).IsEqualTo(("urn:p", string.Empty));
        await Assert
            .That(Eval("string(namespace-uri(attribute a {\"x\"}))", context))
            .IsEqualTo((string.Empty, string.Empty));
        await Assert
            .That(Eval("string(namespace-uri(attribute {\"a\"} {\"x\"}))", context))
            .IsEqualTo((string.Empty, string.Empty));
        await Assert
            .That(Eval("string(namespace-uri(attribute p:a {\"x\"}))", context))
            .IsEqualTo(("urn:p", string.Empty));
    }

    [Test]
    public async Task Names_ComputedQNameValue_KeepsItsNamespaceAndPrefix()
    {
        var context = WithPrefixes();

        await Assert
            .That(Eval("string(namespace-uri(element {QName(\"urn:z\", \"z:a\")} {}))", context))
            .IsEqualTo(("urn:z", string.Empty));
        await Assert
            .That(Eval("name(element {QName(\"urn:z\", \"z:a\")} {})", context))
            .IsEqualTo(("z:a", string.Empty));
        await Assert
            .That(Eval("local-name(element {QName(\"urn:z\", \"z:a\")} {})", context))
            .IsEqualTo(("a", string.Empty));
    }

    [Test]
    public async Task Constructor_ExceedingTheWorkBudget_StopsTheEvaluation()
    {
        var compiled = NetEvolve.Schemas.XQuery.Compilation.XQueryCompiler.TryCompile(
            "for $i in 1 to 100 return element a { 1, 2, 3 }"
        );
        await Assert.That(compiled.Success).IsTrue();

        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext
        {
            WorkBudget = new NetEvolve.Schemas.XPath.Limits.XPathWorkBudget(20),
        };
        var failure = Assert.Throws<NetEvolve.Schemas.XPath.Errors.XPathException>(() =>
            compiled.Program!.Evaluate(context)
        );
        await Assert.That(failure.Diagnostic.Code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0010");
    }

    [Test]
    [Arguments("for $i in 1 to 100 return text { \"\" }")]
    [Arguments("for $i in 1 to 100 return text { \"a\" }")]
    public async Task TextConstructor_ExceedingTheWorkBudget_StopsTheEvaluation(string query)
    {
        var compiled = NetEvolve.Schemas.XQuery.Compilation.XQueryCompiler.TryCompile(query);
        await Assert.That(compiled.Success).IsTrue();

        using var context = new NetEvolve.Schemas.XPath.Context.XPathEvaluationContext
        {
            WorkBudget = new NetEvolve.Schemas.XPath.Limits.XPathWorkBudget(20),
        };
        var failure = Assert.Throws<NetEvolve.Schemas.XPath.Errors.XPathException>(() =>
            compiled.Program!.Evaluate(context)
        );
        await Assert.That(failure.Diagnostic.Code).IsEqualTo("{urn:netevolve:schemas:xpath}XP0010");
    }

    [Test]
    [Arguments("string-length(string(attribute xml:id {\" a  b \"}))", "3")]
    [Arguments("string(element e { attribute xml:id {\"  a \"} }/@xml:id)", "a")]
    [Arguments("count(document { element r { element e { attribute xml:id {\" a \"} } } }/id(\"a\"))", "1")]
    [Arguments("count(document { <r><e xml:id=\"a\"/></r> }/id(\"a\"))", "1")]
    [Arguments("count(document { <r>{ <e xml:id=\"a\"/> }</r> }/id(\"a\"))", "1")]
    [Arguments("count(document { <r><e id=\"a\"/></r> }/id(\"a\"))", "0")]
    [Arguments("count(document { <r><e xml:id=\"789x\"/></r> }/id(\"789x\"))", "0")]
    public async Task XmlId_Constructed_IsNormalizedAndAnId(string query, string expected) =>
        await Assert.That(Eval(query, WithPrefixes())).IsEqualTo((expected, string.Empty));
}
