namespace NetEvolve.Schemas.XPath.Tests.Unit.Types.StaticTypes;

using System.Collections.Generic;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Types.StaticTypes;

/// <summary>
/// The occurrence arithmetic of the static types (Formal Semantics, 3.3, <c>quantifier</c> and the occurrence part of the sequence type
/// operations). Each table is a 5 by 5 matrix; a row is the left operand, a column the right operand, in the order
/// <c>Z</c> (empty), <c>?</c>, <c>1</c>, <c>*</c>, <c>+</c>.
/// </summary>
internal sealed class StaticOccurrenceTests
{
    private static readonly StaticOccurrence[] Order =
    [
        StaticOccurrence.Zero,
        StaticOccurrence.ZeroOrOne,
        StaticOccurrence.ExactlyOne,
        StaticOccurrence.ZeroOrMore,
        StaticOccurrence.OneOrMore,
    ];

    private static readonly string[] Symbols = ["Z", "?", "1", "*", "+"];

    // Concatenation: minima and maxima add.
    private static readonly string[] SequenceTable = ["Z?1*+", "?*+*+", "1++++", "**+*+", "+++++"];

    // The product of a for loop: minima and maxima multiply.
    private static readonly string[] ProductTable = ["ZZZZZ", "Z??**", "Z?1*+", "Z****", "Z*+*+"];

    // The least upper bound (a union of sequence types).
    private static readonly string[] UnionTable = ["Z??**", "???**", "??1*+", "*****", "**+*+"];

    // The greatest lower bound; a contradiction is the empty sequence.
    private static readonly string[] IntersectTable = ["ZZZZZ", "Z?1?1", "Z1111", "Z?1*+", "Z11++"];

    // Subtype: true when the row occurrence allows only counts that the column occurrence allows.
    private static readonly string[] SubtypeTable = ["TTFTF", "FTFTF", "FTTTT", "FFFTF", "FFFTT"];

    public static IEnumerable<(StaticOccurrence, StaticOccurrence, StaticOccurrence)> SequenceRows() =>
        Rows(SequenceTable);

    public static IEnumerable<(StaticOccurrence, StaticOccurrence, StaticOccurrence)> ProductRows() =>
        Rows(ProductTable);

    public static IEnumerable<(StaticOccurrence, StaticOccurrence, StaticOccurrence)> UnionRows() => Rows(UnionTable);

    public static IEnumerable<(StaticOccurrence, StaticOccurrence, StaticOccurrence)> IntersectRows() =>
        Rows(IntersectTable);

    public static IEnumerable<(StaticOccurrence, StaticOccurrence, bool)> SubtypeRows()
    {
        for (var row = 0; row < Order.Length; row++)
        {
            for (var column = 0; column < Order.Length; column++)
            {
                yield return (Order[row], Order[column], SubtypeTable[row][column] == 'T');
            }
        }
    }

    private static IEnumerable<(StaticOccurrence, StaticOccurrence, StaticOccurrence)> Rows(string[] table)
    {
        for (var row = 0; row < Order.Length; row++)
        {
            for (var column = 0; column < Order.Length; column++)
            {
                var expected = Order[System.Array.IndexOf(Symbols, table[row][column].ToString())];
                yield return (Order[row], Order[column], expected);
            }
        }
    }

    [Test]
    [MethodDataSource(nameof(SequenceRows))]
    public async Task Sequence_AddsTheCounts(
        StaticOccurrence left,
        StaticOccurrence right,
        StaticOccurrence expected
    ) => await Assert.That(StaticOccurrences.Sequence(left, right)).IsEqualTo(expected);

    [Test]
    [MethodDataSource(nameof(ProductRows))]
    public async Task Product_MultipliesTheCounts(
        StaticOccurrence left,
        StaticOccurrence right,
        StaticOccurrence expected
    ) => await Assert.That(StaticOccurrences.Product(left, right)).IsEqualTo(expected);

    [Test]
    [MethodDataSource(nameof(UnionRows))]
    public async Task Union_IsTheLeastUpperBound(
        StaticOccurrence left,
        StaticOccurrence right,
        StaticOccurrence expected
    ) => await Assert.That(StaticOccurrences.Union(left, right)).IsEqualTo(expected);

    [Test]
    [MethodDataSource(nameof(IntersectRows))]
    public async Task Intersect_IsTheGreatestLowerBound(
        StaticOccurrence left,
        StaticOccurrence right,
        StaticOccurrence expected
    ) => await Assert.That(StaticOccurrences.Intersect(left, right)).IsEqualTo(expected);

    [Test]
    [MethodDataSource(nameof(SubtypeRows))]
    public async Task IsSubtype_RequiresEveryCountOfTheLeftToBeAllowedByTheRight(
        StaticOccurrence left,
        StaticOccurrence right,
        bool expected
    ) => await Assert.That(StaticOccurrences.IsSubtype(left, right)).IsEqualTo(expected);

    [Test]
    [Arguments(StaticOccurrence.Zero, true)]
    [Arguments(StaticOccurrence.ZeroOrOne, true)]
    [Arguments(StaticOccurrence.ExactlyOne, false)]
    [Arguments(StaticOccurrence.ZeroOrMore, true)]
    [Arguments(StaticOccurrence.OneOrMore, false)]
    public async Task AllowsEmpty_IsTrueWhenZeroItemsAreAllowed(StaticOccurrence occurrence, bool expected) =>
        await Assert.That(StaticOccurrences.AllowsEmpty(occurrence)).IsEqualTo(expected);

    [Test]
    [Arguments(StaticOccurrence.Zero, false)]
    [Arguments(StaticOccurrence.ZeroOrOne, false)]
    [Arguments(StaticOccurrence.ExactlyOne, false)]
    [Arguments(StaticOccurrence.ZeroOrMore, true)]
    [Arguments(StaticOccurrence.OneOrMore, true)]
    public async Task AllowsMany_IsTrueWhenMoreThanOneItemIsAllowed(StaticOccurrence occurrence, bool expected) =>
        await Assert.That(StaticOccurrences.AllowsMany(occurrence)).IsEqualTo(expected);
}
