namespace NetEvolve.Schemas.XQuery.Prolog.Output;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Prolog.Setters;

/// <summary>
/// The static checks of the output declarations (<c>declare option output:*</c>, XQuery 3.0, "Serialization"): they are not allowed in a library
/// module (XQST0108), name a serialization parameter that a prolog may set (XQST0109), and set a parameter once (XQST0110). The engine does not
/// serialize, so a declaration that passes has no further effect.
/// </summary>
internal sealed class OutputDeclarationCheck
{
    /// <summary>The namespace of the serialization parameters.</summary>
    public const string Namespace = "http://www.w3.org/2010/xslt-xquery-serialization";

    // The parameters of Serialization 3.0 that a prolog may set (use-character-maps is not among them), plus the parameter document of XQuery 3.0.
    private static readonly HashSet<string> Parameters30 = new(StringComparer.Ordinal)
    {
        "byte-order-mark",
        "cdata-section-elements",
        "doctype-public",
        "doctype-system",
        "encoding",
        "escape-uri-attributes",
        "html-version",
        "include-content-type",
        "indent",
        "media-type",
        "method",
        "normalization-form",
        "omit-xml-declaration",
        "parameter-document",
        "standalone",
        "suppress-indentation",
        "undeclare-prefixes",
        "version",
    };

    // Serialization 3.1 adds these; a later language level than XQuery 3.0 accepts them.
    private static readonly HashSet<string> Parameters31 = new(StringComparer.Ordinal)
    {
        "allow-duplicate-names",
        "item-separator",
        "json-node-output-method",
    };

    private readonly bool _isLibrary;
    private readonly XQueryVersion _level;
    private readonly HashSet<string> _declared = new(StringComparer.Ordinal);

    /// <summary>Initializes a new instance of the <see cref="OutputDeclarationCheck"/> class.</summary>
    /// <param name="isLibrary"><see langword="true"/> when the prolog belongs to a library module.</param>
    /// <param name="level">The language level, which decides the parameters that are known.</param>
    public OutputDeclarationCheck(bool isLibrary, XQueryVersion level)
    {
        _isLibrary = isLibrary;
        _level = level;
    }

    /// <summary>Checks an option whose name is in the serialization namespace.</summary>
    /// <param name="option">The option declaration.</param>
    /// <exception cref="XPathException">The declaration is not valid (XQST0108, XQST0109, XQST0110).</exception>
    public void Check(OptionDeclaration option)
    {
        if (_isLibrary)
        {
            throw Failure("XQST0108", "An output declaration is not allowed in a library module.", option);
        }

        if (
            !Parameters30.Contains(option.LocalName)
            && !(_level > XQueryVersion.V30 && Parameters31.Contains(option.LocalName))
        )
        {
            throw Failure(
                "XQST0109",
                $"'{option.LocalName}' is not a serialization parameter that a prolog may set.",
                option
            );
        }

        if (!_declared.Add(option.LocalName))
        {
            throw Failure("XQST0110", $"The serialization parameter '{option.LocalName}' is declared twice.", option);
        }
    }

    private static XPathException Failure(string code, string message, OptionDeclaration option) =>
        XQueryErrors.CreateException(code, message, option.Location.Offset, option.Location.Length);
}
