namespace NetEvolve.Schemas.XPath.Functions.Uris;

using System;
using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas.XPath.Errors;

/// <summary>
/// The transformations of <c>fn:parse-uri</c> (Functions and Operators 4.0, qt4cg/qtspecs commit f0c99407a0db5b0f23fe892f2c6a66602aaece49), applied
/// in the order of the draft: backslashes, fragment and query, scheme, the file and drive-letter rules, the hierarchical test, authority, path, and the
/// derived fields.
/// </summary>
/// <remarks>
/// Limitations and decisions: the option <c>unc-path</c> makes a string without a scheme or drive letter the scheme <see langword="file"/>, as the numbered step of the draft says; the query, the fragment, and an authority of zero length are the empty sequence; a port that is no
/// decimal number is the empty sequence; the draft's regular expressions are written out as code, and a line terminator in the value is an ordinary character.
/// </remarks>
internal static class UriParser
{
    /// <summary>Parses a string.</summary>
    /// <param name="value">The string.</param>
    /// <param name="allowDeprecated">The option <c>allow-deprecated-features</c>: keep a userinfo that has a password.</param>
    /// <param name="omitDefaultPorts">The option <c>omit-default-ports</c>.</param>
    /// <param name="uncPath">The option <c>unc-path</c>.</param>
    /// <returns>The fields.</returns>
    /// <exception cref="XPathException">The authority holds an open square bracket without a closing one (FOUR0001).</exception>
    internal static UriStructure Parse(string value, bool allowDeprecated, bool omitDefaultPorts, bool uncPath)
    {
        ArgumentNullException.ThrowIfNull(value);

        var result = new UriStructure { Uri = value };
        var text = value.Replace('\\', '/');

        var hash = UriText.IndexOf(text, '#');
        if (hash >= 0)
        {
            var fragment = text.Substring(hash + 1);
            text = text.Substring(0, hash);
            result.Fragment = fragment.Length == 0 ? null : UriText.Decode(fragment);
        }

        var mark = UriText.IndexOf(text, '?');
        if (mark >= 0)
        {
            var query = text.Substring(mark + 1);
            text = text.Substring(0, mark);
            result.Query = query.Length == 0 ? null : query;
        }

        var scheme = SplitScheme(ref text);
        result.Absolute = scheme is not null && result.Fragment is null ? true : null;

        if (scheme is null || IsFile(scheme))
        {
            var slashes = LeadingSlashes(text);
            if (slashes < text.Length - 1 && IsLetter(text[slashes]) && text[slashes + 1] is ':' or '|')
            {
                scheme = "file";
                text = UriText.Prefix("/" + text[slashes] + ":", text, slashes + 2);
            }
            else if (uncPath)
            {
                scheme = "file";
            }
        }

        result.Scheme = scheme;
        result.Hierarchical = IsHierarchical(scheme, text);
        if (result.Hierarchical == false)
        {
            result.Absolute = null;
        }

        string? filepath = null;
        if (scheme is not null && IsFile(scheme))
        {
            filepath = ReadFilePath(ref text, uncPath);
        }
        else if (result.Hierarchical == true)
        {
            result.Authority = SplitAuthority(ref text);
        }

        ReadAuthority(result, allowDeprecated);
        if (result.Port is not null && scheme is not null && omitDefaultPorts)
        {
            if (
                long.TryParse(result.Port, NumberStyles.None, CultureInfo.InvariantCulture, out var port)
                && UriSchemes.IsDefaultPort(scheme, port)
            )
            {
                result.Port = null;
            }
        }

        if (text.Length > 0)
        {
            result.Path = text;
            filepath ??= scheme is null ? text : null;
        }

        result.Filepath = filepath is null || filepath.Length == 0 ? null : UriText.Decode(filepath);
        result.PathSegments = SplitPath(text);
        if (result.Query is not null)
        {
            result.QueryParameters = ReadQueryParameters(result.Query);
        }

        return result;
    }

    private static string? SplitScheme(ref string text)
    {
        var colon = UriText.IndexOf(text, ':');
        if (colon < 2 || !IsLetter(text[0]))
        {
            return null;
        }

        for (var i = 1; i < colon; i++)
        {
            var c = text[i];
            if (!(IsLetter(c) || (c >= '0' && c <= '9') || c is '+' or '-' or '.'))
            {
                return null;
            }
        }

        var scheme = text.Substring(0, colon);
        text = text.Substring(colon + 1);
        return scheme;
    }

    private static bool? IsHierarchical(string? scheme, string text)
    {
        if (scheme is not null)
        {
            if (UriSchemes.IsHierarchical(scheme))
            {
                return true;
            }

            if (UriSchemes.IsNonHierarchical(scheme))
            {
                return false;
            }
        }

        return text.Length == 0 ? null : text[0] == '/';
    }

    // Sets the string to the path of a file URI and returns the file path (before decoding).
    private static string ReadFilePath(ref string text, bool uncPath)
    {
        var slashes = LeadingSlashes(text);
        if (uncPath && slashes >= 2 && slashes < text.Length)
        {
            text = text.Substring(slashes - 2);
            return text;
        }

        if (
            slashes >= 1
            && slashes + 2 < text.Length
            && IsLetter(text[slashes])
            && text[slashes + 1] == ':'
            && text[slashes + 2] == '/'
        )
        {
            text = UriText.Prefix("/", text, slashes);
            return text.Substring(1);
        }

        if (slashes > 0)
        {
            text = UriText.Prefix("/", text, slashes);
        }

        return text;
    }

    private static string? SplitAuthority(ref string text)
    {
        if (text.Length < 2 || text[0] != '/' || text[1] != '/')
        {
            return null;
        }

        var end = UriText.IndexOf(text, '/', 2);
        string authority;
        if (end < 0)
        {
            // A bare double solidus matches neither expression of the draft, so it stays the string and becomes the path.
            if (text.Length == 2)
            {
                return null;
            }

            authority = text.Substring(2);
            text = string.Empty;
        }
        else
        {
            authority = text.Substring(2, end - 2);
            text = text.Substring(end);
        }

        return authority.Length == 0 ? null : authority;
    }

    private static void ReadAuthority(UriStructure result, bool allowDeprecated)
    {
        var authority = result.Authority;
        if (authority is null)
        {
            return;
        }

        var at = UriText.IndexOf(authority, '@');
        if (at >= 0)
        {
            var userinfo = authority.Substring(0, at);
            var colon = UriText.IndexOf(userinfo, ':');
            var hasPassword = colon >= 0 && colon < userinfo.Length - 1;
            result.Userinfo = hasPassword && !allowDeprecated ? null : userinfo;
        }

        // The host is read twice: once behind the userinfo, once from the whole authority, as the optional group of the draft's expressions does.
        var withUserinfo = at >= 0 ? authority.Substring(at + 1) : null;
        if (TryReadBracketHost(withUserinfo, result) || TryReadBracketHost(authority, result))
        {
            return;
        }

        if (StartsWithBracket(withUserinfo) || StartsWithBracket(authority))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOUR0001);
        }

        _ = TryReadName(withUserinfo, result) || TryReadName(authority, result);
    }

    private static bool StartsWithBracket(string? text) => text is { Length: > 0 } && text[0] == '[';

    private static bool TryReadBracketHost(string? candidate, UriStructure result)
    {
        if (candidate is null || !StartsWithBracket(candidate))
        {
            return false;
        }

        var text = candidate;
        var close = UriText.IndexOf(text, ']');
        if (close < 0)
        {
            return false;
        }

        var rest = text.Substring(close + 1);
        if (rest.Length > 0 && (rest[0] != ':' || UriText.IndexOf(rest, ':', 1) >= 0))
        {
            return false;
        }

        result.Host = text.Substring(0, close + 1);
        result.Port = rest.Length > 1 ? Digits(rest.Substring(1)) : null;
        return true;
    }

    private static bool TryReadName(string? candidate, UriStructure result)
    {
        if (candidate is null || candidate.Length == 0)
        {
            return false;
        }

        var text = candidate;
        var colon = UriText.IndexOf(text, ':');
        if (colon == 0 || (colon > 0 && UriText.IndexOf(text, ':', colon + 1) >= 0))
        {
            return false;
        }

        result.Host = colon < 0 ? text : text.Substring(0, colon);
        result.Port = colon < 0 ? null : Digits(text.Substring(colon + 1));
        return true;
    }

    private static string? Digits(string text)
    {
        if (text.Length == 0)
        {
            return null;
        }

        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] is < '0' or > '9')
            {
                return null;
            }
        }

        return text;
    }

    private static string[] SplitPath(string path)
    {
        if (path.Length == 0)
        {
            return [];
        }

        var segments = path.Split('/');
        for (var i = 0; i < segments.Length; i++)
        {
            segments[i] = UriText.Decode(segments[i]);
        }

        return segments;
    }

    private static List<KeyValuePair<string, List<string>>> ReadQueryParameters(string query)
    {
        var parameters = new List<KeyValuePair<string, List<string>>>();
        var index = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        var tokens = query.Split('&');
        for (var i = 0; i < tokens.Length; i++)
        {
            var token = tokens[i];
            var equals = UriText.IndexOf(token, '=');
            var key = equals < 0 ? string.Empty : FormDecode(token.Substring(0, equals));
            var parameterValue = FormDecode(equals < 0 ? token : token.Substring(equals + 1));
            if (!index.TryGetValue(key, out var values))
            {
                values = [];
                index.Add(key, values);
                parameters.Add(new KeyValuePair<string, List<string>>(key, values));
            }

            values.Add(parameterValue);
        }

        return parameters;
    }

    private static string FormDecode(string text) => UriText.Decode(text.Replace('+', ' '));

    private static int LeadingSlashes(string text)
    {
        var count = 0;
        while (count < text.Length && text[count] == '/')
        {
            count++;
        }

        return count;
    }

    private static bool IsFile(string scheme) => string.Equals(scheme, "file", StringComparison.OrdinalIgnoreCase);

    private static bool IsLetter(char c) => (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z');
}
