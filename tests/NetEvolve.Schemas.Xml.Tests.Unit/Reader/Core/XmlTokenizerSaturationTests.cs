namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System;
using NetEvolve.Schemas.Xml.Reader.Core;

public class XmlTokenizerSaturationTests
{
    [Test]
    public async Task Advance_ColumnAndLineNearIntMaxValue_Saturate()
    {
        var line = int.MaxValue - 2;
        var column = int.MaxValue - 2;
        var offset = 0L;
        var afterCr = false;

        XmlTokenizer.Advance("abcdef\n\n\n\n".AsSpan(), ref line, ref column, ref offset, ref afterCr, false);

        await Assert.That(line + 1).IsEqualTo(int.MaxValue);
        await Assert.That(column).IsEqualTo(0);
        await Assert.That(offset).IsEqualTo(10L);

        column = int.MaxValue - 2;
        XmlTokenizer.Advance("abcdef".AsSpan(), ref line, ref column, ref offset, ref afterCr, false);

        await Assert.That(column + 1).IsEqualTo(int.MaxValue);
    }
}
