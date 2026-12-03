namespace NetEvolve.Schemas.XPath.Api;

using System;

/// <summary>The declared type of one parameter of a <see cref="XPathHostFunction"/>: a name, an item type, and an occurrence.</summary>
public readonly record struct XPathHostParameter
{
    /// <summary>Initializes a new instance of the <see cref="XPathHostParameter"/> struct.</summary>
    /// <param name="name">The parameter name, for diagnostics and documentation.</param>
    /// <param name="itemType">The item type.</param>
    /// <param name="occurrence">The occurrence indicator.</param>
    /// <exception cref="ArgumentException"><paramref name="name"/> is <see langword="null"/>, empty, or white space.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="itemType"/> or <paramref name="occurrence"/> is not a defined value.</exception>
    public XPathHostParameter(
        string name,
        XPathHostItemType itemType,
        XPathHostOccurrence occurrence = XPathHostOccurrence.ExactlyOne
    )
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan((int)itemType, (int)XPathHostItemType.Item);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)itemType, (int)XPathHostItemType.DayTimeDuration);
        ArgumentOutOfRangeException.ThrowIfLessThan((int)occurrence, (int)XPathHostOccurrence.ExactlyOne);
        ArgumentOutOfRangeException.ThrowIfGreaterThan((int)occurrence, (int)XPathHostOccurrence.OneOrMore);

        Name = name;
        ItemType = itemType;
        Occurrence = occurrence;
    }

    /// <summary>Gets the parameter name.</summary>
    public string Name { get; }

    /// <summary>Gets the item type.</summary>
    public XPathHostItemType ItemType { get; }

    /// <summary>Gets the occurrence indicator.</summary>
    public XPathHostOccurrence Occurrence { get; }
}
