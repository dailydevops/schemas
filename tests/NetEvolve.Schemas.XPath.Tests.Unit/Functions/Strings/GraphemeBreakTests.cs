namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Strings;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Functions.Strings;

/// <summary>
/// The grapheme cluster rules of Unicode Standard Annex 29 against <c>GraphemeBreakTest.txt</c> of the pinned Unicode Character Database,
/// and the table of the HTML5 character references that <c>fn:char</c> reads.
/// </summary>
public class GraphemeBreakTests
{
    [Test]
    public async Task ClusterLength_MatchesEveryLineOfGraphemeBreakTest(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var ucd = await StringsUcd.GetAsync(cancellationToken);
        var lines = await ucd.ReadLinesAsync("auxiliary/GraphemeBreakTest.txt", cancellationToken);
        var failures = new List<string>();
        var count = 0;
        foreach (var raw in lines)
        {
            var hash = raw.IndexOf('#', StringComparison.Ordinal);
            var line = (hash < 0 ? raw : raw.Substring(0, hash)).Trim();
            if (line.Length == 0)
            {
                continue;
            }

            var (text, expected) = Parse(line);
            var actual = new List<string>();
            for (var at = 0; at < text.Length; )
            {
                var length = GraphemeBreak.ClusterLength(text.AsSpan(at));
                actual.Add(text.Substring(at, length));
                at += length;
            }

            count++;
            if (!actual.SequenceEqual(expected))
            {
                failures.Add(line);
            }
        }

        await Assert.That(count).IsGreaterThan(800);
        await Assert.That(string.Join('\n', failures.Take(8))).IsEqualTo(string.Empty);
    }

    [Test]
    public async Task Table_IsSortedByTheOrdinalOrderOfTheName(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var names = Html5CharacterReferences.Names;
        for (var i = 1; i < names.Length; i++)
        {
            await Assert.That(string.CompareOrdinal(names[i - 1], names[i])).IsLessThan(0);
        }

        await Assert.That(names.Length).IsEqualTo(Html5CharacterReferences.Values.Length);
        await Assert.That(names.Length).IsEqualTo(2125);
    }

    // "÷ 0061 × 0308 ÷ 0062 ÷": a division sign breaks, a multiplication sign does not.
    private static (string Text, List<string> Clusters) Parse(string line)
    {
        var text = new StringBuilder();
        var clusters = new List<string>();
        var current = new StringBuilder();
        foreach (var token in line.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            switch (token)
            {
                case "\u00F7":
                    if (current.Length > 0)
                    {
                        clusters.Add(current.ToString());
                        _ = current.Clear();
                    }

                    break;
                case "\u00D7":
                    break;
                default:
                    var character = char.ConvertFromUtf32(
                        int.Parse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
                    );
                    _ = text.Append(character);
                    _ = current.Append(character);
                    break;
            }
        }

        return (text.ToString(), clusters);
    }
}
