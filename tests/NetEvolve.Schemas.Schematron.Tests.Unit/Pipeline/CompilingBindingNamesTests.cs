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

        binding.Record("cbc:ID and line/price > 0", scope);
        binding.Record("cbc:ID and line/price > number(line) and cbc:Note", scope);
        binding.Record("dup:ID", scope);

        await Assert
            .That(binding.Names)
            .IsEquivalentTo(
                ["ID", UblNamespace, "and", "line", "price", "number", "Note"],
                TUnit.Assertions.Enums.CollectionOrdering.Matching
            );
    }

    [Test]
    public async Task Record_KeepsTheTextInstanceWithoutCopying()
    {
        var binding = new CompilingBinding(new NoBinding());
        var text = new string('a', 5) + "/b";

        binding.Record(text, Scope());

        await Assert.That(ReferenceEquals(binding.Texts[0], text)).IsTrue();
    }

    [Test]
    public async Task Record_StringLiterals_ContributeNoNames()
    {
        var binding = new CompilingBinding(new NoBinding());

        binding.Record("cbc:ID = ('AB CD EF' , \"GH it's\", 'it''s IJ') and line", Scope());

        await Assert
            .That(binding.Names)
            .IsEquivalentTo(["ID", UblNamespace, "and", "line"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Record_LongLiteralBeforeRealNames_DoesNotFillTheCap()
    {
        var binding = new CompilingBinding(new NoBinding());
        var literal = string.Join(' ', System.Linq.Enumerable.Range(0, 5000).Select(i => $"c{i}"));

        binding.Record($"not(x = '{literal}') and later", Scope());

        await Assert
            .That(binding.Names)
            .IsEquivalentTo(["not", "x", "and", "later"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Record_UnterminatedLiteral_SkipsToTheEnd()
    {
        var binding = new CompilingBinding(new NoBinding());

        binding.Record("a = 'b c", Scope());

        await Assert.That(binding.Names).IsEquivalentTo(["a"]);
    }

    [Test]
    public async Task Record_UnterminatedComment_SkipsToTheEnd()
    {
        var binding = new CompilingBinding(new NoBinding());

        binding.Record("a (: b (: c :) d", Scope());
        binding.Record("e (: f :", Scope());
        binding.Record("g (", Scope());

        await Assert
            .That(binding.Names)
            .IsEquivalentTo(["a", "e", "g"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Record_XPathComment_ContributesNoNames()
    {
        var binding = new CompilingBinding(new NoBinding());

        binding.Record("a (: x (: nested :) y :) and b", Scope());

        await Assert
            .That(binding.Names)
            .IsEquivalentTo(["a", "and", "b"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }

    [Test]
    public async Task Record_NameSetBeyondTheCap_StopsCollecting()
    {
        var binding = new CompilingBinding(new NoBinding());
        var text = string.Join(' ', System.Linq.Enumerable.Range(0, 5000).Select(i => $"n{i}"));

        binding.Record(text, Scope());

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

        binding.Record("e:x", scope);

        await Assert.That(binding.Names).IsEquivalentTo(["x"]);
    }

    [Test]
    public async Task Record_NamespaceNameAtTheCap_IsNotAdded()
    {
        var binding = new CompilingBinding(new NoBinding());
        var text = string.Join(' ', System.Linq.Enumerable.Range(0, 4095).Select(i => $"n{i}"));
        binding.Record(text, Scope());

        binding.Record("cbc:last cbc:more", Scope());

        await Assert.That(binding.Names.Count).IsEqualTo(4096);
        await Assert.That(binding.Names[4095]).IsEqualTo("last");
    }

    private sealed class NoBinding : IQueryBinding
    {
        public string Name => "none";

        public bool AllowsXsltInstructions => false;

        public bool TryCompile(
            string text,
            QueryExpressionKind kind,
            QueryStaticScope scope,
            out QueryExpression expression,
            out SchematronProblem problem
        ) => throw new NotSupportedException();

        public IQueryRun BeginRun(QueryResources resources, System.Threading.CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    [Test]
    public async Task Record_NamesFollowTheNameRulesOfXml()
    {
        var binding = new CompilingBinding(new NoBinding());

        // U+00AA is a letter for the runtime but no name start of XML; U+1C90 and U+1C91 are name characters of XML.
        binding.Record("\u00AAfoo \u1C90\u1C91 bar", Scope());

        await Assert
            .That(binding.Names)
            .IsEquivalentTo(["foo", "\u1C90\u1C91", "bar"], TUnit.Assertions.Enums.CollectionOrdering.Matching);
    }
}
