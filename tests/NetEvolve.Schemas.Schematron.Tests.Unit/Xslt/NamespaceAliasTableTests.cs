namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt;

using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Xslt.NamespaceAliases;

/// <summary>The lookup of <see cref="XsltNamespaceAliasTable"/> (#35): the import precedence decides, a later declaration wins a tie.</summary>
public class NamespaceAliasTableTests
{
    private static XsltNamespaceAliasDeclaration Alias(string result) => new("urn:s", "p", result);

    [Test]
    public async Task TryGet_OnTheEmptyTable_FindsNothing()
    {
        await Assert.That(XsltNamespaceAliasTable.Empty.TryGet("urn:s", out _)).IsFalse();
        await Assert.That(XsltNamespaceAliasTable.Empty.TryGet(string.Empty, out _)).IsFalse();
    }

    [Test]
    public async Task TryGet_OfSeveralDeclarations_TakesTheHighestPrecedence()
    {
        var table = new XsltNamespaceAliasTable([(Alias("urn:high"), 2), (Alias("urn:low"), 1)]);

        await Assert.That(table.TryGet("urn:s", out var alias)).IsTrue();
        await Assert.That(alias.ResultUri).IsEqualTo("urn:high");
        await Assert.That(table.TryGet("urn:other", out _)).IsFalse();
    }

    [Test]
    public async Task TryGet_OfEqualPrecedence_TakesTheLaterDeclaration()
    {
        var table = new XsltNamespaceAliasTable([(Alias("urn:first"), 1), (Alias("urn:second"), 1)]);

        await Assert.That(table.TryGet("urn:s", out var alias)).IsTrue();
        await Assert.That(alias.ResultUri).IsEqualTo("urn:second");
    }

    [Test]
    public async Task TryGetResult_GivesThePrefixAndTheNamespaceOfTheResult()
    {
        var table = new XsltNamespaceAliasTable([(Alias("urn:result"), 1)]);

        await Assert.That(table.TryGetResult("urn:s", out var prefix, out var uri)).IsTrue();
        await Assert.That(prefix).IsEqualTo("p");
        await Assert.That(uri).IsEqualTo("urn:result");
        await Assert.That(table.TryGetResult("urn:other", out _, out _)).IsFalse();
    }
}
