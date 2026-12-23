namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using System.Security.Cryptography;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:hash</c> (Functions and Operators 4.0): the hash, checksum, or cyclic redundancy check of the octets of the value, as an
/// <c>xs:hexBinary</c>. A string is taken as its UTF-8 octets, and a binary value as its octets; the empty sequence gives the empty
/// sequence. The algorithm is <c>MD5</c> (the default), <c>SHA-1</c>, <c>SHA-256</c>, <c>BLAKE3</c>, or <c>CRC-32</c> (four octets,
/// big-endian), after <c>fn:upper-case(fn:normalize-space(...))</c>; any other algorithm is FOHA0001. The draft defines no option, so a
/// string key of the options map is XPTY0004.
/// </summary>
/// <remarks>
/// The old algorithms are the ones the draft requires, not a recommendation: MD5 and SHA-1 are broken for cryptographic use (the draft says so
/// as well), and CRC-32 is a checksum. They come from <see cref="System.Security.Cryptography"/>; BLAKE3 and CRC-32 are managed, because the
/// platform has neither on every target framework.
/// </remarks>
internal sealed class HashFunction : Xpath4TextFunction
{
    private static readonly string[] NoOptions = [];
    private static readonly uint[] CrcTable = BuildCrcTable();

    /// <summary>Initializes a new instance of the <see cref="HashFunction"/> class.</summary>
    public HashFunction()
        : base("hash", 1, 3, [OptionalAtomic, OptionalString, OptionalMap]) { }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        _ = ReadOptions(ref invocation, 2, NoOptions);
        var algorithm =
            invocation.Arguments.Length > 1 && !invocation.Arguments[1].IsEmpty ? Text(invocation.Arguments[1]) : "MD5";
        algorithm = Normalize(algorithm).ToUpperInvariant();
        if (algorithm is not ("MD5" or "SHA-1" or "SHA-256" or "BLAKE3" or "CRC-32"))
        {
            throw XPathErrors.Exception(XPathErrorCodes.FOHA0001);
        }

        if (invocation.Arguments[0].IsEmpty)
        {
            return XPathEvaluationStatus.Ok;
        }

        var item = invocation.Arguments[0][0];
        byte[] octets;
        if (item.TryGetBinary(out var binary))
        {
            octets = binary.ToArray();
        }
        else if (
            item.TryGetString(out var text)
            || item.TypeId == XdmTypeId.UntypedAtomic
            || item.TypeId == XdmTypeId.AnyUri
        )
        {
            octets = Encoding.UTF8.GetBytes(text ?? StringFunction.OfAtomic(in item));
        }
        else
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        invocation.Result = XdmSequence.Create(
            XdmItem.FromBinary(new XsdBinary(Digest(algorithm, octets)), BinaryKind.HexBinary)
        );
        return XPathEvaluationStatus.Ok;
    }

    private static byte[] Digest(string algorithm, byte[] octets)
    {
        switch (algorithm)
        {
            case "BLAKE3":
                return Blake3.Hash(octets);
            case "CRC-32":
                var crc = 0xFFFFFFFFu;
                foreach (var octet in octets)
                {
                    crc = CrcTable[(crc ^ octet) & 0xFF] ^ (crc >> 8);
                }

                crc ^= 0xFFFFFFFFu;
                return [(byte)(crc >> 24), (byte)(crc >> 16), (byte)(crc >> 8), (byte)crc];
            case "SHA-256":
#if NET
                return SHA256.HashData(octets);
#else
                using (var sha256 = SHA256.Create())
                {
                    return sha256.ComputeHash(octets);
                }
#endif
            case "SHA-1":
#pragma warning disable CA5350 // The draft requires SHA-1; the result is a digest for the caller, not a security decision of the engine.
#if NET
                return SHA1.HashData(octets);
#else
                using (var sha1 = SHA1.Create())
                {
                    return sha1.ComputeHash(octets);
                }
#endif
#pragma warning restore CA5350
            default:
#pragma warning disable CA5351 // The draft requires MD5 and makes it the default; see above.
#if NET
                return MD5.HashData(octets);
#else
                using (var md5 = MD5.Create())
                {
                    return md5.ComputeHash(octets);
                }
#endif
#pragma warning restore CA5351
        }
    }

    // fn:normalize-space: leading and trailing white space removed, inner runs collapsed.
    private static string Normalize(string text) =>
        string.Join(" ", text.Split([' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries));

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint i = 0; i < table.Length; i++)
        {
            var value = i;
            for (var bit = 0; bit < 8; bit++)
            {
                value = (value & 1) != 0 ? 0xEDB88320u ^ (value >> 1) : value >> 1;
            }

            table[i] = value;
        }

        return table;
    }
}
