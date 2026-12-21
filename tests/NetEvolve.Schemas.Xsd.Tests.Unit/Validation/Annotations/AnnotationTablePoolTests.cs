namespace NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Annotations;

using NetEvolve.Schemas.Xsd.Tests.Unit.Validation.Core;
using NetEvolve.Schemas.Xsd.Validation.Annotations;

public class AnnotationTablePoolTests
{
    private static AnnotationRecord Element(int ordinal) =>
        new(ordinal, -1, SchemaFixture.Simple("integer"), XsdValidity.Valid, false);

    [Test]
    public async Task Return_OfATableThatIsNotPooled_KeepsItsRecords()
    {
        var table = new AnnotationTable();
        table.Element(Element(2));

        table.Return();

        await Assert.That(table.ElementOrdinalLimit).IsEqualTo(2);
        await Assert.That(table.TryGetElement(2, out _)).IsTrue();
    }

    [Test]
    public async Task Return_OfAPooledTable_LeavesItEmpty_AndItTakesNewRecordsAgain()
    {
        var table = AnnotationTable.Pooled();
        table.Return(); // nothing rented yet
        for (var ordinal = 1; ordinal <= 100; ordinal++)
        {
            table.Element(Element(ordinal));
        }

        table.Return();
        table.Return(); // a second return finds nothing to give back

        await Assert.That(table.ElementOrdinalLimit).IsEqualTo(0);
        await Assert.That(table.TryGetElement(50, out _)).IsFalse();

        table.Element(Element(5));

        await Assert.That(table.TryGetElement(5, out _)).IsTrue();
        table.Return();
    }
}
