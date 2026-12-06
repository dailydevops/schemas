namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.StaticTyping;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation.StaticTyping;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The inference environment: declared variable types and the resolution of sequence types.</summary>
public class StaticTypeEnvironmentTests
{
    private const string Ns = "urn:test";

    private static readonly XPathStaticContext Context = XPathStaticContext
        .Default.ToBuilder()
        .WithVersion(XPathVersion.V31)
        .WithNamespace("t", Ns)
        .WithVariable(Name("fn"), "function(xs:integer, xs:string) as xs:boolean")
        .WithVariable(Name("anyfn"), "function(*)")
        .WithVariable(Name("map"), "map(xs:string, xs:integer*)")
        .WithVariable(Name("anymap"), "map(*)")
        .WithVariable(Name("arr"), "array(xs:integer)")
        .WithVariable(Name("anyarr"), "array(*)")
        .WithVariable(Name("empty"), "empty-sequence()")
        .WithVariable(Name("paren"), "(xs:integer)?")
        .WithVariable(Name("txt"), "text()")
        .WithVariable(Name("com"), "comment()")
        .WithVariable(Name("ns"), "namespace-node()")
        .WithVariable(Name("pi"), "processing-instruction(x)")
        .WithVariable(Name("el"), "element(t:e)")
        .WithVariable(Name("at"), "attribute(a)")
        .WithVariable(Name("doc"), "document-node(element(r))")
        .WithVariable(Name("doc2"), "document-node()")
        .WithVariable(Name("unparsable"), "((")
        .WithVariable(Name("unknownprefix"), "zz:thing")
        .Build();

    private static XPathQName Name(string local) => new(string.Empty, local);

    private static StaticTypeEnvironment Env() => StaticTypeEnvironment.Create(Context);

    private static string Variable(string name) => Env().VariableType(QName(name)).ToString();

    private static QualifiedName QName(string text) =>
        Parse($"${text}") is VariableReference reference ? reference.Name : throw new InvalidOperationException(text);

    private static Expression Parse(string text) =>
        XPathParser.TryParse(text, XPathVersion.V31, 100, out var syntax, out _)
            ? syntax!
            : throw new InvalidOperationException(text);

    private static SequenceType Type(string text) => ((InstanceOfExpression)Parse("() instance of " + text)).Type;

    [Test]
    public void Create_NullContext_Throws() =>
        Assert.Throws<ArgumentNullException>(() => StaticTypeEnvironment.Create(null!));

    [Test]
    public async Task Create_ExposesTheContext() => await Assert.That(Env().Context).IsSameReferenceAs(Context);

    [Test]
    [Arguments("fn", "function(xs:integer, xs:string) as xs:boolean")]
    [Arguments("anyfn", "function(*)")]
    [Arguments("map", "map(xs:string, xs:integer*)")]
    [Arguments("anymap", "map(*)")]
    [Arguments("arr", "array(xs:integer)")]
    [Arguments("anyarr", "array(*)")]
    [Arguments("empty", "empty-sequence()")]
    [Arguments("paren", "xs:integer?")]
    [Arguments("txt", "text()")]
    [Arguments("com", "comment()")]
    [Arguments("ns", "namespace-node()")]
    [Arguments("doc2", "document-node()")]
    [Arguments("unparsable", "item()*")]
    [Arguments("unknownprefix", "item()*")]
    [Arguments("zz:v", "item()*")]
    public async Task VariableType_ReadsTheDeclaredSequenceType(string name, string expected) =>
        await Assert.That(Variable(name)).IsEqualTo(expected);

    [Test]
    [Arguments("pi")]
    [Arguments("el")]
    [Arguments("at")]
    [Arguments("doc")]
    public async Task VariableType_NodeTests_KeepTheKind(string name) =>
        await Assert.That(Variable(name)).IsNotEqualTo("item()*");

    [Test]
    public async Task VariableType_AskedTwice_ReturnsTheCachedInstance()
    {
        var env = Env();

        var first = env.VariableType(QName("fn"));

        await Assert.That(env.VariableType(QName("fn"))).IsSameReferenceAs(first);
    }

    [Test]
    public void VariableType_NullName_Throws() => Assert.Throws<ArgumentNullException>(() => Env().VariableType(null!));

    [Test]
    public async Task VariableType_NameWithNamespaceUri_ResolvesTheDeclaredVariable()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithVariable(new XPathQName(Ns, "v"), "xs:date").Build();
        var env = StaticTypeEnvironment.Create(context);

        var type = env.VariableType(QName("Q{" + Ns + "}v"));

        await Assert.That(type.ToString()).IsEqualTo("xs:date");
    }

    [Test]
    [Arguments("xs:integer", "xs:integer")]
    [Arguments("xs:integer*", "xs:integer*")]
    [Arguments("xs:integer+", "xs:integer+")]
    [Arguments("xs:integer?", "xs:integer?")]
    [Arguments("empty-sequence()", "empty-sequence()")]
    [Arguments("item()", "item()")]
    [Arguments("node()", "node()")]
    [Arguments("element()", "element(*)")]
    [Arguments("schema-element(e)", "element(*)")]
    [Arguments("schema-attribute(a)", "attribute(*)")]
    [Arguments("attribute()", "attribute(*)")]
    [Arguments("document-node(element(e))", "document-node(element(e))")]
    [Arguments("document-node(schema-element(e))", "document-node()")]
    [Arguments("map(*)", "map(*)")]
    [Arguments("array(*)", "array(*)")]
    [Arguments("function(*)", "function(*)")]
    [Arguments("zz:thing", "item()*")]
    public async Task Convert_SequenceType_GivesTheStaticType(string text, string expected) =>
        await Assert.That(Env().Convert(Type(text)).ToString()).IsEqualTo(expected);

    [Test]
    public async Task Convert_ElementTestWithPrefix_ExpandsWithTheStaticNamespaces()
    {
        var type = Env().Convert(Type("element(t:e)")).ToString();

        await Assert.That(type).Contains(Ns);
    }

    [Test]
    public void Convert_Null_Throws() => Assert.Throws<ArgumentNullException>(() => Env().Convert(null!));

    [Test]
    public async Task AtomicType_KnownName_GivesTheAtomicType() =>
        await Assert.That(Env().AtomicType(QName("xs:integer")).ToString()).IsEqualTo("xs:integer");

    [Test]
    public async Task AtomicType_UnknownPrefix_WidensToAnyAtomicType() =>
        await Assert.That(Env().AtomicType(QName("zz:t")).ToString()).IsEqualTo("xs:anyAtomicType");

    [Test]
    public void AtomicType_Null_Throws() => Assert.Throws<ArgumentNullException>(() => Env().AtomicType(null!));

    [Test]
    public async Task Convert_UnprefixedElementName_UsesTheDefaultElementNamespace()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithDefaultElementNamespace(Ns).Build();
        var env = StaticTypeEnvironment.Create(context);

        await Assert.That(env.Convert(Type("element(e)")).ToString()).Contains(Ns);
    }

    [Test]
    public async Task Convert_UnprefixedAttributeName_StaysInNoNamespace()
    {
        var context = XPathStaticContext.Default.ToBuilder().WithDefaultElementNamespace(Ns).Build();
        var env = StaticTypeEnvironment.Create(context);

        await Assert.That(env.Convert(Type("attribute(a)")).ToString()).DoesNotContain(Ns);
    }
}
