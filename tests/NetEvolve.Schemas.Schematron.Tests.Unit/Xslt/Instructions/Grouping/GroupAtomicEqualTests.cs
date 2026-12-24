namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Grouping;

using System.Threading.Tasks;
using static NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Grouping.Gr;

/// <summary>
/// The grouping keys of <c>xsl:for-each-group</c> under the <c>xslt4</c> binding compare as <c>fn:atomic-equal</c> does (XSLT 4.0
/// draft); under <c>xslt3</c> the XSLT 3.0 rules stay.
/// </summary>
public class GroupAtomicEqualTests
{
    private static int Groups(string binding, string keys, bool groupBy)
    {
        var element = groupBy ? By(keys, ".", 10, Members(11)) : Adjacent(keys, ".", 10, Members(11));
        var result = new GroupHarness(element, binding: binding).Result();

        return result.Split(';', System.StringSplitOptions.RemoveEmptyEntries).Length;
    }

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Xslt4_ADecimalAndTheNearestDouble_AreTwoGroups(bool groupBy) =>
        await Assert.That(Groups("xslt4", "dec:0.1, dbl:0.1", groupBy)).IsEqualTo(2);

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Xslt3_ADecimalAndTheNearestDouble_AreOneGroup(bool groupBy) =>
        await Assert.That(Groups("xslt3", "dec:0.1, dbl:0.1", groupBy)).IsEqualTo(1);

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Xslt4_ADateWithAndWithoutATimeZone_AreTwoGroups(bool groupBy) =>
        await Assert.That(Groups("xslt4", "date:2020-01-01Z, date:2020-01-01", groupBy)).IsEqualTo(2);

    [Test]
    [Arguments(true)]
    [Arguments(false)]
    public async Task Xslt3_ADateWithAndWithoutATimeZone_AreOneGroup(bool groupBy) =>
        await Assert.That(Groups("xslt3", "date:2020-01-01Z, date:2020-01-01", groupBy)).IsEqualTo(1);

    [Test]
    public async Task Xslt4_NaNAndNaN_AreOneGroup() =>
        await Assert.That(Groups("xslt4", "dbl:NaN, dbl:NaN", true)).IsEqualTo(1);

    [Test]
    public async Task Xslt4_EqualValuesOfDifferentNumericTypes_AreOneGroup() =>
        await Assert.That(Groups("xslt4", "int:1, dec:1.0, dbl:1e0", true)).IsEqualTo(1);
}
