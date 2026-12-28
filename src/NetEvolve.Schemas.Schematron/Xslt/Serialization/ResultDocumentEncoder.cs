namespace NetEvolve.Schemas.Schematron.Xslt.Serialization;

using System.Text;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>Turns the serialized text of a result document into its bytes; outside the pipeline, which must not handle encodings.</summary>
internal static class ResultDocumentEncoder
{
    // The byte-order mark has an effect only here, where the string becomes bytes.
    internal static byte[] Encode(string text, SerializationParameters serialization, XdmMap parameters)
    {
        var encoding = serialization.Encoding ?? new UTF8Encoding(false);
        var bytes = encoding.GetBytes(text);
        if (
            !parameters.TryGet(XdmItem.FromString("byte-order-mark"), out var flag)
            || flag.Count != 1
            || !flag[0].TryGetBoolean(out var mark)
            || !mark
        )
        {
            return bytes;
        }

        var preamble =
            encoding.CodePage == Encoding.UTF8.CodePage ? Encoding.UTF8.GetPreamble() : encoding.GetPreamble();
        var result = new byte[preamble.Length + bytes.Length];
        preamble.CopyTo(result, 0);
        bytes.CopyTo(result, preamble.Length);
        return result;
    }
}
