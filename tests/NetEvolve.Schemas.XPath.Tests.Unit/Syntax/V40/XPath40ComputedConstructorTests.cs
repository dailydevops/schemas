namespace NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V40;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using static NetEvolve.Schemas.XPath.Tests.Unit.Syntax.V30.XPath30Dump;

/// <summary>The computed node constructors of XPath 4.0: <c>document</c>, <c>element</c>, <c>attribute</c>, <see langword="namespace"/>, <c>text</c>, <c>comment</c>, and <c>processing-instruction</c>.</summary>
public class XPath40ComputedConstructorTests
{
    [Test]
    [Arguments("document { 1 }", "ComputedNodeConstructor<Kind=Document>(IntegerLiteral<Lexeme=1>)")]
    [Arguments("document { }", "ComputedNodeConstructor<Kind=Document>")]
    [Arguments("text { 'a' }", "ComputedNodeConstructor<Kind=Text>(StringLiteral<Value=a>)")]
    [Arguments("comment { 'a' }", "ComputedNodeConstructor<Kind=Comment>(StringLiteral<Value=a>)")]
    [Arguments("element a { }", "ComputedNodeConstructor<Kind=Element>(a)")]
    [Arguments("element p:a { 1 }", "ComputedNodeConstructor<Kind=Element>(p:a IntegerLiteral<Lexeme=1>)")]
    [Arguments("element Q{urn:x}a { }", "ComputedNodeConstructor<Kind=Element>(Q{urn:x}a)")]
    [Arguments("element { 'a' } { }", "ComputedNodeConstructor<Kind=Element>(StringLiteral<Value=a>)")]
    [Arguments("element #a { }", "ComputedNodeConstructor<Kind=Element>(QNameLiteral(a))")]
    [Arguments("attribute a { 1 }", "ComputedNodeConstructor<Kind=Attribute>(a IntegerLiteral<Lexeme=1>)")]
    [Arguments("attribute { 'a' } { }", "ComputedNodeConstructor<Kind=Attribute>(StringLiteral<Value=a>)")]
    [Arguments("attribute #a { }", "ComputedNodeConstructor<Kind=Attribute>(QNameLiteral(a))")]
    [Arguments("namespace n { 'urn:x' }", "ComputedNodeConstructor<Kind=Namespace>(n StringLiteral<Value=urn:x>)")]
    [Arguments(
        "namespace { 'n' } { 'urn:x' }",
        "ComputedNodeConstructor<Kind=Namespace>(StringLiteral<Value=n> StringLiteral<Value=urn:x>)"
    )]
    [Arguments(
        "processing-instruction p { 'd' }",
        "ComputedNodeConstructor<Kind=ProcessingInstruction>(p StringLiteral<Value=d>)"
    )]
    [Arguments(
        "processing-instruction { 'p' } { 'd' }",
        "ComputedNodeConstructor<Kind=ProcessingInstruction>(StringLiteral<Value=p> StringLiteral<Value=d>)"
    )]
    [Arguments("processing-instruction #p { }", "ComputedNodeConstructor<Kind=ProcessingInstruction>(QNameLiteral(p))")]
    public async Task Parse_ComputedConstructor_InVersion40(string text, string expected) =>
        await Assert
            .That(Tree(text, XPathVersion.V40).Replace(" )", ")", StringComparison.Ordinal))
            .IsEqualTo(expected);

    [Test]
    [Arguments("element a { }/b")]
    [Arguments("(element a { })[1]")]
    [Arguments("1 + string(text { 'a' })")]
    [Arguments("a/element b { }")]
    public async Task Parse_ConstructorInsideALargerExpression_InVersion40(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).Contains("ComputedNodeConstructor");

    [Test]
    [Arguments("element")]
    [Arguments("text")]
    [Arguments("comment")]
    [Arguments("document")]
    [Arguments("attribute")]
    [Arguments("namespace")]
    [Arguments("processing-instruction")]
    [Arguments("child::element/text")]
    [Arguments("element/attribute")]
    [Arguments("namespace::node()")]
    public async Task Parse_ConstructorKeywordAsAName_StaysANameTest(string text) =>
        await Assert.That(Tree(text, XPathVersion.V40)).DoesNotContain("ComputedNodeConstructor");

    [Test]
    [Arguments("document { 1 }")]
    [Arguments("element a { }")]
    [Arguments("element { 'a' } { }")]
    [Arguments("attribute a { }")]
    [Arguments("namespace n { 'u' }")]
    [Arguments("text { 'a' }")]
    [Arguments("comment { 'a' }")]
    [Arguments("processing-instruction p { }")]
    public async Task Parse_Constructor_InVersion31_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V31);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("element a")]
    [Arguments("element { 'a' }")]
    [Arguments("element { } { }")]
    [Arguments("element a { 1")]
    [Arguments("attribute 1 { }")]
    [Arguments("namespace p:n { 'u' }")]
    [Arguments("processing-instruction p:q { }")]
    [Arguments("text 'a' { }")]
    public async Task Parse_MalformedConstructor_FailsWithXPST0003(string text)
    {
        var diagnostic = Diagnose(text, XPathVersion.V40);

        await Assert.That(diagnostic.QName).IsEqualTo(XPathErrorCodes.XPST0003);
    }

    [Test]
    [Arguments("name(element a { })", "string:a")]
    [Arguments("name(element { 'b' } { })", "string:b")]
    [Arguments("name(element #c { })", "string:c")]
    [Arguments("name(element { #d } { })", "string:d")]
    [Arguments("name(element p:e { })", "string:p:e")]
    [Arguments("string(namespace-uri(element p:e { }))", "string:urn:p")]
    [Arguments("string(namespace-uri(element { 'p:e' } { }))", "string:urn:p")]
    [Arguments("element a { } instance of element(a)", "boolean:True")]
    [Arguments("string(element a { 'x', 'y' })", "string:x y")]
    [Arguments("string(element a { 1, 2 })", "string:1 2")]
    [Arguments("string(element a { 'x', text { 'y' } })", "string:xy")]
    [Arguments("string(element a { element b { 'z' } })", "string:z")]
    [Arguments("count(element a { element b { }, element c { } }/*)", "integer:2")]
    [Arguments("string(element a { attribute k { 'v' } }/@k)", "string:v")]
    [Arguments("element a { 'x' }/text() instance of text()", "boolean:True")]
    [Arguments("count(element a { })", "integer:1")]
    [Arguments("count(element a { () }/node())", "integer:0")]
    [Arguments("element a { } is element a { }", "boolean:False")]
    public async Task Evaluate_Element_InVersion40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("attribute a { 'v' } instance of attribute(a)", "boolean:True")]
    [Arguments("name(attribute a { 'v' })", "string:a")]
    [Arguments("string(attribute a { 'v', 'w' })", "string:v w")]
    [Arguments("string(attribute { 'k' } { 1 })", "string:1")]
    [Arguments("string(attribute #k { 'q' })", "string:q")]
    [Arguments("string(attribute a { })", "string:")]
    [Arguments("string(attribute a { attribute b { 'v' } })", "string:v")]
    [Arguments("string(namespace-uri(attribute p:a { 'v' }))", "string:urn:p")]
    public async Task Evaluate_Attribute_InVersion40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("document { element r { } } instance of document-node(element(r))", "boolean:True")]
    [Arguments("name(document { element r { } }/r)", "string:r")]
    [Arguments("string(document { 'a', 'b' })", "string:a b")]
    [Arguments("count(document { })", "integer:1")]
    [Arguments("count(document { 'a', text { 'b' } }/text())", "integer:1")]
    [Arguments("document { 1 } instance of document-node()", "boolean:True")]
    public async Task Evaluate_Document_InVersion40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("text { 'abc' } instance of text()", "boolean:True")]
    [Arguments("string(text { 'a', 'b' })", "string:a b")]
    [Arguments("count(text { () })", "integer:0")]
    [Arguments("count(text { })", "integer:0")]
    [Arguments("comment { 'hi' } instance of comment()", "boolean:True")]
    [Arguments("string(comment { 'a', 'b' })", "string:a b")]
    [Arguments("string(comment { })", "string:")]
    [Arguments("processing-instruction p { 'data' } instance of processing-instruction(p)", "boolean:True")]
    [Arguments("string(processing-instruction p { ' data' })", "string:data")]
    [Arguments("name(processing-instruction { 'q' } { 'd' })", "string:q")]
    [Arguments("name(processing-instruction #r { })", "string:r")]
    [Arguments("namespace n { 'urn:x' } instance of namespace-node()", "boolean:True")]
    [Arguments("name(namespace n { 'urn:x' })", "string:n")]
    [Arguments("string(namespace n { 'urn:x' })", "string:urn:x")]
    [Arguments("name(namespace { 'k' } { 'urn:y' })", "string:k")]
    [Arguments("count(namespace { '' } { 'urn:y' })", "integer:1")]
    public async Task Evaluate_OtherNodes_InVersion40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("count(document { document { element a { }, element b { } } }/*)", "integer:2")]
    [Arguments("count(document { document { 'x', 'y' } }/text())", "integer:1")]
    [Arguments(
        "string(document { element a { comment { 'c' }, processing-instruction p { 'd' } } }/a/comment())",
        "string:c"
    )]
    [Arguments("name(element a { processing-instruction p { 'd' } }/processing-instruction())", "string:p")]
    [Arguments("string(element a { element b { attribute k { 'v' }, 't' } }/b/@k)", "string:v")]
    [Arguments("string(element a { element b { attribute k { 'v' }, 't' } }/b)", "string:t")]
    [Arguments("string(element a { attribute k { 'v' }, attribute j { 'w' } }/@j)", "string:w")]
    [Arguments("name(element a { attribute p:k { 'v' } }/@*)", "string:p:k")]
    [Arguments("namespace-uri(element a { attribute p:k { 'v' } }/@*) = 'urn:p'", "boolean:True")]
    [Arguments("count(element p:a { element p:b { }, element p:c { } }/p:b)", "integer:1")]
    [Arguments("count(element p:a { element p:b { }, element p:c { } }/*)", "integer:2")]
    [Arguments("string(namespace-uri(element p:a { element p:b { } }/*))", "string:urn:p")]
    [Arguments("count(element a { namespace n { 'urn:n' } }/namespace::n)", "integer:1")]
    [Arguments("string(element a { namespace n { 'urn:n' } }/namespace::n)", "string:urn:n")]
    [Arguments("count(element a { namespace n { 'urn:n' }, element b { } }/b/namespace::n)", "integer:1")]
    [Arguments("string(namespace-uri(element { QName('urn:q', 'q:e') } { }))", "string:urn:q")]
    [Arguments("string(namespace-uri(element Q{urn:u}e { }))", "string:urn:u")]
    [Arguments("local-name(element { xs:QName('p:z') } { })", "string:z")]
    [Arguments("string(element a { 1, 'b', text { 'c' }, 2, 3 })", "string:1 bc2 3")]
    [Arguments("string(element a { text { '' }, 'x' })", "string:x")]
    [Arguments("count(element a { text { '' } }/node())", "integer:0")]
    [Arguments("count(element a { (), () }/node())", "integer:0")]
    [Arguments("string(element a { xs:untypedAtomic('u'), true() })", "string:u true")]
    [Arguments("string(comment { 1, 2 })", "string:1 2")]
    [Arguments("string(processing-instruction p { 1, 2 })", "string:1 2")]
    [Arguments("string(element a { element b { 'x' }, element c { 'y' } })", "string:xy")]
    [Arguments("count(element a { 1 to 5 }/text())", "integer:1")]
    [Arguments("element a { element b { } } is element a { element b { } }", "boolean:False")]
    [Arguments("let $e := element a { } return $e is $e", "boolean:True")]
    [Arguments("count(element Q{urn:u}a { element { QName('', 'b') } { } }/*)", "integer:1")]
    [Arguments("namespace-uri(element Q{urn:u}a { element { QName('', 'b') } { } }/*) = ''", "boolean:True")]
    [Arguments("count(for $i in 1 to 3 return element a { $i })", "integer:3")]
    [Arguments("string-join(for $i in 1 to 3 return string(element a { $i }), ',')", "string:1,2,3")]
    public async Task Evaluate_ContentAndNamespaces_InVersion40(string expression, string expected) =>
        await Assert.That(Run(expression)).IsEqualTo(expected);

    [Test]
    [Arguments("element { 1 } { }", "XPTY0004")]
    [Arguments("element { ('a', 'b') } { }", "XPTY0004")]
    [Arguments("element { () } { }", "XPTY0004")]
    [Arguments("element { 'a b' } { }", "XQDY0074")]
    [Arguments("element { 'q:a' } { }", "XQDY0074")]
    [Arguments("element { 'a' } { attribute k { 'v' }, 'x', attribute j { 'w' } }", "XQTY0024")]
    [Arguments("element a { attribute k { 'v' }, attribute k { 'w' } }", "XQDY0025")]
    [Arguments("attribute { 'xmlns' } { 'u' }", "XQDY0044")]
    [Arguments("document { attribute a { 'v' } }", "XPTY0004")]
    [Arguments("comment { 'a--b' }", "XQDY0072")]
    [Arguments("comment { 'a-' }", "XQDY0072")]
    [Arguments("processing-instruction { 'xml' } { }", "XQDY0064")]
    [Arguments("processing-instruction { 'a b' } { }", "XQDY0041")]
    [Arguments("processing-instruction p { 'a?>b' }", "XQDY0026")]
    [Arguments("namespace { 'a b' } { 'urn:x' }", "XQDY0074")]
    [Arguments("namespace n { () }", "XQDY0101")]
    [Arguments("namespace xmlns { 'urn:x' }", "XQDY0101")]
    [Arguments("text { map { } }", "FOTY0013")]
    public async Task Evaluate_InvalidConstructor_RaisesTheErrorCode(string expression, string code) =>
        await Assert.That(RunError(expression)).IsEqualTo(code);

    [Test]
    public async Task Evaluate_Constructor_UnboundPrefix_RaisesXPST0081() =>
        await Assert.That(RunError("element u:a { }")).IsEqualTo("XPST0081");

    [Test]
    public async Task Evaluate_NamespaceConstructorForThePrefixXml_AddsNoDeclaration() =>
        await Assert
            .That(Run("serialize(element a { namespace xml { 'http://www.w3.org/XML/1998/namespace' } })"))
            .Contains("<a/>");

    private static readonly XPathStaticContext Statics = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V40)
        .WithNamespace("p", "urn:p")
        .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
        .Build();

    [Test]
    [Arguments("element a {}")]
    [Arguments("text { 'a' }")]
    public async Task Evaluate_Constructor_WithACanceledToken_Throws(string item, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var compiled = Compile("(" + string.Join(", ", Enumerable.Repeat(item, 2_000)) + ")");
        using var source = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        await source.CancelAsync();
        using var context = new XPathEvaluationContext { CancellationToken = source.Token };

        _ = await Assert.That(() => compiled.Evaluate(context)).Throws<OperationCanceledException>();
    }

    private static string Run(string expression)
    {
        var compiled = Compile(expression);
        using var context = new XPathEvaluationContext();
        return ArithmeticFixture.Describe(compiled.Evaluate(context));
    }

    private static string RunError(string expression)
    {
        try
        {
            var compiled = Compile(expression);
            using var context = new XPathEvaluationContext();
            _ = compiled.Evaluate(context);
        }
        catch (XPathException failure)
        {
            return failure.Diagnostic.QName.LocalName;
        }

        return "none";
    }

    private static CompiledExpression Compile(string expression)
    {
        _ = XPathParser.TryParse(expression.AsSpan(), XPathVersion.V40, out var syntax, out _);
        if (
            !ExpressionCompiler.TryCompile(
                syntax!,
                expression,
                Statics,
                XPathEngine.CreateRegistry(XPathEngine.AllSlots),
                out var compiled,
                out var diagnostic
            )
        )
        {
            throw new XPathException(diagnostic);
        }

        return compiled!;
    }
}
