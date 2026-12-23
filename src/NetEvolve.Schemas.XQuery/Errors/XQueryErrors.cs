namespace NetEvolve.Schemas.XQuery.Errors;

using System;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>Creates the diagnostics and exceptions of the XQuery codes, in the shape the XPath package reports its own.</summary>
internal static class XQueryErrors
{
    /// <summary>Creates a diagnostic for a catalogued code; the kind follows from the family of the code.</summary>
    /// <param name="code">The code, which must be in <see cref="XQueryErrorCatalog"/>.</param>
    /// <param name="message">The message.</param>
    /// <param name="offset">The offset in the query text, or -1 when it has none.</param>
    /// <param name="length">The number of characters.</param>
    /// <returns>The diagnostic.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> or <paramref name="message"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="code"/> is not in the catalog.</exception>
    public static XPathDiagnostic CreateDiagnostic(string code, string message, int offset, int length)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(message);

        // A code outside the catalog is a defect of the caller: it is rejected as an argument without a value (the guards of the repository are the only way to throw it).
        ArgumentException.ThrowIfNullOrEmpty(IsCatalogued(code) ? code : null, nameof(code));

        var kind = code[1] switch
        {
            'Q' when code[2] == 'D' => XPathErrorKind.Dynamic,
            'Q' when code[2] == 'T' => XPathErrorKind.Type,
            _ => XPathErrorKind.Static,
        };
        return new XPathDiagnostic(new XPathErrorCode(code), kind, message, offset, length);
    }

    /// <summary>Creates the exception that carries <see cref="CreateDiagnostic"/>.</summary>
    /// <param name="code">The code, which must be in <see cref="XQueryErrorCatalog"/>.</param>
    /// <param name="message">The message.</param>
    /// <param name="offset">The offset in the query text, or -1 when it has none.</param>
    /// <param name="length">The number of characters.</param>
    /// <returns>The exception.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="code"/> or <paramref name="message"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="code"/> is not in the catalog.</exception>
    public static XPathException CreateException(string code, string message, int offset, int length) =>
        new(CreateDiagnostic(code, message, offset, length));

    private static bool IsCatalogued(string code)
    {
        foreach (var entry in XQueryErrorCatalog.All)
        {
            if (string.Equals(entry.Code, code, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
