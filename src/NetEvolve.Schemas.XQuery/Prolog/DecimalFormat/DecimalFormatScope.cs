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

    /// <summary>Installs the table; the returned scope puts the previous provider back when it is disposed.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="table">The formats of the module, <see langword="null"/> for none, which changes nothing.</param>
    /// <returns>The scope.</returns>
    public static DecimalFormatScope Enter(XPathEvaluationContext context, DecimalFormatTable? table)
    {
        if (table is null)
        {
            return default;
        }

        var previous = context.Host.DecimalFormats;
        context.Host.DecimalFormats = table.WithFallback(previous);
        return new DecimalFormatScope(context, previous);
    }

    /// <inheritdoc/>
    public void Dispose() => _context?.Host.DecimalFormats = _previous;
}
