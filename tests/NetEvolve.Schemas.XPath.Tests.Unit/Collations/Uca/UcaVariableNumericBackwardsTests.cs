#pragma warning disable CA1054 // Collation URIs are strings of the specification, not System.Uri.
namespace NetEvolve.Schemas.XPath.Tests.Unit.Collations.Uca;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.XPath.Collations.Uca;

/// <summary>
/// <c>alternate</c>, <c>maxVariable</c>, <c>numeric</c>, and <c>backwards</c> of the Unicode collation URI (UTS #10, 4; Functions and
/// Operators 3.1, 5.3.4).
/// </summary>
public class UcaVariableNumericBackwardsTests
{
    private const string Base = "http://www.w3.org/2013/collation/UCA?";

    [Test]
    // Shifted and blanked: a variable element does not count up to the tertiary level.
    [Arguments("alternate=shifted", "de luge", "deluge", 0)]
    [Arguments("alternate=blanked", "de-luge", "deluge", 0)]
    [Arguments("alternate=shifted", "death", "de luge", -1)]
    [Arguments("alternate=non-ignorable", "de luge", "death", -1)]
    // The combining mark after a variable element is dropped with it.
    [Arguments("alternate=shifted", "a-\u0301", "a", 0)]
    // The quaternary level: the variable element sorts before the unshifted one, only when shifted.
    [Arguments("alternate=shifted;strength=quaternary", "de luge", "de-luge", -1)]
    [Arguments("alternate=shifted;strength=quaternary", "de luge", "deluge", -1)]
    [Arguments("alternate=shifted;strength=identical", "de-luge", "deluge", -1)]
    [Arguments("alternate=blanked;strength=quaternary", "de luge", "deluge", 0)]
    [Arguments("alternate=shifted;caseLevel=yes", "a b", "ab", 0)]
    // maxVariable: space, punct (the default), symbol, currency; digits are never variable.
    [Arguments("alternate=blanked;maxVariable=space", "a b", "ab", 0)]
    [Arguments("alternate=blanked;maxVariable=space", "a-b", "ab", -1)]
    [Arguments("alternate=blanked", "a_b", "ab", 0)]
    [Arguments("alternate=blanked", "a+b", "ab", -1)]
    [Arguments("alternate=blanked;maxVariable=symbol", "a+b", "ab", 0)]
    [Arguments("alternate=blanked;maxVariable=symbol", "a$b", "ab", -1)]
    [Arguments("alternate=blanked;maxVariable=currency", "a$b", "ab", 0)]
    [Arguments("alternate=blanked;maxVariable=currency", "a1b", "ab", -1)]
    [Arguments("maxVariable=currency", "a$b", "ab", -1)]
    // numeric: runs of decimal digits compare by their value.
    [Arguments("numeric=no", "item10", "item2", -1)]
    [Arguments("numeric=yes", "item10", "item2", 1)]
    [Arguments("numeric=yes", "item100", "item99", 1)]
    [Arguments("numeric=yes", "007", "7", 0)]
    [Arguments("numeric=yes", "000", "0", 0)]
    [Arguments("numeric=yes", "100", "1", 1)]
    [Arguments("numeric=yes", "a00b", "a0b", 0)]
    [Arguments("numeric=yes;strength=primary", "\u0661\u0660", "10", 0)]
    [Arguments("numeric=yes;strength=primary", "\U0001D7CF\U0001D7CE", "10", 0)]
    [Arguments("numeric=yes", "9", "a", -1)]
    // Superscript digits are not decimal digits, so they stay single characters.
    [Arguments("numeric=yes;strength=primary", "\u00B9\u2070", "2", 1)]
    // backwards: the last accent decides first.
    [Arguments("backwards=no", "cot\u00E9", "c\u00F4te", -1)]
    [Arguments("backwards=yes", "cot\u00E9", "c\u00F4te", 1)]
    [Arguments("backwards=yes", "cote", "cot\u00E9", -1)]
    [Arguments("backwards=yes", "cote", "cote", 0)]
    public async Task Compare_ParameterSet_OrdersTheStrings(
        string parameters,
        string first,
        string second,
        int expected
    )
    {
        var found = UcaCollationFactory.TryCreate(Base + parameters, out var collation);

        await Assert.That(found).IsTrue();
        await Assert.That(Math.Sign(collation!.Compare(first, second))).IsEqualTo(expected);
        await Assert.That(Math.Sign(collation.Compare(second, first))).IsEqualTo(-expected);
        if (expected == 0)
        {
            await Assert.That(collation.GetHashCode(first)).IsEqualTo(collation.GetHashCode(second));
        }
    }
}
