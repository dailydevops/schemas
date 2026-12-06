namespace NetEvolve.Schemas.XPath.Api;

using System;

/// <summary>The declared static result type of a <see cref="XPathHostFunction"/>: an item type and an occurrence.</summary>
public readonly record struct XPathHostResultType
{
    /// <summary>Initializes a new instance of the <see cref="XPathHostResultType"/> struct.</summary>
    /// <param name="itemType">The item type.</param>
    /// <param name="occurrence">The occurrence indicator.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="itemType"/> or <paramref name="occurrence"/> is not a defined value.</exception>
    public XPathHostResultType(
        XPathHostItemType itemType,
        XPathHostOccurrence occurrence = XPathHostOccurrence.ExactlyOne
    )
    {
        ArgumentOutOfRangeException.ThrowIfLessThan((int)itemType, (int)XPathHostItemType.Item);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)itemType, (int)XPathHostItemType.DayTimeDuration);
        ArgumentOutOfRangeException.ThrowIfLessThan((int)occurrence, (int)XPathHostOccurrence.ExactlyOne);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)occurrence, (int)XPathHostOccurrence.OneOrMore);

        ItemType = itemType;
        Occurrence = occurrence;
    }

    /// <summary>Gets the item type.</summary>
    public XPathHostItemType ItemType { get; }

    /// <summary>Gets the occurrence indicator.</summary>
    public XPathHostOccurrence Occurrence { get; }
}
