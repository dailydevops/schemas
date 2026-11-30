namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Pipeline;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>
/// The names that the build reads from the expressions (#1299): the order of first use, the removal of duplicates, the namespace
/// names of prefixed steps, and the cap stay the same, whichever way the set is probed.
/// </summary>
public class CompilingBindingNamesTests
{
    private static readonly DocumentLocation Origin = new("file:///s.sch", 1, 1);

    private static QueryStaticScope Scope(params SchematronNamespace[] namespaces) =>
        new(namespaces, [], null, SchematronEdition.Iso2016);

    private static CompilingBinding Binding() => new(new FakeQueryBinding());

    [Test]
    public async Task Record_RepeatedNames_AreListedOnceInTheOrderOfFirstUse()
    {
        var binding = Binding();

        binding.Record("a/b/a/c/b", Scope());
        binding.Record("c/d/a", Scope());

        await Assert.That(string.Join("|", binding.Names)).IsEqualTo("a|b|c|d");
        await Assert.That(binding.Names.Count).IsEqualTo(4);
    }

    [Test]
    public async Task Record_RepeatedPrefixedName_ListsTheLocalNameAndTheNamespaceNameOnce()
    {
        var binding = Binding();
        var scope = Scope(
            new SchematronNamespace(Origin, "i", "urn:invoice"),
            new SchematronNamespace(Origin, "j", "urn:invoice"),
            new SchematronNamespace(Origin, "o", "urn:other")
        );

        binding.Record("i:line/i:line/j:price", scope);
        binding.Record("i:line/o:line/z:line", scope);

        await Assert.That(string.Join("|", binding.Names)).IsEqualTo("line|urn:invoice|price|urn:other");
        await Assert.That(binding.Names[0]).IsEqualTo("line");
        await Assert.That(binding.Names[1]).IsEqualTo("urn:invoice");
    }

    [Test]
    public async Task Record_EmptyNamespaceName_IsIgnored()
    {
        var binding = Binding();

        binding.Record("e:x", Scope(new SchematronNamespace(Origin, "e", string.Empty)));

        await Assert.That(string.Join("|", binding.Names)).IsEqualTo("x");
    }

    [Test]
    public async Task Record_MoreThanTheCap_StopsAtTheCapAndKeepsTheFirstNames()
    {
        var binding = Binding();
        var parts = new List<string>();
        for (var i = 0; i < 5000; i++)
        {
            parts.Add("n" + i);
        }

        binding.Record(string.Join("/", parts), Scope());
        binding.Record("n0/late", Scope());

        await Assert.That(binding.Names.Count).IsEqualTo(4096);
        await Assert.That(binding.Names[0]).IsEqualTo("n0");
        await Assert.That(binding.Names[4095]).IsEqualTo("n4095");
        await Assert.That(binding.Names).DoesNotContain("late");
    }
}
