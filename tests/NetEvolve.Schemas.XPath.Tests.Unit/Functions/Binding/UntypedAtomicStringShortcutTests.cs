namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binding;

using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Casting.Core;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The string shortcuts of the untyped cast and of the string value of an atomic item give the answer of the casting table.
/// </summary>
public class UntypedAtomicStringShortcutTests
{
    [Test]
    [Arguments("")]
    [Arguments("  padded \t")]
    [Arguments("abc")]
    [Arguments("1E3")]
    [Arguments("ÄÖ ")]
    public async Task Cast_ToXsString_MatchesTheCastingTable(string lexical)
    {
        var viaTable = CastingCatalog.Default.Table.TryCast(
            XdmItem.FromUntypedAtomic(lexical),
            XdmTypeId.XsString,
            out var expected
        );

        var actual = UntypedAtomicCast.Cast(lexical, XdmTypeId.XsString);

        _ = await Assert.That(viaTable).IsEqualTo(CastStatus.Ok);
        _ = await Assert.That(actual.TryGetString(out var text)).IsTrue();
        _ = await Assert.That(expected.TryGetString(out var expectedText)).IsTrue();
        _ = await Assert.That(text).IsEqualTo(expectedText);
    }

    [Test]
    [Arguments("")]
    [Arguments(" x ")]
    [Arguments("42")]
    public async Task OfAtomic_StringAndUntypedAtomic_MatchTheCastingTable(string lexical)
    {
        foreach (var item in new[] { XdmItem.FromString(lexical), XdmItem.FromUntypedAtomic(lexical) })
        {
            _ = CastingCatalog.Default.Table.TryCast(item, XdmTypeId.XsString, out var expected);
            _ = expected.TryGetString(out var expectedText);

            _ = await Assert.That(StringFunction.OfAtomic(in item)).IsEqualTo(expectedText);
        }
    }

    [Test]
    public async Task OfAtomic_NumericItem_StillUsesTheCastingTable()
    {
        var item = XdmItem.FromInteger(42);

        _ = await Assert.That(StringFunction.OfAtomic(in item)).IsEqualTo("42");
    }
}
