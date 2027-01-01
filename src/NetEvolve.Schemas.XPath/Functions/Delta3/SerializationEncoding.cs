namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Text;

/// <summary>
/// The effect of the serialization parameters <c>encoding</c> and <c>normalization-form</c> on the text of a result (XSLT and XQuery
/// Serialization 3.1, sections 3 and 4): the text is normalized, and a character the encoding cannot represent is written as a
/// character reference where the markup allows one. The result of <c>fn:serialize</c> is a string, so no bytes are produced and
/// <c>byte-order-mark</c> has no effect.
/// </summary>
internal static class SerializationEncoding
{
    /// <summary>Resolves an encoding name; the result is <see langword="null"/> for an encoding that holds every character.</summary>
    /// <param name="name">The encoding name.</param>
    /// <param name="encoding">The encoding that throws for an unrepresentable character, or <see langword="null"/> for none.</param>
    /// <exception cref="Errors.XPathException">The encoding is not supported (SESU0007).</exception>
    public static void Resolve(string name, out Encoding? encoding)
    {
        Encoding resolved;
        try
        {
            resolved = Encoding.GetEncoding(
                name.Trim(),
                EncoderFallback.ExceptionFallback,
                DecoderFallback.ExceptionFallback
            );
        }
        catch (ArgumentException)
        {
            throw SerializeErrors.UnsupportedEncoding();
        }

        // The Unicode encodings: UTF-8, UTF-16 and UTF-32 in both byte orders.
        encoding = resolved.CodePage is 65001 or 1200 or 1201 or 12000 or 12001 ? null : resolved;
    }

    /// <summary>Reads a normalization form.</summary>
    /// <param name="value">The value of the parameter.</param>
    /// <returns>The form, or <see langword="null"/> for <c>none</c>.</returns>
    /// <exception cref="Errors.XPathException">The form is not supported (SESU0011).</exception>
    public static NormalizationForm? ParseForm(string value) =>
        value.Trim() switch
        {
            "NFC" => NormalizationForm.FormC,
            "NFD" => NormalizationForm.FormD,
            "NFKC" => NormalizationForm.FormKC,
            "NFKD" => NormalizationForm.FormKD,
            "none" => null,
            _ => throw SerializeErrors.UnsupportedNormalization(),
        };

    /// <summary>Normalizes a text; a text with an unpaired surrogate is kept as it is.</summary>
    /// <param name="text">The text.</param>
    /// <param name="form">The form, or <see langword="null"/> for none.</param>
    /// <returns>The normalized text.</returns>
    public static string Normalize(string text, NormalizationForm? form)
    {
        if (form is not { } value || text.Length == 0)
        {
            return text;
        }

        try
        {
            return text.Normalize(value);
        }
        catch (ArgumentException)
        {
            return text;
        }
    }

    /// <summary>Normalizes plain text and rejects a character the encoding cannot represent (the text method).</summary>
    /// <param name="text">The text.</param>
    /// <param name="parameters">The parameters.</param>
    /// <returns>The text.</returns>
    /// <exception cref="Errors.XPathException">A character cannot be represented (SERE0008).</exception>
    public static string ApplyToText(string text, SerializationParameters parameters)
    {
        var result = Normalize(text, parameters.NormalizationForm);
        if (parameters.Encoding is { } encoding)
        {
            for (var i = 0; i < result.Length; i++)
            {
                var width = Width(result, i);
                if (!CanEncode(encoding, result, i, width))
                {
                    throw SerializeErrors.NotRepresentable();
                }

                i += width - 1;
            }
        }

        return result;
    }

    /// <summary>
    /// Normalizes written markup and replaces a character the encoding cannot represent: in text and attribute values with a character
    /// reference, in a CDATA section by closing it around the reference; in a comment, a processing instruction, or a name there is
    /// no reference, so it is an error.
    /// </summary>
    /// <param name="markup">The markup.</param>
    /// <param name="parameters">The parameters.</param>
    /// <param name="keep">Tells a character that stands for a character map replacement and is kept; may be <see langword="null"/>.</param>
    /// <returns>The markup.</returns>
    /// <exception cref="Errors.XPathException">A character cannot be represented where no reference is possible (SERE0008).</exception>
    public static string ApplyToMarkup(string markup, SerializationParameters parameters, Func<char, bool>? keep)
    {
        var text = Normalize(markup, parameters.NormalizationForm);
        if (parameters.Encoding is not { } encoding)
        {
            return text;
        }

        var output = new StringBuilder(text.Length);
        var state = MarkupState.Text;
        var quote = '\0';
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            var width = Width(text, i);
            var supported = (keep is not null && keep(c)) || CanEncode(encoding, text, i, width);
            switch (state)
            {
                case MarkupState.Text when c == '<':
                    state =
                        StartsWith(text, i, "<!--") ? MarkupState.Comment
                        : StartsWith(text, i, "<![CDATA[") ? MarkupState.Cdata
                        : StartsWith(text, i, "<?") ? MarkupState.Instruction
                        : MarkupState.Tag;
                    break;
                case MarkupState.Tag when quote == '\0' && c is '"' or '\'':
                    quote = c;
                    break;
                case MarkupState.Tag when quote == c:
                    quote = '\0';
                    break;
                case MarkupState.Tag when quote == '\0' && c == '>':
                    state = MarkupState.Text;
                    break;
                case MarkupState.Comment when c == '>' && StartsWith(text, i - 2, "-->"):
                case MarkupState.Instruction when c == '>' && StartsWith(text, i - 1, "?>"):
                    state = MarkupState.Text;
                    break;
                case MarkupState.Cdata when c == '>' && StartsWith(text, i - 2, "]]>"):
                    state = MarkupState.Text;
                    break;
            }

            if (supported)
            {
                _ = output.Append(text, i, width);
            }
            else if (state == MarkupState.Text || (state == MarkupState.Tag && quote != '\0'))
            {
                _ = output.Append("&#x").Append(char.ConvertToUtf32(text, i).ToString("X", null)).Append(';');
            }
            else if (state == MarkupState.Cdata)
            {
                _ = output
                    .Append("]]>&#x")
                    .Append(char.ConvertToUtf32(text, i).ToString("X", null))
                    .Append(";<![CDATA[");
            }
            else
            {
                throw SerializeErrors.NotRepresentable();
            }

            i += width - 1;
        }

        return output.ToString();
    }

    private static int Width(string text, int index) =>
        char.IsHighSurrogate(text[index]) && index + 1 < text.Length && char.IsLowSurrogate(text[index + 1]) ? 2 : 1;

    private static bool StartsWith(string text, int index, string prefix) =>
        index >= 0 && string.CompareOrdinal(text, index, prefix, 0, prefix.Length) == 0;

    /// <summary>Tells whether the encoding can hold the character (or surrogate pair) at an index.</summary>
    /// <param name="encoding">The encoding.</param>
    /// <param name="text">The text.</param>
    /// <param name="index">The index of the character.</param>
    /// <param name="width">The number of UTF-16 code units of the character.</param>
    /// <returns><see langword="true"/> when the encoding can write it.</returns>
    internal static bool CanEncode(Encoding encoding, string text, int index, int width)
    {
        try
        {
            _ = encoding.GetByteCount(text.ToCharArray(index, width));
            return true;
        }
        catch (EncoderFallbackException)
        {
            return false;
        }
    }

    private enum MarkupState
    {
        Text,
        Tag,
        Comment,
        Instruction,
        Cdata,
    }
}
