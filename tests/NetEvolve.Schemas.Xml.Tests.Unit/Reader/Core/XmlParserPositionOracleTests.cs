namespace NetEvolve.Schemas.Xml.Tests.Unit.Reader.Core;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// The position after a completed read matches an independent line break count (CRLF and a lone CR are one break), and the
/// element positions are identical for every chunk size, so a faster position tracker cannot change them (#2455).
/// </summary>
public class XmlParserPositionOracleTests
{
    private static readonly int[] ChunkSizes = [0, 1, 2, 3, 7, 64];

    public static IEnumerable<Func<string>> Documents()
    {
        const string Body =
            "<?xml version=\"1.0\"?>{0}<!-- c{0}c -->{0}<r a=\"1{0}2\" b='x'>{0}  text &amp; more 😀 text{0}"
            + "<![CDATA[a{0}b]]><e x=\"1\"/>{0}<?pi d{0}d?>tail text without any break at all, long enough{0}</r>{0}";
        foreach (var lineBreak in new[] { "\n", "\r\n", "\r" })
        {
            yield return () => string.Format(System.Globalization.CultureInfo.InvariantCulture, Body, lineBreak);
        }

        yield return () => "<a/>";
        yield return () => "\uFEFF<a>\r\n</a>\r";
        yield return () => "<a>x</a>\r\n\r\n\n\r\r";
    }

    [Test]
    [MethodDataSource(nameof(Documents))]
    public async Task Position_after_read_matches_naive_count_for_every_chunk_size(string xml)
    {
        ArgumentNullException.ThrowIfNull(xml);
        var (line, column, offset) = Naive(xml);
        string? positions = null;
        foreach (var size in ChunkSizes)
        {
            var run = ReaderHarness.Run(xml, chunkSize: size);

            _ = await Assert.That(run.Status).IsEqualTo(XmlReadStatus.Completed);
            _ = await Assert.That(run.Position.Line).IsEqualTo(line);
            _ = await Assert.That(run.Position.Column).IsEqualTo(column);
            _ = await Assert.That(run.Position.CharOffset).IsEqualTo(offset);
            positions ??= run.Positions;
            _ = await Assert.That(run.Positions).IsEqualTo(positions);
        }
    }

    // One-based line and column of the end; a leading byte order mark is not counted at all.
    private static (int Line, int Column, long Offset) Naive(string xml)
    {
        var line = 1;
        var column = 1;
        long offset = 0;
        for (var i = 0; i < xml.Length; i++)
        {
            var c = xml[i];
            if (i == 0 && c == (char)0xFEFF)
            {
                continue;
            }

            offset++;
            if (c == '\n' && i > 0 && xml[i - 1] == '\r')
            {
                continue;
            }

            if (c is '\r' or '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }

        return (line, column, offset);
    }
}
