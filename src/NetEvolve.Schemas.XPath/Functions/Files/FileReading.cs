namespace NetEvolve.Schemas.XPath.Functions.Files;

using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text;
using NetEvolve.Schemas.Xml.Text.CharClasses;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Binary;
using NetEvolve.Schemas.XPath.Functions.Documents;
using NetEvolve.Schemas.XPath.Functions.Strings;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>file:read-binary</c>, <c>file:read-text</c>, and <c>file:read-text-lines</c>. The octets are counted while they are read, so a file that
/// reports a wrong length is still bounded by <see cref="XPathFileAccess.MaxReadBytes"/>.
/// </summary>
internal static class FileReading
{
    private static readonly string[] Encodings = ["UTF-8", "UTF-16", "UTF-16LE", "UTF-16BE", "ISO-8859-1", "US-ASCII"];

    // file:read-binary($file, $offset := 0, $length := ())
    internal static XdmSequence ReadBinary(
        XPathEvaluationContext context,
        XPathFileAccess policy,
        ReadOnlySpan<XdmSequence> arguments
    )
    {
        var path = FileGuard.Resolve(
            policy,
            FilePaths.Text(arguments[0]),
            FileAccessKind.Read,
            touchesFileSystem: true
        );
        var offset = Bound(BinaryArguments.Optional(arguments, 1), 0);
        var length = BinaryArguments.Optional(arguments, 2) is { IsEmpty: false } given ? Bound(given, 0) : (long?)null;
        return BinaryArguments.Result(Read(context, policy, path.Full, offset, length));
    }

    // file:read-text($file, $options := ())
    internal static XdmSequence ReadText(
        XPathEvaluationContext context,
        XPathFileAccess policy,
        ReadOnlySpan<XdmSequence> arguments
    )
    {
        var path = FileGuard.Resolve(
            policy,
            FilePaths.Text(arguments[0]),
            FileAccessKind.Read,
            touchesFileSystem: true
        );
        var options = ReadOptions.Read(arguments);
        var octets = Read(context, policy, path.Full, 0, null);
        return FilePaths.String(Decode(context, octets, options));
    }

    // file:read-text-lines($file, $options := ()): the lines of the text, with the newlines normalized and a final empty line dropped.
    internal static XdmSequence ReadTextLines(
        XPathEvaluationContext context,
        XPathFileAccess policy,
        ReadOnlySpan<XdmSequence> arguments
    )
    {
        var path = FileGuard.Resolve(
            policy,
            FilePaths.Text(arguments[0]),
            FileAccessKind.Read,
            touchesFileSystem: true
        );
        // A line ends at any newline, so the option that keeps a carriage return in a text does not apply to lines.
        var options = ReadOptions.Read(arguments).WithNormalizedNewlines();
        var text = Decode(context, Read(context, policy, path.Full, 0, null), options);
        if (text.Length == 0)
        {
            return XdmSequence.Empty;
        }

        var lines = text.Split('\n');
        var count = lines[lines.Length - 1].Length == 0 ? lines.Length - 1 : lines.Length;
        if (count > context.Limits.MaxSequenceSize)
        {
            throw XPathLimitErrors.SequenceSize(context.Limits.MaxSequenceSize, default);
        }

        var items = new XdmItem[count];
        for (var i = 0; i < count; i++)
        {
            items[i] = XdmItem.FromString(lines[i]);
        }

        return XdmSequence.Create(items);
    }

    /// <summary>Gets the name of an encoding that a writer names, <see langword="null"/> for none, after it has been checked against the supported ones.</summary>
    internal static string? EncodingName(ReadOnlySpan<XdmSequence> arguments, int index)
    {
        if (index >= arguments.Length || arguments[index].IsEmpty)
        {
            return null;
        }

        // The writers take the encoding name only; the readers take the options of ReadOptions.
        if (!arguments[index][0].TryGetString(out var name) || name is null)
        {
            throw FileErrors.Denied("only an encoding name is supported here.");
        }

        return Canonical(name);
    }

    internal static string Canonical(string name)
    {
        foreach (var known in Encodings)
        {
            if (string.Equals(known, name, StringComparison.OrdinalIgnoreCase))
            {
                return known;
            }
        }

        throw FileErrors.UnknownEncoding();
    }

    /// <summary>Encodes a string strictly; a character that the encoding cannot represent is an error, and no byte order mark is written.</summary>
    internal static byte[] Encode(string text, string? encoding)
    {
        try
        {
            return BinaryText.Resolve(encoding ?? "UTF-8").GetBytes(text);
        }
        catch (EncoderFallbackException)
        {
            throw FileErrors.Io("The string has a character that the encoding cannot represent.");
        }
    }

    private static string Decode(XPathEvaluationContext context, byte[] octets, ReadOptions options)
    {
        string text;
        if (options.Fallback)
        {
            // Every octet sequence that the encoding does not allow and every character that XML does not allow becomes U+FFFD.
            if (!TextDecoding.TryDecode(octets, options.Encoding, true, out text, out _))
            {
                throw FileErrors.Io("The file could not be decoded.");
            }

            if (text.Length > context.Limits.MaxStringLength)
            {
                throw XPathLimitErrors.StringLength(context.Limits.MaxStringLength, default);
            }

            return options.NormalizeNewlines ? NormalizeNewlines(text) : text;
        }

        BinaryText.Infer(octets, options.Encoding, out var effective, out var start);
        var decoder = BinaryText.Resolve(effective);
        try
        {
            if (decoder.GetCharCount(octets, start, octets.Length - start) > context.Limits.MaxStringLength)
            {
                throw XPathLimitErrors.StringLength(context.Limits.MaxStringLength, default);
            }

            text = decoder.GetString(octets, start, octets.Length - start);
        }
        catch (DecoderFallbackException)
        {
            throw FileErrors.Io("The file has octets that the encoding does not allow.");
        }

        var characters = text.AsSpan();
        var index = 0;
        while (index < characters.Length)
        {
            if (!XmlCharClass.IsChar(CodePoints.Next(characters, ref index)))
            {
                throw FileErrors.Io("The file has a character that XML does not allow.");
            }
        }

        return options.NormalizeNewlines ? NormalizeNewlines(text) : text;
    }

    // CR and CRLF become LF.
    private static string NormalizeNewlines(string text)
    {
        if (text.AsSpan().IndexOf('\r') < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length);
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\r')
            {
                _ = builder.Append('\n');
                if (i + 1 < text.Length && text[i + 1] == '\n')
                {
                    i++;
                }
            }
            else
            {
                _ = builder.Append(text[i]);
            }
        }

        return builder.ToString();
    }

    // An offset or a length is an xs:integer of any width; one that no file can have is out of range.
    private static long Bound(in XdmSequence argument, long fallback)
    {
        if (argument.IsEmpty)
        {
            return fallback;
        }

        var value = BinaryArguments.Int(argument);
        if (value < 0 || value > long.MaxValue)
        {
            throw FileErrors.OutOfRange();
        }

        return (long)value;
    }

    private static byte[] Read(
        XPathEvaluationContext context,
        XPathFileAccess policy,
        string full,
        long offset,
        long? length
    )
    {
        var attributes = FileGuard.Attributes(full) ?? throw FileErrors.NotFound();
        if ((attributes & FileAttributes.Directory) != 0)
        {
            throw FileErrors.IsDir("The path points to a directory.");
        }

        var limit = policy.MaxReadBytes;
        try
        {
            using var stream = new FileStream(full, FileMode.Open, FileAccess.Read, FileShare.Read, 4096);
            HandlePath.Verify(stream, policy.ReadRoots[XPathFileAccess.FindRoot(policy.ReadRoots, full)]);
            var size = stream.CanSeek ? stream.Length : -1;
            if (size >= 0 && (offset > size || (length is { } given && offset + given > size)))
            {
                throw FileErrors.OutOfRange();
            }

            var want = length ?? (size >= 0 ? size - offset : limit + 1);
            if (want > limit)
            {
                throw FileErrors.Limit("the file is larger than the read limit.");
            }

            if (offset > 0)
            {
                if (!stream.CanSeek)
                {
                    throw FileErrors.Io("The file cannot be positioned.");
                }

                _ = stream.Seek(offset, SeekOrigin.Begin);
            }

            // The loop counts the octets that arrive; a length that the file system reported wrongly cannot widen the read.
            var cap = Math.Min(want, limit + 1);
            using var buffer = new MemoryStream();
            var chunk = new byte[8192];
            long total = 0;
            while (total < cap)
            {
                var read = stream.Read(chunk, 0, (int)Math.Min(chunk.Length, cap - total));
                if (read == 0)
                {
                    break;
                }

                buffer.Write(chunk, 0, read);
                total += read;
            }

            if (total > limit)
            {
                throw FileErrors.Limit("the file is larger than the read limit.");
            }

            context.Charge((total / 1024) + 1);
            return buffer.ToArray();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            throw FileErrors.Io("The file could not be read.");
        }
    }
}
