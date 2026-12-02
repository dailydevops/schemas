namespace NetEvolve.Schemas.XPath.Tests.Unit.Xdm.Maps;

using System.Linq;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The hash of a numeric map key follows its exact value, so that integers near 2^50 do not share one bucket.</summary>
public class MapKeysNumericHashTests
{
    private const long TwoToFifty = 1L << 50;

    [Test]
    public async Task Hash_ConsecutiveIntegersNear2To50_AreDistinct()
    {
        var hashes = Enumerable
            .Range(0, 1000)
            .Select(i => MapKeys.Hash(XdmItem.FromInteger(TwoToFifty + i)))
            .Distinct()
            .Count();

        await Assert.That(hashes).IsEqualTo(1000);
    }

    [Test]
    public async Task Hash_Integer2To50AndTheEqualDouble_AreTheSame()
    {
        var integer = XdmItem.FromInteger(TwoToFifty);
        var number = XdmItem.FromDouble(TwoToFifty);
        var narrow = XdmItem.FromFloat(TwoToFifty);

        await Assert.That(MapKeys.SameKey(in integer, in number)).IsTrue();
        await Assert.That(MapKeys.Hash(in number)).IsEqualTo(MapKeys.Hash(in integer));
        await Assert.That(MapKeys.Hash(in narrow)).IsEqualTo(MapKeys.Hash(in integer));
    }

    [Test]
    public async Task Hash_IntegerAndTheEqualDecimal_AreTheSame()
    {
        var integer = XdmItem.FromInteger(42);
        var number = XdmItem.FromDecimal(XsdDecimal.Parse("42.000").Value);
        var half = XdmItem.FromDouble(0.5);
        var halfDecimal = XdmItem.FromDecimal(XsdDecimal.Parse("0.50").Value);

        await Assert.That(MapKeys.Hash(in number)).IsEqualTo(MapKeys.Hash(in integer));
        await Assert.That(MapKeys.Hash(in half)).IsEqualTo(MapKeys.Hash(in halfDecimal));
    }

    [Test]
    public async Task Hash_ZerosNaNAndInfinities_AreStable()
    {
        var positive = XdmItem.FromDouble(0d);
        var negative = XdmItem.FromDouble(-0d);
        var integer = XdmItem.FromInteger(0);
        var nan = XdmItem.FromDouble(double.NaN);
        var narrowNaN = XdmItem.FromFloat(float.NaN);
        var infinity = XdmItem.FromDouble(double.PositiveInfinity);
        var narrowInfinity = XdmItem.FromFloat(float.PositiveInfinity);

        await Assert.That(MapKeys.Hash(in negative)).IsEqualTo(MapKeys.Hash(in positive));
        await Assert.That(MapKeys.Hash(in integer)).IsEqualTo(MapKeys.Hash(in positive));
        await Assert.That(MapKeys.Hash(in narrowNaN)).IsEqualTo(MapKeys.Hash(in nan));
        await Assert.That(MapKeys.Hash(in narrowInfinity)).IsEqualTo(MapKeys.Hash(in infinity));
        await Assert
            .That(MapKeys.Hash(XdmItem.FromDouble(double.NegativeInfinity)))
            .IsNotEqualTo(MapKeys.Hash(in infinity));
    }
}
