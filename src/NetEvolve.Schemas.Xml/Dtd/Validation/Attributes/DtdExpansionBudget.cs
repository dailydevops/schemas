namespace NetEvolve.Schemas.Xml.Dtd.Validation.Attributes;

using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// The work budget of the expansion of the attribute defaults of one document, <see cref="XmlReaderLimits.MaxEntityExpansionCharacters"/>
/// in all, so that many defaults do not each start with a budget of their own.
/// </summary>
internal sealed class DtdExpansionBudget
{
    private long _remaining;

    /// <summary>Initializes a new instance of the <see cref="DtdExpansionBudget"/> class.</summary>
    /// <param name="limits">The reader limits whose expansion budget is shared.</param>
    internal DtdExpansionBudget(XmlReaderLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);

        _remaining = limits.MaxEntityExpansionCharacters;
    }

    /// <summary>Gets a value indicating whether a charge exceeded the budget.</summary>
    internal bool IsExhausted => _remaining < 0;

    /// <summary>Charges characters to the budget.</summary>
    /// <param name="characters">The number of characters.</param>
    /// <returns><see langword="true"/> while the budget still holds.</returns>
    internal bool TryCharge(long characters)
    {
        _remaining -= characters;

        return _remaining >= 0;
    }
}
