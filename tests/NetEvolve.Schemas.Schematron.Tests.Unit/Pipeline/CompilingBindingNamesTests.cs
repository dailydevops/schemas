namespace NetEvolve.Schemas.Schematron.Tests.Unit.Pipeline;

using System;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Pipeline;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Xml.Model.Loading;

/// <summary>The names that <see cref="CompilingBinding"/> collects from the expressions: first use order, no duplicates, no empty names.</summary>
public class CompilingBindingNamesTests
{
    private const string UblNamespace = "urn:oasis:names:specification:ubl:schema:xsd:Invoice-2";

    private static QueryStaticScope Scope() =>
        new(
            [
                new SchematronNamespace(new DocumentLocation("file:///s.sch", 1, 1), "cbc", UblNamespace),
                new SchematronNamespace(new DocumentLocation("file:///s.sch", 1, 1), "dup", UblNamespace),
            ],
            [],
            null,
            SchematronEdition.Iso2016
        );

    [Test]
    public async Task Record_RepeatedAndPrefixedNames_AreCollectedOnceInOrderOfFirstUse()
    {
        var binding = new CompilingBinding(new NoBinding());
        var scope = Scope();

        binding.Record("cbc:ID and line/price > 0".AsSpan(), scope);
        binding.Record("cbc:ID and line/price > number(line) and cbc:Note".AsSpan(), scope);
        binding.Record("dup:ID".AsSpan(), scope);

        await Assert
            .That(binding.Names)
            .IsEquivalentTo(
                ["ID", UblNamespace, "and", "line", "price", "number", "Note"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Record_NameSetBeyondTheCap_StopsCollecting()
    {
        var binding = new CompilingBinding(new NoBinding());
        var text = string.Join(' ', System.Linq.Enumerable.Range(0, 5000).Select(i => "n" + i));

        binding.Record(text.AsSpan(), Scope());

        await Assert.That(binding.Names.Count).IsEqualTo(4096);
        await Assert.That(binding.Names[0]).IsEqualTo("n0");
    }

    [Test]
    public async Task Record_EmptyNamespaceName_IsIgnored()
    {
        var binding = new CompilingBinding(new NoBinding());
        var scope = new QueryStaticScope(
            [new SchematronNamespace(new DocumentLocation("file:///s.sch", 1, 1), "e", string.Empty)],
            [],
            null,
            SchematronEdition.Iso2016
        );

        binding.Record("e:x".AsSpan(), scope);

        await Assert.That(binding.Names).IsEquivalentTo(["x"]);
    }

    [Test]
    public async Task Record_NamespaceNameAtTheCap_IsNotAdded()
    {
        var binding = new CompilingBinding(new NoBinding());
        var text = string.Join(' ', System.Linq.Enumerable.Range(0, 4095).Select(i => "n" + i));
        binding.Record(text.AsSpan(), Scope());

        binding.Record("cbc:last cbc:more".AsSpan(), Scope());

        await Assert.That(binding.Names.Count).IsEqualTo(4096);
        await Assert.That(binding.Names[4095]).IsEqualTo("last");
    }

    private sealed class NoBinding : IQueryBinding
    {
        public string Name => "none";

        public bool AllowsXsltInstructions => false;

        public bool TryCompile(
            ReadOnlySpan<char> text,
            QueryExpressionKind kind,
            QueryStaticScope scope,
            out QueryExpression expression,
            out SchematronProblem problem
        ) => throw new NotSupportedException();

        public IQueryRun BeginRun(QueryResources resources, System.Threading.CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }
}
