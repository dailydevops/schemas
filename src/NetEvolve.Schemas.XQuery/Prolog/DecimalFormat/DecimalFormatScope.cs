namespace NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

using System;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Context;

/// <summary>
/// Puts the decimal formats of a module into the host slot of an evaluation and restores the slot afterwards. A provider that the host set
/// stays reachable: it answers the names the module does not declare.
/// </summary>
internal readonly struct DecimalFormatScope : IDisposable
{
    private readonly XPathEvaluationContext? _context;
    private readonly IXPathDecimalFormatProvider? _previous;

    private DecimalFormatScope(XPathEvaluationContext context, IXPathDecimalFormatProvider? previous)
    {
        _context = context;
        _previous = previous;
    }

    /// <summary>
    /// Makes the formats of a module the active ones; the returned scope puts the previous provider back when it is disposed. A module without formats
    /// gets the provider the host set, never the formats of the module that called it.
    /// </summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="table">The formats of the module, <see langword="null"/> for a module that declares none.</param>
    /// <returns>The scope; it changes nothing when the formats of the module are active already.</returns>
    public static DecimalFormatScope Enter(XPathEvaluationContext context, DecimalFormatTable? table)
    {
        var current = context.Host.DecimalFormats;
        var active = current as DecimalFormatTable;
        if (ReferenceEquals(active?.Origin, table))
        {
            return default;
        }

        var host = active is null ? current : active.Fallback;
        context.Host.DecimalFormats = table is null ? host : table.WithFallback(host);
        return new DecimalFormatScope(context, current);
    }

    /// <inheritdoc/>
    public void Dispose() => _context?.Host.DecimalFormats = _previous;
}
