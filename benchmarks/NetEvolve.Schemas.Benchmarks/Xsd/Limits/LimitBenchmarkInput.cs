namespace NetEvolve.Schemas.Benchmarks.Xsd.Limits;

using System.Text;

/// <summary>
/// The input of the limit benchmarks (#399): one schema with a recursive element and generated instances that sit at
/// 0.5x, 1x, and 2x of a default limit. Every instance is ASCII and valid against <see cref="Schema"/>, so a rejection
/// comes from the limit alone.
/// </summary>
internal static class LimitBenchmarkInput
{
    private const string Open = "<n>";
    private const string Close = "</n>";
    private const string Leaf = "<n/>";
    private const int PaddedLeafLength = 64; // keeps 64 MB far below the node count limit of the reader (10,000,000)

    /// <summary>Gets the schema: element <c>n</c> holds any number of <c>n</c> elements.</summary>
    public static string Schema { get; } =
        "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\">"
        + "<xs:element name=\"n\"><xs:complexType><xs:sequence>"
        + "<xs:element ref=\"n\" minOccurs=\"0\" maxOccurs=\"unbounded\"/>"
        + "</xs:sequence></xs:complexType></xs:element></xs:schema>";

    /// <summary>Gets an instance whose deepest element has the given nesting depth.</summary>
    /// <param name="depth">The depth, at least one; the root has depth one.</param>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] Nested(int depth)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(depth, 1);

        var sb = new StringBuilder((depth * (Open.Length + Close.Length)) + Leaf.Length);
        for (var i = 1; i < depth; i++)
        {
            _ = sb.Append(Open);
        }

        _ = sb.Append(Leaf);
        for (var i = 1; i < depth; i++)
        {
            _ = sb.Append(Close);
        }

        return Encoding.UTF8.GetBytes(sb.ToString());
    }

    /// <summary>Gets a flat instance of exactly the given length: leaves of 64 bytes of white space, then trailing white space.</summary>
    /// <param name="length">The length in bytes, large enough for the smallest instance.</param>
    /// <returns>The UTF-8 bytes.</returns>
    public static byte[] Padded(long length)
    {
        const int Envelope = 7; // <n></n>
        ArgumentOutOfRangeException.ThrowIfLessThan(length, Envelope);

        var bytes = new byte[length];
        Array.Fill(bytes, (byte)' ');
        var at = 0;
        Write(bytes, ref at, Open);
        var leaves = (length - Envelope) / PaddedLeafLength;
        for (long i = 0; i < leaves; i++)
        {
            Write(bytes, ref at, Open);
            at += PaddedLeafLength - Open.Length - Close.Length; // white space, already in place
            Write(bytes, ref at, Close);
        }

        Write(bytes, ref at, Close);

        return bytes;
    }

    private static void Write(byte[] target, ref int at, string text)
    {
        foreach (var c in text)
        {
            target[at++] = (byte)c;
        }
    }
}
