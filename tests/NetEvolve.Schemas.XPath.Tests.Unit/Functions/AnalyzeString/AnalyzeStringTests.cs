namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.AnalyzeString;

using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Tests.Unit.Api;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:analyze-string</c> (Functions and Operators 3.1, 5.6.5): the result tree for no match, nested groups, adjacent matches, and the
/// empty input; the string value of the result; the errors; and the XPath 3.0 version gate. The function is called through the
/// default catalog, because the compiler enables XPath 2.0 only until the XPath 3.0 syntax lands.
/// </summary>
public class AnalyzeStringTests
{
    private const string ResultOpen = "<analyze-string-result>";
    private const string ResultClose = "</analyze-string-result>";

    [Test]
    [Arguments("abc", "x", "", ResultOpen + "<non-match>abc</non-match>" + ResultClose)]
    [Arguments(
        "abc",
        "b",
        "",
        ResultOpen + "<non-match>a</non-match><match>b</match><non-match>c</non-match>" + ResultClose
    )]
    [Arguments("aa", "a", "", ResultOpen + "<match>a</match><match>a</match>" + ResultClose)]
    [Arguments(
        "abcd",
        "(a(b)c)",
        "",
        ResultOpen
            + "<match><group nr=\"1\">a<group nr=\"2\">b</group>c</group></match><non-match>d</non-match>"
            + ResultClose
    )]
    [Arguments(
        "ab",
        "(a)(b)",
        "",
        ResultOpen + "<match><group nr=\"1\">a</group><group nr=\"2\">b</group></match>" + ResultClose
    )]
    [Arguments(
        "xaby",
        "x(a)?(c)?(b)y",
        "",
        ResultOpen + "<match>x<group nr=\"1\">a</group><group nr=\"3\">b</group>y</match>" + ResultClose
    )]
    [Arguments("ab", "a()b", "", ResultOpen + "<match>a<group nr=\"1\"></group>b</match>" + ResultClose)]
    [Arguments(
        "a",
        "(a())",
        "",
        ResultOpen + "<match><group nr=\"1\">a<group nr=\"2\"></group></group></match>" + ResultClose
    )]
    [Arguments(
        "a",
        "(a)()",
        "",
        ResultOpen + "<match><group nr=\"1\">a</group><group nr=\"2\"></group></match>" + ResultClose
    )]
    [Arguments(
        "ab",
        "((a())b())",
        "",
        ResultOpen
            + "<match><group nr=\"1\"><group nr=\"2\">a<group nr=\"3\"></group></group>b<group nr=\"4\"></group></group></match>"
            + ResultClose
    )]
    [Arguments(
        "xabab",
        "(ab)",
        "",
        ResultOpen
            + "<non-match>x</non-match><match><group nr=\"1\">ab</group></match><match><group nr=\"1\">ab</group></match>"
            + ResultClose
    )]
    [Arguments("", "a", "", ResultOpen + ResultClose)]
    [Arguments(
        "ab",
        "((a)|(b))+",
        "",
        ResultOpen + "<match>a<group nr=\"1\"><group nr=\"3\">b</group></group></match>" + ResultClose
    )]
    [Arguments("ba", "(?:(a)|(b))+", "", ResultOpen + "<match>b<group nr=\"1\">a</group></match>" + ResultClose)]
    [Arguments("ab", "(?:(b)|((a)))+", "", ResultOpen + "<match>a<group nr=\"1\">b</group></match>" + ResultClose)]
    [Arguments(
        "ab",
        "((?:(b)|((a)))+)",
        "",
        ResultOpen + "<match><group nr=\"1\">a<group nr=\"2\">b</group></group></match>" + ResultClose
    )]
    [Arguments(
        "a.b",
        ".",
        "q",
        ResultOpen + "<non-match>a</non-match><match>.</match><non-match>b</non-match>" + ResultClose
    )]
    [Arguments(
        "aXb",
        "x",
        "i",
        ResultOpen + "<non-match>a</non-match><match>X</match><non-match>b</non-match>" + ResultClose
    )]
    public async Task Result_IsTheTreeOfMatchesNonMatchesAndGroups(
        string input,
        string pattern,
        string flags,
        string expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Call(Str(input), Str(pattern), Str(flags));

        await Assert.That(Render(result)).IsEqualTo(expected);
    }

    [Test]
    public async Task TwoArgumentForm_AndTheEmptySequence_AreTheSameAsTheirDefaults(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert
            .That(Render(Call(XdmSequence.Empty, Str("a"))))
            .IsEqualTo(Render(Call(Str(string.Empty), Str("a"), Str(string.Empty))));
        await Assert
            .That(Render(Call(Str("abc"), Str("b"))))
            .IsEqualTo(Render(Call(Str("abc"), Str("b"), Str(string.Empty))));
    }

    [Test]
    [Arguments("The quick brown fox", "[a-z]+")]
    [Arguments("abcd", "(a(b)c)")]
    [Arguments("a-b-c", "-")]
    [Arguments("", "a")]
    public async Task StringValueOfTheResult_IsTheInput(
        string input,
        string pattern,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var result = Call(Str(input), Str(pattern), Str("i"));

        await Assert.That(result.Count).IsEqualTo(1);
        await Assert.That(result[0].TryGetNode(out var node)).IsTrue();
        await Assert.That(node.Node.StringValue).IsEqualTo(input);
    }

    [Test]
    public async Task TheResultElements_AreInTheFunctionNamespace(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = Call(Str("a"), Str("(a)"))[0].TryGetNode(out var root);
        var tree = root.Node.Tree!;
        var match = root.Node.FirstChild;
        var group = match.FirstChild;

        await Assert.That(tree.Names.GetString(root.Node.Name.NamespaceUri)).IsEqualTo(ApiFixture.FunctionNamespace);
        await Assert.That(tree.Names.GetString(match.Name.NamespaceUri)).IsEqualTo(ApiFixture.FunctionNamespace);
        await Assert.That(tree.Names.GetString(group.Name.NamespaceUri)).IsEqualTo(ApiFixture.FunctionNamespace);
        await Assert.That(group.FirstAttribute.Name.NamespaceUri.IsEmpty).IsTrue();
    }

    [Test]
    public async Task TheNrAttribute_IsAnnotatedAsPositiveInteger_AndTheElementsAreNotUntyped(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = TryResolve(2, XPathVersion.V31, out var function);
        using var context = new XPathEvaluationContext();
        _ = function!.Call(context, [Str("banana"), Str("(b)(anana)")])[0].TryGetNode(out var root);
        var group = root.Node.FirstChild.FirstChild;
        var nr = new XPathNode(group.FirstAttribute);
        var annotations = context.Annotations;

        await Assert
            .That(XdmTypes.IsDerivedFrom(annotations.GetTypeAnnotation(nr), XdmTypes.Get("positiveInteger")))
            .IsTrue();
        await Assert.That(annotations.TryGetTypedValue(nr, out var typed)).IsTrue();
        await Assert.That(typed.GetSaturatedInteger()).IsEqualTo(1L);
        await Assert.That(annotations.GetTypeAnnotation(new XPathNode(root.Node))).IsNotEqualTo(XdmTypeId.Untyped);
    }

    [Test]
    public async Task TheNrAttribute_IsStillAnnotated_WhenTheHostHasADocumentValidator(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        _ = TryResolve(2, XPathVersion.V31, out var function);
        using var context = new XPathEvaluationContext();
        context.Host.DocumentValidator = new NoDocumentValidator();
        _ = function!.Call(context, [Str("banana"), Str("(b)(anana)")])[0].TryGetNode(out var root);
        var nr = new XPathNode(root.Node.FirstChild.FirstChild.FirstAttribute);

        await Assert
            .That(XdmTypes.IsDerivedFrom(context.Annotations.GetTypeAnnotation(nr), XdmTypes.Get("positiveInteger")))
            .IsTrue();
    }

    private sealed class NoDocumentValidator : NetEvolve.Schemas.XPath.Abstractions.IXPathDocumentValidator
    {
        public NetEvolve.Schemas.XPath.Abstractions.XPathValidatedDocument? Validate(
            NetEvolve.Schemas.Xml.Model.XmlDocumentTree document,
            NetEvolve.Schemas.XPath.Abstractions.XPathDocumentLoadOptions options,
            NetEvolve.Schemas.Resources.IResourceResolver? hintResolver,
            CancellationToken cancellationToken
        ) => null;
    }

    [Test]
    public async Task AnnotationSource_AnnotatesOnlyRegisteredTrees(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var source = AnalyzeStringAnnotationSource.Instance;
        var registered = Tree("7", registered: true);
        var other = Tree("7", registered: false);
        var invalid = Tree("x", registered: true);

        // registered tree: root element, nr attribute, text
        var element = new XPathNode(registered);
        var nr = new XPathNode(registered.FirstAttribute);
        var text = new XPathNode(registered.FirstChild);
        await Assert.That(source.GetTypeAnnotation(element)).IsEqualTo(XdmTypes.Get("anyType"));
        await Assert
            .That(XdmTypes.IsDerivedFrom(source.GetTypeAnnotation(nr), XdmTypes.Get("positiveInteger")))
            .IsTrue();
        await Assert.That(source.GetTypeAnnotation(text)).IsEqualTo(XdmTypeId.UntypedAtomic);
        await Assert.That(source.TryGetTypedValue(nr, out var typed)).IsTrue();
        await Assert.That(typed.GetSaturatedInteger()).IsEqualTo(7L);
        await Assert.That(source.TryGetTypedValues(nr, out var values)).IsTrue();
        await Assert.That(values.Count).IsEqualTo(1);
        await Assert.That(source.TryGetTypedValue(element, out _)).IsFalse();
        await Assert.That(source.TryGetTypedValues(element, out var none)).IsFalse();
        await Assert.That(none.Count).IsEqualTo(0);

        // a non-numeric nr has no typed value
        await Assert.That(source.TryGetTypedValue(new XPathNode(invalid.FirstAttribute), out _)).IsFalse();

        // an unregistered tree keeps the untyped defaults
        var otherElement = new XPathNode(other);
        var otherNr = new XPathNode(other.FirstAttribute);
        await Assert.That(source.GetTypeAnnotation(otherElement)).IsEqualTo(XdmTypeId.Untyped);
        await Assert.That(source.GetTypeAnnotation(otherNr)).IsEqualTo(XdmTypeId.UntypedAtomic);
        await Assert.That(source.TryGetTypedValue(otherNr, out _)).IsFalse();

        await Assert.That(source.HasTypedValue(element)).IsTrue();
        await Assert.That(source.IsNilled(element)).IsFalse();
    }

    private static XmlNode Tree(string nr, bool registered)
    {
        using var builder = new XmlTreeBuilder(trackPositions: false);
        var name = new XmlName(default, builder.Names.Intern("e".AsSpan()), default);
        builder.StartElement(name, default);
        builder.Attribute(new XmlName(default, builder.Names.Intern("nr".AsSpan()), default), nr.AsSpan());
        builder.EndAttributes();
        builder.Text("t".AsSpan(), XmlTextKind.Text);
        builder.EndElement(name);
        var document = builder.Complete().Document;
        if (registered)
        {
            AnalyzeStringAnnotationSource.Register(document.Tree!);
        }

        return document;
    }

    [Test]
    [Arguments("abc", "a*", "", "FORX0003")]
    [Arguments("", "a*", "", "FORX0003")]
    [Arguments("abc", "b", "z", "FORX0001")]
    [Arguments("abc", "(", "", "FORX0002")]
    public async Task Errors_AreReported(
        string input,
        string pattern,
        string flags,
        string code,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var raised = string.Empty;
        try
        {
            _ = Call(Str(input), Str(pattern), Str(flags));
        }
        catch (XPathException failure)
        {
            raised = failure.Diagnostic.Code;
        }

        await Assert.That(raised).IsEqualTo(code);
    }

    [Test]
    public async Task Registry_ResolvesInXPath30AndLater_ButNotInXPath20(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(TryResolve(2, XPathVersion.V20, out _)).IsFalse();
        await Assert.That(TryResolve(2, XPathVersion.V30, out _)).IsTrue();
        await Assert.That(TryResolve(3, XPathVersion.V31, out _)).IsTrue();
        await Assert.That(TryResolve(1, XPathVersion.V31, out _)).IsFalse();
        await Assert.That(TryResolve(4, XPathVersion.V31, out _)).IsFalse();
    }

    private static XdmSequence Str(string value) => XdmSequence.Create(XdmItem.FromString(value));

    private static bool TryResolve(int arity, XPathVersion version, out XPathFunction? function) =>
        FunctionCatalog.Default.Registry.TryResolve(
            XPathStaticContext.Default.ToBuilder().WithVersion(version).Build(),
            new XPathQName(ApiFixture.FunctionNamespace, "analyze-string"),
            arity,
            XPathHostRequirements.None,
            out function
        );

    private static XdmSequence Call(params XdmSequence[] arguments)
    {
        _ = TryResolve(arguments.Length, XPathVersion.V31, out var function);
        using var context = new XPathEvaluationContext();
        return function!.Call(context, arguments);
    }

    private static string Render(XdmSequence result)
    {
        _ = result[0].TryGetNode(out var node);
        var text = new StringBuilder();
        Append(text, node.Node);
        return text.ToString();
    }

    private static void Append(StringBuilder text, XmlNode node)
    {
        if (node.Kind == XmlNodeKind.Text)
        {
            _ = text.Append(node.StringValue);
            return;
        }

        var name = node.Tree!.Names.GetString(node.Name.Local);
        _ = text.Append('<').Append(name);
        for (var attribute = node.FirstAttribute; !attribute.IsEmpty; attribute = attribute.NextAttribute)
        {
            _ = text.Append(' ')
                .Append(node.Tree.Names.GetString(attribute.Name.Local))
                .Append("=\"")
                .Append(attribute.StringValue)
                .Append('"');
        }

        _ = text.Append('>');
        for (var child = node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            Append(text, child);
        }

        _ = text.Append("</").Append(name).Append('>');
    }
}
