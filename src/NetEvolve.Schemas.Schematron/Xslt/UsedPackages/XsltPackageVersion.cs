namespace NetEvolve.Schemas.Schematron.Xslt.UsedPackages;

using System;
using System.Globalization;

/// <summary>
/// A package version (XSLT 3.0 section 3.5.1): one to eight dot-separated non-negative integers such as <c>1.2.3</c>. Versions compare
/// part by part as numbers, a missing part counting as zero, so <c>1.2</c> equals <c>1.2.0</c>. Only the numeric form is supported; a
/// version with a name part such as <c>1.2-beta</c> is not.
/// </summary>
internal readonly struct XsltPackageVersion : IComparable<XsltPackageVersion>
{
    private const int MaxParts = 8;

    private readonly int[]? _parts;

    private XsltPackageVersion(int[] parts) => _parts = parts;

    /// <summary>Wraps parts that <see cref="TryParseParts"/> accepted.</summary>
    /// <param name="parts">The parts.</param>
    /// <returns>The version.</returns>
    internal static XsltPackageVersion FromParts(int[] parts) => new(parts);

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
        if (!TryParseParts(text, MaxParts, out var parts))
        {
            return false;
        }

        version = new XsltPackageVersion(parts);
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
        for (var i = 0; i < Math.Max(left.Length, right.Length); i++)
        {
            var a = i < left.Length ? left[i] : 0;
            var b = i < right.Length ? right[i] : 0;
            if (a != b)
            {
                return a < b ? -1 : 1;
            }
        }

        return 0;
    }
}
