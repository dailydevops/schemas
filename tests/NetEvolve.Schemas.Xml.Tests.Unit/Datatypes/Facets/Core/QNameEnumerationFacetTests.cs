namespace NetEvolve.Schemas.Xml.Tests.Unit.Datatypes.Facets.Core;

using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Facets.Core;
using NetEvolve.Schemas.Xml.Datatypes.QNames;

public class QNameEnumerationFacetTests
{
    private sealed class Context(params (string Prefix, string Uri)[] bindings) : INamespaceContext
    {
        public bool TryResolvePrefix(ReadOnlySpan<char> prefix, out string? namespaceName)
        {
            foreach (var (p, uri) in bindings)
            {
                if (prefix.SequenceEqual(p.AsSpan()))
                {
                    namespaceName = uri;
                    return true;
                }
            }

            namespaceName = null;
            return false;
        }
    }

    private static XsdQName Name(string lexical, params (string Prefix, string Uri)[] bindings) =>
        XsdQName.Parse(lexical.AsSpan(), new Context(bindings)).Value;

    [Test]
    public async Task Kind_IsEnumeration() =>
        await Assert.That(new QNameEnumerationFacet([Name("a")]).Kind).IsEqualTo(FacetKind.Enumeration);

    [Test]
    public async Task IsSatisfiedBy_ComparesNamespaceAndLocalName_NotThePrefix()
    {
        var facet = new QNameEnumerationFacet([Name("a:x", ("a", "urn:one")), Name("y")]);

        await Assert.That(facet.IsSatisfiedBy(Name("b:x", ("b", "urn:one")))).IsTrue();
        await Assert.That(facet.IsSatisfiedBy(Name("y"))).IsTrue();
        await Assert.That(facet.IsSatisfiedBy(Name("a:x", ("a", "urn:two")))).IsFalse();
        await Assert.That(facet.IsSatisfiedBy(Name("x"))).IsFalse();
        await Assert.That(facet.IsSatisfiedBy(Name("a:z", ("a", "urn:one")))).IsFalse();
    }

    [Test]
    public async Task IsSatisfiedBy_NoListedValue_RejectsEverything() =>
        await Assert.That(new QNameEnumerationFacet([]).IsSatisfiedBy(Name("a"))).IsFalse();

    [Test]
    public async Task Constructor_ListedValuesAreCopied()
    {
        var values = new List<XsdQName> { Name("a") };
        var facet = new QNameEnumerationFacet(values);

        values.Clear();

        await Assert.That(facet.IsSatisfiedBy(Name("a"))).IsTrue();
    }

    [Test]
    public async Task Constructor_NullValues_IsRejected() =>
        await Assert.That(() => new QNameEnumerationFacet(null!)).Throws<ArgumentNullException>();
}
