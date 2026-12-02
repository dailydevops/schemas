namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Sequences;

using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Functions.Sequences;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>The exact hash of integers and decimals that <c>fn:distinct-values</c> uses when no float or double is among the values (#1930).</summary>
public class AtomicEqualityExactHashTests
{
    [Test]
    public async Task ExactHash_OfEqualIntegersAndDecimals_IsTheSame(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var integer = XdmItem.FromInteger(9_000_000_000_000_000);
        var decimalValue = XdmItem.FromDecimal(new XsdDecimal(new BigInteger(9_000_000_000_000_000), 0));
        var big = XdmItem.FromBigInteger(BigInteger.Pow(10, 30));
        var bigDecimal = XdmItem.FromDecimal(new XsdDecimal(BigInteger.Pow(10, 29), -1));

        await Assert
            .That(AtomicEquality.HashCode(in integer, exactNumbers: true))
            .IsEqualTo(AtomicEquality.HashCode(in decimalValue, exactNumbers: true));
        await Assert
            .That(AtomicEquality.HashCode(in big, exactNumbers: true))
            .IsEqualTo(AtomicEquality.HashCode(in bigDecimal, exactNumbers: true));
    }

    [Test]
    public async Task ExactHash_OfNeighboringLargeIntegers_Differs(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var first = XdmItem.FromInteger(9_000_000_000_000_000);
        var second = XdmItem.FromInteger(9_000_000_000_000_001);

        await Assert
            .That(AtomicEquality.HashCode(in first, exactNumbers: true))
            .IsNotEqualTo(AtomicEquality.HashCode(in second, exactNumbers: true));
        await Assert
            .That(AtomicEquality.HashCode(in first, exactNumbers: false))
            .IsEqualTo(AtomicEquality.HashCode(in second, exactNumbers: false));
    }

    [Test]
    public async Task ExactHash_OfAFloatingPointValue_FallsBackToTheFloatHash(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var number = XdmItem.FromDouble(2.5);

        await Assert
            .That(AtomicEquality.HashCode(in number, exactNumbers: true))
            .IsEqualTo(AtomicEquality.HashCode(in number, exactNumbers: false));
    }
}
