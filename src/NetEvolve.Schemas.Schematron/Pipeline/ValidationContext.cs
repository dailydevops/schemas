namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;

/// <summary>The state of one validation: the name table that the instance is read into.</summary>
/// <remarks>
/// Deviation from the shared name table of the Xml package: each pooled context owns a private <see cref="SpanInterningNameTable"/>, so
/// concurrent validations never write to one table; the names of the schema are interned in it once, when the context is created.
/// </remarks>
internal sealed class ValidationContext
{
    internal ValidationContext(SpanInterningNameTable names, int limit)
    {
        Names = names;
        Limit = limit;
    }

    private ValidationLimits? _optionsFor;
    private XmlReaderOptions? _options;

    internal SpanInterningNameTable Names { get; }

    /// <summary>Gets the reader options under the limits with the name table of this context; built once per limits reference (#1218).</summary>
    /// <param name="limits">The limits of the validator.</param>
    /// <returns>The options.</returns>
    internal XmlReaderOptions ReaderOptions(ValidationLimits limits)
    {
        ArgumentNullException.ThrowIfNull(limits);

        if (!ReferenceEquals(_optionsFor, limits) || _options is null)
        {
            _options = XmlIssues.Options(limits).WithNameTable(Names);
            _optionsFor = limits;
        }

        return _options;
    }

    internal int Limit { get; }
}
