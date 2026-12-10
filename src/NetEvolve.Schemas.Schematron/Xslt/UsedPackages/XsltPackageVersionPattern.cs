namespace NetEvolve.Schemas.Schematron.Xslt.UsedPackages;

using System;

/// <summary>
/// The <c>package-version</c> of <c>xsl:use-package</c> (XSLT 3.0 section 3.5.1), the forms of the first slice of DEF-13:
/// an exact version (<c>1.2</c>), a prefix with a wildcard (<c>1.*</c>, or <c>*</c> for every version), and a floor on the last
/// part (<c>1.2+</c>, which matches <c>1.2</c> and <c>1.9</c> and not <c>2.0</c>, because the parts before the plus must be equal).
/// A comma-separated list matches when any of its patterns does. A pattern with a name part or a range is not supported.
/// </summary>
internal sealed class XsltPackageVersionPattern
{
    private enum Form
    {
        Exact,
        Prefix,
        Floor,
    }

    private readonly int[] _parts;
    private readonly Form _form;
    private readonly XsltPackageVersionPattern[]? _alternatives;

    private XsltPackageVersionPattern(int[] parts, Form form)
    {
        _parts = parts;
        _form = form;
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
            pattern = new XsltPackageVersionPattern([], Form.Prefix);
            return true;
        }

        var form = Form.Exact;
        if (text.EndsWith(".*", StringComparison.Ordinal))
        {
            form = Form.Prefix;
            text = text.Substring(0, text.Length - 2);
        }
        else if (text.Length > 0 && text[text.Length - 1] == '+')
        {
            form = Form.Floor;
            text = text.Substring(0, text.Length - 1);
        }

        if (!XsltPackageVersion.TryParseParts(text, 8, out var parts))
        {
            return false;
        }

        pattern = new XsltPackageVersionPattern(parts, form);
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

        var actual = version.Parts;
        var fixedParts = _form == Form.Floor ? _parts.Length - 1 : _parts.Length;
        for (var i = 0; i < fixedParts; i++)
        {
            if ((i < actual.Length ? actual[i] : 0) != _parts[i])
            {
                return false;
            }
        }

        return _form switch
        {
            Form.Floor => (fixedParts < actual.Length ? actual[fixedParts] : 0) >= _parts[fixedParts],
            Form.Exact => AllZero(actual, fixedParts),
            _ => true,
        };
    }

    // An exact pattern ends where the version ends: 1.2 equals 1.2.0 and is not 1.2.1.
    private static bool AllZero(ReadOnlySpan<int> parts, int from)
    {
        for (var i = from; i < parts.Length; i++)
        {
            if (parts[i] != 0)
            {
                return false;
            }
        }

        return true;
    }
}
