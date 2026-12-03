namespace NetEvolve.Schemas.Xsd.Tests.Unit.Components;

using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using static NetEvolve.Schemas.Xsd.Tests.Unit.SchemaDocuments.SchemaFixture;

public class ChameleonTests
{
    private const string Xs = "http://www.w3.org/2001/XMLSchema";

    private static NetEvolve.Schemas.Xsd.SchemaDocuments.SchemaSyntaxNode Element(string attributes)
    {
        var (document, issues) = Parse(
            $"{Open.Replace("<xs:schema ", $"<xs:schema {attributes} ", StringComparison.Ordinal)}<xs:element name=\"e\" type=\"t\"/>{Close}"
        );
        if (issues.Count > 0)
        {
            throw new InvalidOperationException(issues[0].Message);
        }

        return Find(document, "element");
    }

    [Test]
    public async Task Chameleon_DeclaredAndUnprefixedNames_TakeTheIncludingNamespace()
    {
        var scope = new SchemaNamespaceScope("urn:inc", isChameleon: true);
        var element = Element(string.Empty);

        await Assert.That(scope.Declare("e").NamespaceName).IsEqualTo("urn:inc");
        await Assert.That(scope.TryResolve(element, "t", out var reference)).IsTrue();
        await Assert.That(reference.NamespaceName).IsEqualTo("urn:inc");
        await Assert.That(reference.LocalName).IsEqualTo("t");
    }

    [Test]
    [Arguments("t", true, "", "t")]
    [Arguments("xs:string", true, Xs, "string")]
    [Arguments("", false, "", "")]
    [Arguments(":t", false, "", "")]
    [Arguments("xs:", false, "", "")]
    [Arguments("nope:t", false, "", "")]
    public async Task TryResolve_OfASpan_ReadsTheSameNameAsTheString(
        string lexical,
        bool resolved,
        string namespaceName,
        string localName
    )
    {
        var scope = new SchemaNamespaceScope(string.Empty, isChameleon: false);
        var element = Element(string.Empty);

        await Assert.That(scope.TryResolve(element, lexical.AsSpan(), out var fromSpan)).IsEqualTo(resolved);
        await Assert.That(scope.TryResolve(element, lexical, out var fromString)).IsEqualTo(resolved);
        await Assert.That(fromSpan.NamespaceName).IsEqualTo(namespaceName);
        await Assert.That(fromSpan.LocalName).IsEqualTo(localName);
        await Assert.That(fromString).IsEqualTo(fromSpan);
    }

    [Test]
    public async Task TryResolve_OfASpanSlice_ResolvesATokenOfAList()
    {
        var scope = new SchemaNamespaceScope(string.Empty, isChameleon: false);
        const string list = "x xs:int y";

        await Assert.That(scope.TryResolve(Element(string.Empty), list.AsSpan(2, 6), out var name)).IsTrue();
        await Assert.That(name.NamespaceName).IsEqualTo(Xs);
        await Assert.That(name.LocalName).IsEqualTo("int");
    }

    [Test]
    public async Task TryResolve_GuardsItsArguments()
    {
        var scope = new SchemaNamespaceScope(string.Empty, isChameleon: false);
        var element = Element(string.Empty);

        await Assert.That(() => scope.TryResolve(element, (string)null!, out _)).Throws<ArgumentNullException>();
        await Assert.That(() => scope.TryResolve(null!, "t", out _)).Throws<ArgumentNullException>();
        await Assert.That(() => scope.TryResolve(null!, "t".AsSpan(), out _)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task TryResolvePrefix_OfASpan_ReadsTheDeclarations()
    {
        var element = Element("xmlns:p=\"urn:p\"");

        await Assert.That(element.TryResolvePrefix("xxpxx".AsSpan(2, 1), out var found)).IsTrue();
        await Assert.That(found).IsEqualTo("urn:p");
        await Assert.That(element.TryResolvePrefix(ReadOnlySpan<char>.Empty, out var none)).IsFalse();
        await Assert.That(none).IsEmpty();
        await Assert.That(element.TryResolvePrefix("q".AsSpan(), out _)).IsFalse();
    }

    [Test]
    public async Task Chameleon_PrefixedName_KeepsItsNamespace()
    {
        var scope = new SchemaNamespaceScope("urn:inc", isChameleon: true);

        await Assert.That(scope.TryResolve(Element(string.Empty), "xs:string", out var reference)).IsTrue();
        await Assert.That(reference.NamespaceName).IsEqualTo(Xs);
    }

    [Test]
    public async Task Chameleon_DefaultNamespaceDeclaration_Wins()
    {
        var scope = new SchemaNamespaceScope("urn:inc", isChameleon: true);

        await Assert.That(scope.TryResolve(Element("xmlns=\"urn:default\""), "t", out var reference)).IsTrue();
        await Assert.That(reference.NamespaceName).IsEqualTo("urn:default");
    }

    [Test]
    public async Task NonChameleon_UnprefixedNameWithoutDefault_HasNoNamespace()
    {
        var scope = new SchemaNamespaceScope("urn:own", isChameleon: false);

        await Assert.That(scope.Declare("e").NamespaceName).IsEqualTo("urn:own");
        await Assert.That(scope.TryResolve(Element(string.Empty), "t", out var reference)).IsTrue();
        await Assert.That(reference.NamespaceName).IsEmpty();
    }

    [Test]
    [Arguments("nope:t")]
    [Arguments(":t")]
    [Arguments("xs:")]
    [Arguments("")]
    public async Task UnboundOrMalformedName_DoesNotResolve(string lexical)
    {
        var scope = new SchemaNamespaceScope("urn:own", isChameleon: false);

        await Assert.That(scope.TryResolve(Element(string.Empty), lexical, out _)).IsFalse();
    }
}
