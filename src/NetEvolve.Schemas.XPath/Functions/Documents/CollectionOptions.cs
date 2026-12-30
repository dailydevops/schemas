namespace NetEvolve.Schemas.XPath.Functions.Documents;

using System;
using NetEvolve.Schemas.Xml.Regex.Contracts;
using NetEvolve.Schemas.Xml.Regex.Operations;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Regex;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The options of <c>fn:collection</c> and <c>fn:uri-collection</c> (XPath 4.0 Functions and Operators): read from the option map, with the
/// types checked, and applied by the engine.
/// </summary>
/// <remarks>
/// <para>
/// Errors: XPTY0004 for a key that the function does not know, for a key that is no string or <c>xs:QName</c>, and for a value of the wrong type;
/// FORX0001 and FORX0002 for flags and a pattern of <c>match</c> that are invalid. A key that is an <c>xs:QName</c> in a namespace is ignored.
/// </para>
/// <para>
/// The engine applies <c>match</c> and <c>match-flags</c> to the member URIs before anything is loaded, <c>ignore-errors</c> to the member
/// loads, and <c>xml-options</c> (the options of <c>fn:doc</c>) to every member load. <c>stable</c>, <c>form</c>, <c>recursive</c>,
/// <c>file-extensions</c>, <c>json-options</c>, <c>text-options</c>, <c>html-options</c>, and <c>csv-options</c> are validated and otherwise
/// ignored, as the specification leaves them to the implementation: the members of a collection are XML documents, and no resolver is told
/// the form or the recursion.
/// </para>
/// </remarks>
internal sealed class CollectionOptions
{
    private CollectionOptions(RegexOperations? match, bool ignoreErrors, XPathDocumentLoadOptions loadOptions)
    {
        Match = match;
        IgnoreErrors = ignoreErrors;
        LoadOptions = loadOptions;
    }

    /// <summary>Gets the options of a call without an option map.</summary>
    internal static CollectionOptions Default { get; } = new(null, false, XPathDocumentLoadOptions.Default);

    /// <summary>Gets the compiled <c>match</c> pattern, <see langword="null"/> when members are not filtered.</summary>
    internal RegexOperations? Match { get; }

    /// <summary>Gets a value indicating whether a member that cannot be loaded is skipped.</summary>
    internal bool IgnoreErrors { get; }

    /// <summary>Gets the options of the load of every member, read from <c>xml-options</c>.</summary>
    internal XPathDocumentLoadOptions LoadOptions { get; }

    /// <summary>Reads the option argument of a call.</summary>
    /// <param name="argument">The argument matched against <c>map(*)?</c>.</param>
    /// <param name="forUris"><see langword="true"/> for <c>fn:uri-collection</c>, which has no <c>ignore-errors</c>, <c>file-extensions</c>, or per-format options.</param>
    /// <returns>The options.</returns>
    /// <exception cref="XPathException">An option is invalid (XPTY0004, FORX0001, FORX0002).</exception>
    internal static CollectionOptions Read(in XdmSequence argument, bool forUris)
    {
        if (argument.IsEmpty)
        {
            return Default;
        }

        if (!XdmMap.TryRead(argument, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        string? pattern = null;
        var flags = string.Empty;
        var ignoreErrors = false;
        var loadOptions = XPathDocumentLoadOptions.Default;
        var entries = map!.Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            var key = entries[i].Key;
            var value = entries[i].Value;
            if (key.TryGetQName(out var qname))
            {
                if (string.IsNullOrEmpty(qname!.Name.NamespaceName))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                continue;
            }

            if (!key.TryGetString(out var name))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            switch (name)
            {
                case "stable":
                case "recursive":
                    _ = Flag(value);
                    break;
                case "form":
                    _ = OptionalText(value);
                    break;
                case "match":
                    pattern = OptionalText(value);
                    break;
                case "match-flags":
                    flags = OptionalText(value) ?? throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                    break;
                case "ignore-errors" when !forUris:
                    ignoreErrors = Flag(value);
                    break;
                case "file-extensions" when !forUris:
                    FileExtensions(value);
                    break;
                case "xml-options" when !forUris:
                    loadOptions = DocumentLoadOptionReader.Read(OptionMap(value), DocumentOptionsOf.Doc, out _);
                    break;
                case "json-options" or "text-options" or "html-options" or "csv-options" when !forUris:
                    _ = OptionMap(value);
                    break;
                default:
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        // The pattern is compiled once per call, so an invalid one is raised before any member is looked at.
        var match = pattern is null ? null : PatternCache.Shared.Get(pattern, flags);
        return new CollectionOptions(match, ignoreErrors, loadOptions);
    }

    /// <summary>Tells whether a member URI passes the <c>match</c> option.</summary>
    /// <param name="uri">The absolute URI of the member.</param>
    /// <returns><see langword="true"/> when there is no pattern or the URI matches it.</returns>
    /// <exception cref="XPathException">The match reached the step ceiling of the regex engine.</exception>
    internal bool Accepts(string uri)
    {
        if (Match is null)
        {
            return true;
        }

        var result = Match.IsMatch(uri.AsSpan());
        if (result == RegexMatchResult.Aborted)
        {
            throw RegexErrors.StepCeiling();
        }

        return result == RegexMatchResult.Match;
    }

    private static bool Flag(in XdmSequence value)
    {
        if (value.Count == 1 && value[0].TryGetBoolean(out var flag))
        {
            return flag;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static string? OptionalText(in XdmSequence value)
    {
        if (value.IsEmpty)
        {
            return null;
        }

        if (value.Count == 1 && value[0].TryGetString(out var text))
        {
            return text;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    private static XdmMap OptionMap(in XdmSequence value)
    {
        if (XdmMap.TryRead(value, out var map))
        {
            return map!;
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // map(xs:string, xs:string): every key and every value is one string.
    private static void FileExtensions(in XdmSequence value)
    {
        var entries = OptionMap(value).Entries();
        for (var i = 0; i < entries.Length; i++)
        {
            var entry = entries[i].Value;
            if (!entries[i].Key.TryGetString(out _) || entry.Count != 1 || !entry[0].TryGetString(out _))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }
    }
}
