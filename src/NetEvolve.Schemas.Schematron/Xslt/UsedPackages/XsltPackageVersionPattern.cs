namespace NetEvolve.Schemas.Schematron.Xslt.UsedPackages;

using System;

/// <summary>
/// The <c>package-version</c> of <c>xsl:use-package</c> (XSLT 3.0 section 3.5.1) over numeric versions: an exact version (<c>1.2</c>),
/// a prefix (<c>1.*</c>, or <c>*</c> for every version), a lower bound (<c>1.2+</c>, every version from 1.2 onwards, including 2.0),
/// and the ranges <c>1.2 to 1.5</c>, <c>1.2 to 1.5.*</c> and <c>to 1.5</c>, whose upper end is the highest version that matches the
/// version or prefix written after <c>to</c>. A comma-separated list matches when any of its patterns does. A version or bound may carry a name
/// part such as <c>1.2-beta</c>, which sorts before <c>1.2</c>; a <c>.*</c> prefix may not.
/// </summary>
internal sealed class XsltPackageVersionPattern
{
    private enum Form
    {
        Exact,
        Prefix,
        From,
        Range,
    }

    private readonly int[] _parts;
    private readonly Form _form;
    private readonly XsltPackageVersionPattern[]? _alternatives;
    private readonly XsltPackageVersion _version;
    private readonly XsltPackageVersion? _lower;
    private readonly bool _upperPrefix;

    // A prefix: the leading numeric parts that a version must have.
    private XsltPackageVersionPattern(int[] parts)
    {
        _parts = parts;
        _form = Form.Prefix;
    }

    private XsltPackageVersionPattern(XsltPackageVersion version, Form form)
    {
        _parts = [];
        _version = version;
        _form = form;
    }

    private XsltPackageVersionPattern(XsltPackageVersion? lower, XsltPackageVersion upper, bool upperPrefix)
    {
        _parts = upperPrefix ? upper.Parts.ToArray() : [];
        _version = upper;
        _form = Form.Range;
        _lower = lower;
        _upperPrefix = upperPrefix;
    }

    private XsltPackageVersionPattern(XsltPackageVersionPattern[] alternatives)
    {
        _parts = [];
        _alternatives = alternatives;
    }

    /// <summary>Reads a pattern.</summary>
    /// <param name="text">The attribute value.</param>
    /// <param name="pattern">The pattern when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the text has one of the supported forms.</returns>
    internal static bool TryParse(string text, out XsltPackageVersionPattern pattern)
    {
        ArgumentNullException.ThrowIfNull(text);

        pattern = null!;
        var items = text.Split(',');
        if (items.Length > 1)
        {
            var alternatives = new XsltPackageVersionPattern[items.Length];
            for (var i = 0; i < items.Length; i++)
            {
                if (!TryParse(items[i], out alternatives[i]))
                {
                    return false;
                }
            }

            pattern = new XsltPackageVersionPattern(alternatives);
            return true;
        }

        text = text.Trim();
        if (string.Equals(text, "*", StringComparison.Ordinal))
        {
            pattern = new XsltPackageVersionPattern(Array.Empty<int>());
            return true;
        }

        if (TryParseRange(text, out pattern))
        {
            return true;
        }

        var form = Form.Exact;
        if (text.EndsWith(".*", StringComparison.Ordinal))
        {
            // The prefix of ".*" is numeric: it adds nothing after a name part.
            if (!XsltPackageVersion.TryParseParts(text.Substring(0, text.Length - 2), 8, out var prefix))
            {
                return false;
            }

            pattern = new XsltPackageVersionPattern(prefix);
            return true;
        }

        if (text.Length > 0 && text[text.Length - 1] == '+')
        {
            form = Form.From;
            text = text.Substring(0, text.Length - 1);
        }

        if (!XsltPackageVersion.TryParse(text, out var version))
        {
            return false;
        }

        pattern = new XsltPackageVersionPattern(version, form);
        return true;
    }

    // "to 1.5", "1.2 to 1.5" and "1.2 to 1.5.*": the keyword is separated from its operands by whitespace.
    private static bool TryParseRange(string text, out XsltPackageVersionPattern pattern)
    {
        pattern = null!;
        string? lowerText = null;
        string upperText;
        if (text.StartsWith("to", StringComparison.Ordinal) && text.Length > 2 && char.IsWhiteSpace(text[2]))
        {
            upperText = text.Substring(3);
        }
        else
        {
            var words = text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries);
            if (words.Length != 3 || !string.Equals(words[1], "to", StringComparison.Ordinal))
            {
                return false;
            }

            lowerText = words[0];
            upperText = words[2];
        }

        upperText = upperText.Trim();
        var upperPrefix = upperText.EndsWith(".*", StringComparison.Ordinal);
        if (upperPrefix)
        {
            upperText = upperText.Substring(0, upperText.Length - 2);
        }

        XsltPackageVersion? lower = null;
        if (lowerText is not null)
        {
            if (!XsltPackageVersion.TryParse(lowerText, out var bound))
            {
                return false;
            }

            lower = bound;
        }

        var parsed = upperPrefix
            ? XsltPackageVersion.TryParseParts(upperText, 8, out var upperParts)
                ? (true, XsltPackageVersion.FromParts(upperParts))
                : (false, default)
            : (XsltPackageVersion.TryParse(upperText, out var exact), exact);
        if (!parsed.Item1)
        {
            return false;
        }

        var upper = parsed.Item2;

        pattern = new XsltPackageVersionPattern(lower, upper, upperPrefix);
        return true;
    }

    /// <summary>Tells whether a version matches the pattern.</summary>
    /// <param name="version">The version.</param>
    /// <returns><see langword="true"/> when it matches.</returns>
    internal bool IsMatch(XsltPackageVersion version)
    {
        if (_alternatives is not null)
        {
            foreach (var alternative in _alternatives)
            {
                if (alternative.IsMatch(version))
                {
                    return true;
                }
            }

            return false;
        }

        if (_form == Form.From)
        {
            return version.CompareTo(_version) >= 0;
        }

        if (_form == Form.Range)
        {
            return (_lower is not { } lower || version.CompareTo(lower) >= 0) && IsAtMostUpper(version);
        }

        if (_form == Form.Exact)
        {
            return version.CompareTo(_version) == 0;
        }

        var actual = version.Parts;
        for (var i = 0; i < _parts.Length; i++)
        {
            if ((i < actual.Length ? actual[i] : 0) != _parts[i])
            {
                return false;
            }
        }

        return true;
    }

    // "to 4.0" is at most 4.0; "to 3.3.*" is at most the highest 3.3.x, so only the leading portions of the version count.
    private bool IsAtMostUpper(XsltPackageVersion version)
    {
        if (!_upperPrefix)
        {
            return version.CompareTo(_version) <= 0;
        }

        var actual = version.Parts;
        for (var i = 0; i < _parts.Length; i++)
        {
            var part = i < actual.Length ? actual[i] : 0;
            if (part != _parts[i])
            {
                return part < _parts[i];
            }
        }

        return true;
    }
}
