namespace NetEvolve.Schemas.Schematron.Xslt.UsedPackages;

using System;
using System.Globalization;
using NetEvolve.Schemas.Schematron.Xslt.Functions;

/// <summary>
/// A package version (XSLT 3.0 section 3.5.1): one to eight dot-separated non-negative integers such as <c>1.2.3</c>, optionally
/// followed by a hyphen and a name part such as <c>1.2-beta</c>. Versions compare portion by portion, a missing integer counting as
/// zero, so <c>1.2</c> equals <c>1.2.0</c>; a name sorts before an integer and before the end of the version, so
/// <c>1.2-beta</c> is lower than <c>1.2</c> and <c>1.2.0</c>, and names compare by code point.
/// </summary>
internal readonly struct XsltPackageVersion : IComparable<XsltPackageVersion>
{
    private const int MaxParts = 8;

    private readonly int[]? _parts;
    private readonly string? _name;

    private XsltPackageVersion(int[] parts, string? name = null)
    {
        _parts = parts;
        _name = name;
    }

    /// <summary>Wraps parts that <see cref="TryParseParts"/> accepted.</summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The version.</returns>
    internal static XsltPackageVersion FromParts(int[] parts) => new(parts);

    /// <summary>Gets the name part, or <see langword="null"/> when the version has none.</summary>
    internal string? Name => _name;

    /// <summary>Gets the numeric parts.</summary>
    internal ReadOnlySpan<int> Parts => _parts;

    /// <summary>Reads a version.</summary>
    /// <param name="text">The text, such as <c>1.2.3</c>.</param>
    /// <param name="version">The version when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the text is a numeric version.</returns>
    internal static bool TryParse(string text, out XsltPackageVersion version)
    {
        ArgumentNullException.ThrowIfNull(text);

        version = default;
        string? name = null;
        var hyphen = text.IndexOf('-', StringComparison.Ordinal);
        if (hyphen >= 0)
        {
            name = text.Substring(hyphen + 1);
            text = text.Substring(0, hyphen);
            if (!(XsltElementReader.TryParseQName(name, out var prefix, out _) && prefix is null))
            {
                return false;
            }
        }

        if (!TryParseParts(text, MaxParts, out var parts))
        {
            return false;
        }

        version = new XsltPackageVersion(parts, name);
        return true;
    }

    /// <summary>Reads the dot-separated numeric parts of a version or of the fixed prefix of a pattern.</summary>
    /// <param name="text">The text.</param>
    /// <param name="max">The most parts that are accepted.</param>
    /// <param name="parts">The parts when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when every part is a non-negative integer.</returns>
    internal static bool TryParseParts(string text, int max, out int[] parts)
    {
        parts = [];
        if (text.Length == 0)
        {
            return false;
        }

        var texts = text.Split('.');
        if (texts.Length > max)
        {
            return false;
        }

        var result = new int[texts.Length];
        for (var i = 0; i < texts.Length; i++)
        {
            if (!TryParsePart(texts[i], out result[i]))
            {
                return false;
            }
        }

        parts = result;
        return true;
    }

    /// <summary>Reads one numeric part: ASCII digits only.</summary>
    /// <param name="text">The text.</param>
    /// <param name="value">The value when the result is <see langword="true"/>.</param>
    /// <returns><see langword="true"/> when the text is a non-negative integer that fits an <see cref="int"/>.</returns>
    internal static bool TryParsePart(string text, out int value)
    {
        value = 0;
        if (text.Length == 0)
        {
            return false;
        }

        foreach (var c in text)
        {
            if (c is < '0' or > '9')
            {
                return false;
            }
        }

        return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    /// <inheritdoc />
    public int CompareTo(XsltPackageVersion other)
    {
        var left = Parts;
        var right = other.Parts;
        var count = Math.Max(left.Length, right.Length);
        for (var i = 0; i <= count; i++)
        {
            var a = Portion(left, _name, i);
            var b = Portion(right, other._name, i);
            if (a == b)
            {
                continue;
            }

            // A name sorts before an integer; with the end of the version it sorts after it (2.0-rc1 < 2.0).
            return a.IsName == b.IsName ? Math.Sign(a.Number - b.Number)
                : a.IsName ? -1
                : 1;
        }

        return Math.Sign(string.CompareOrdinal(_name, other._name));
    }

    // Integer portions past the end read as zero; the name portion sits right after the integers.
    private static (bool IsName, int Number) Portion(ReadOnlySpan<int> parts, string? name, int index) =>
        index < parts.Length ? (false, parts[index])
        : index == parts.Length && name is not null ? (true, 0)
        : (false, 0);
}
