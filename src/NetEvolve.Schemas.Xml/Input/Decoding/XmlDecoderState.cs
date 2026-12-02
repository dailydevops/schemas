namespace NetEvolve.Schemas.Xml.Input.Decoding;

using System.Runtime.InteropServices;

/// <summary>The state of an <see cref="XmlInputDecoder"/> between two chunks: enough to decode the following bytes again.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct XmlDecoderState
{
    internal XmlDecoderState(
        XmlInputEncoding encoding,
        int carryCount,
        int mode,
        int skip,
        long fed,
        byte carry0,
        byte carry1,
        byte carry2
    )
    {
        Encoding = encoding;
        CarryCount = carryCount;
        Mode = mode;
        Skip = skip;
        Fed = fed;
        Carry0 = carry0;
        Carry1 = carry1;
        Carry2 = carry2;
    }

    internal XmlInputEncoding Encoding { get; }

    internal int CarryCount { get; }

    internal int Mode { get; }

    internal int Skip { get; }

    internal long Fed { get; }

    internal byte Carry0 { get; }

    internal byte Carry1 { get; }

    internal byte Carry2 { get; }
}
