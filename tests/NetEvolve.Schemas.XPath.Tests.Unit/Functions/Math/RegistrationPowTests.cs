namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Math;

using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Functions.Math;

/// <summary>
/// The IEEE special cases of the power helper behind <c>math:pow</c> and <c>math:exp10</c>, which must not depend on the target
/// framework (Functions and Operators 3.1, 4.8.5).
/// </summary>
public class RegistrationPowTests
{
    [Test]
    [Arguments(1.0, double.NaN, 1.0)]
    [Arguments(1.0, double.PositiveInfinity, 1.0)]
    [Arguments(1.0, double.NegativeInfinity, 1.0)]
    [Arguments(double.NaN, 0.0, 1.0)]
    [Arguments(double.PositiveInfinity, 0.0, 1.0)]
    [Arguments(-1.0, double.PositiveInfinity, 1.0)]
    [Arguments(-1.0, double.NegativeInfinity, 1.0)]
    [Arguments(2.0, 10.0, 1024.0)]
    [Arguments(-8.0, 3.0, -512.0)]
    public async Task Pow_ReturnsTheIeeeSpecialCases(
        double x,
        double y,
        double expected,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(Registration.Pow(x, y)).IsEqualTo(expected);
    }

    [Test]
    public async Task Pow_KeepsNaNForANaNExponentWithAnotherBase(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        await Assert.That(double.IsNaN(Registration.Pow(2.0, double.NaN))).IsTrue();
        await Assert.That(double.IsNaN(Registration.Pow(double.NaN, 2.0))).IsTrue();
    }
}
