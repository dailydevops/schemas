namespace NetEvolve.Schemas.Benchmarks.Xml.Limits;

using System.Globalization;
using System.Text;

/// <summary>
/// The hostile inputs of the default limit benchmarks (#399) for the DTD validator: entity expansion, entity nesting,
/// attribute count, and issue count. Every generator takes the amount that a benchmark derives from a default limit.
/// </summary>
internal static class DefaultLimitInput
{
    /// <summary>The length of the replacement text of entity <c>e</c> in <see cref="Expansion"/>.</summary>
    public const int EntityLength = 1_000;

    private const string Prolog = "<?xml version=\"1.0\"?>\n";

    /// <summary>Gets a document whose references to one entity expand to the given number of characters.</summary>
    /// <param name="characters">The characters, a multiple of <see cref="EntityLength"/> at least one entity long.</param>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] Expansion(long characters)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(characters, EntityLength);

        var sb = new StringBuilder(Prolog)
            .Append("<!DOCTYPE r [<!ELEMENT r (#PCDATA)><!ENTITY e \"")
            .Append('x', EntityLength)
            .Append("\">]><r>");
        for (var i = 0L; i < characters / EntityLength; i++)
        {
            _ = sb.Append("&e;");
        }

        return Encoding.UTF8.GetBytes(sb.Append("</r>").ToString());
    }

    /// <summary>Gets a document whose entity <c>e{depth}</c> reaches the one-character entity <c>e1</c> through the given number of references.</summary>
    /// <param name="depth">The nesting depth of the entity references, at least one.</param>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] EntityChain(int depth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);

        var sb = new StringBuilder(Prolog).Append("<!DOCTYPE r [<!ELEMENT r (#PCDATA)><!ENTITY e1 \"x\">");
        for (var i = 2; i <= depth; i++)
        {
            _ = sb.Append(CultureInfo.InvariantCulture, $"<!ENTITY e{i} \"&e{i - 1};\">");
        }

        return Encoding.UTF8.GetBytes(sb.Append(CultureInfo.InvariantCulture, $"]><r>&e{depth};</r>").ToString());
    }

    /// <summary>Gets a document with one element that declares and sets the given number of attributes.</summary>
    /// <param name="count">The number of attributes, at least one.</param>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] Attributes(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        var declared = new StringBuilder();
        var set = new StringBuilder();
        for (var i = 0; i < count; i++)
        {
            _ = declared.Append(CultureInfo.InvariantCulture, $" at{i} CDATA #IMPLIED");
            _ = set.Append(CultureInfo.InvariantCulture, $" at{i}=\"v\"");
        }

        return Encoding.UTF8.GetBytes($"{Prolog}<!DOCTYPE r [<!ELEMENT r EMPTY><!ATTLIST r{declared}>]><r{set}/>");
    }

    /// <summary>Gets a document whose root is declared as text only and holds the given number of undeclared child elements, so the validator can report one issue for each.</summary>
    /// <param name="count">The number of children, at least one.</param>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] InvalidChildren(int count)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);

        var sb = new StringBuilder(Prolog).Append("<!DOCTYPE r [<!ELEMENT r (#PCDATA)>]><r>");
        for (var i = 0; i < count; i++)
        {
            _ = sb.Append("<x/>");
        }

        return Encoding.UTF8.GetBytes(sb.Append("</r>").ToString());
    }
}
