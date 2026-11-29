namespace NetEvolve.Schemas.Xsd.Tests.Unit.Components;

using NetEvolve.Schemas.Formats;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Wildcards.Negation;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Components.Fixture;

public class ComponentNamesTests
{
    private static void AddElements(ComponentRegistry registry, params string[] names)
    {
        foreach (var name in names)
        {
            registry.Add(new RefComponent(XsdComponentKind.ElementDeclaration, name, 1));
        }
    }

    private static string[] Locals(IEnumerable<NetEvolve.Schemas.XPath.Api.XPathQName> names) =>
        names.Select(n => n.LocalName).OrderBy(n => n, StringComparer.Ordinal).ToArray();

    [Test]
    public async Task NamesOf_Registry_ListsOneKind()
    {
        var registry = NewRegistry(out _);
        AddElements(registry, "b", "a");
        registry.Add(new RefComponent(XsdComponentKind.AttributeDeclaration, "x", 1));

        await Assert.That(Locals(registry.NamesOf(XsdComponentKind.ElementDeclaration))).IsEquivalentTo(["a", "b"]);
        await Assert.That(Locals(registry.NamesOf(XsdComponentKind.AttributeDeclaration))).IsEquivalentTo(["x"]);
        await Assert.That(registry.NamesOf(XsdComponentKind.Particle)).IsEmpty();
    }

    [Test]
    public async Task NamesOf_RegistryAndSetWithAParent_ListEachNameOnce()
    {
        var parentRegistry = NewRegistry(out _);
        AddElements(parentRegistry, "a", "b");
        var parent = parentRegistry.Freeze(XsdVersion.V11);

        var registry = new ComponentRegistry(
            new XsdIssueReporter(new ValidationIssueCollector(ValidationLimits.Default)),
            parent
        );
        AddElements(registry, "b", "c");

        await Assert
            .That(Locals(registry.NamesOf(XsdComponentKind.ElementDeclaration)))
            .IsEquivalentTo(["a", "b", "c"]);

        var set = registry.Freeze(XsdVersion.V11);
        await Assert
            .That(Locals(set.WithParent(parent).NamesOf(XsdComponentKind.ElementDeclaration)))
            .IsEquivalentTo(["a", "b", "c"]);
        await Assert.That(set.NamesOf(XsdComponentKind.Particle)).IsEmpty();
    }

    [Test]
    public async Task AllNames_OfTheSources_ListTheirNames()
    {
        var registry = NewRegistry(out _);
        AddElements(registry, "a", "b");

        await Assert
            .That(Locals(DeclaredNames.Of(registry, XsdComponentKind.ElementDeclaration).AllNames))
            .IsEquivalentTo(["a", "b"]);
        await Assert.That(Locals(DeclaredNames.Of([Name("c")]).AllNames)).IsEquivalentTo(["c"]);
    }
}
