namespace NetEvolve.Schemas.Tests.Unit.Contract;

public class DocumentLocationOffsetTests
{
    [Test]
    public async Task Constructor_WithoutOffset_ReportsUnknownOffset()
    {
        var location = new DocumentLocation("a.xml", 2, 3);

        await Assert.That(location.Offset).IsEqualTo(-1L);
    }

    [Test]
    public async Task Constructor_WithOffset_ReportsOffset()
    {
        var location = new DocumentLocation("a.xml", 2, 3, 42L);

        await Assert.That(location.Offset).IsEqualTo(42L);
        await Assert.That(location.Line).IsEqualTo(2);
        await Assert.That(location.Column).IsEqualTo(3);
    }

    [Test]
    public async Task Constructor_OffsetBelowUnknown_ThrowsArgumentOutOfRangeException()
    {
        await Assert.That(() => new DocumentLocation("a.xml", 1, 1, -2L)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Constructor_NegativeLine_ThrowsArgumentOutOfRangeException()
    {
        await Assert.That(() => new DocumentLocation("a.xml", -1, 1, 0L)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Constructor_NegativeColumn_ThrowsArgumentOutOfRangeException()
    {
        await Assert.That(() => new DocumentLocation("a.xml", 1, -1, 0L)).Throws<ArgumentOutOfRangeException>();
    }

    [Test]
    public async Task Equals_DifferentOffsets_AreNotEqual()
    {
        var left = new DocumentLocation("a.xml", 1, 1, 5L);
        var right = new DocumentLocation("a.xml", 1, 1, 6L);

        await Assert.That(left.Equals(right)).IsFalse();
        await Assert.That(left == right).IsFalse();
        await Assert.That(left != right).IsTrue();
    }

    [Test]
    public async Task Equals_SameOffsets_AreEqualWithSameHash()
    {
        var left = new DocumentLocation("a.xml", 1, 1, 5L);
        var right = new DocumentLocation("a.xml", 1, 1, 5L);

        await Assert.That(left).IsEqualTo(right);
        await Assert.That(left.GetHashCode()).IsEqualTo(right.GetHashCode());
    }

    [Test]
    public async Task Equals_ThreeArgumentAndUnknownOffset_AreEqual()
    {
        await Assert.That(new DocumentLocation("a.xml", 1, 1)).IsEqualTo(new DocumentLocation("a.xml", 1, 1, -1L));
    }

    [Test]
    public async Task GetHashCode_DifferentOffsets_Differ()
    {
        var left = new DocumentLocation("a.xml", 1, 1, 5L);
        var right = new DocumentLocation("a.xml", 1, 1, 6L);

        await Assert.That(left.GetHashCode()).IsNotEqualTo(right.GetHashCode());
    }

    [Test]
    public async Task ToString_WithOffset_IsUnchanged()
    {
        await Assert.That(new DocumentLocation("a.xml", 2, 3, 99L).ToString()).IsEqualTo("a.xml(2,3)");
    }

    [Test]
    public async Task Offset_AfterMultiByteCharactersAndLineBreaks_CountsUtf16CodeUnits()
    {
        // "<a>\n" is 4 units, "\u00e9" 1 unit, "\U0001F600" 2 units, so the second line starts after 4 units
        // and the element after the surrogate pair sits at offset 4 + 1 + 2 + 1 (line break) = 8.
        var text = "<a>\n\u00e9\U0001F600\n<b/>";
        var offset = text.IndexOf("<b/>", StringComparison.Ordinal);

        var location = new DocumentLocation("a.xml", 3, 1, offset);

        await Assert.That(location.Offset).IsEqualTo(8L);
    }
}
