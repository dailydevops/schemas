namespace NetEvolve.Schemas.Schematron.Loading.Inclusion;

using System;
using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>Reads one entry of a ZIP archive (ISO/IEC 21320-1) into memory under the limits; nothing is written to disk (#3078).</summary>
internal static class ArchiveEntryReader
{
    // The ratio is not checked below this inflated size: small texts compress extremely well.
    private const int RatioFloor = 1024 * 1024;

    /// <summary>Tests an entry name: no backslash or NUL, no empty, <c>.</c> or <c>..</c> segment, no nested archive.</summary>
    internal static bool IsSafeName(string name)
    {
        if (name.AsSpan().IndexOfAny('\\', '\0') >= 0 || name.Contains("!/", StringComparison.Ordinal))
        {
            return false;
        }

        foreach (var segment in name.Split('/'))
        {
            if (segment is "" or "." or "..")
            {
                return false;
            }
        }

        return true;
    }

    internal static bool TryRead(
        ReadOnlyMemory<byte> archive,
        string name,
        string systemId,
        ValidationLimits limits,
        DocumentLocation at,
        out ReadOnlyMemory<byte> content,
        out SchematronProblem problem
    )
    {
        content = default;
        problem = default;
        try
        {
            using var stream = MemoryMarshal.TryGetArray(archive, out var segment)
                ? new MemoryStream(segment.Array!, segment.Offset, segment.Count, writable: false)
                : new MemoryStream(archive.ToArray(), writable: false);
            using var zip = new ZipArchive(stream, ZipArchiveMode.Read);
            if (zip.Entries.Count > limits.MaxArchiveEntries)
            {
                return Limit($"has more than {limits.MaxArchiveEntries} entries", out problem);
            }

            ZipArchiveEntry? found = null;
            foreach (var candidate in zip.Entries)
            {
                if (string.Equals(candidate.FullName, name, StringComparison.Ordinal))
                {
                    if (found is not null)
                    {
                        return Invalid($"has more than one entry '{name}'", out problem);
                    }

                    found = candidate;
                }
            }

            if (found is null)
            {
                problem = new SchematronProblem(
                    CoreDiagnosticCodes.ResourceNotFound,
                    $"The archive '{systemId}' has no entry '{name}'.",
                    at
                );
                return false;
            }

            if (!IsStoredOrDeflated(archive.Span, name))
            {
                return Invalid($"has the entry '{name}' encrypted or neither stored nor deflated", out problem);
            }

            var compressed = Math.Max(1, Math.Min(found.CompressedLength, archive.Length));
            using var entry = found.Open();
            using var inflated = new MemoryStream();
            var buffer = new byte[8192];
            int read;
            while ((read = entry.Read(buffer, 0, buffer.Length)) > 0)
            {
                // Counted on the bytes read, never on the length the header declares.
                inflated.Write(buffer, 0, read);
                if (inflated.Length > limits.MaxResourceSize)
                {
                    return Limit(
                        $"has the entry '{name}' that inflates to more than {limits.MaxResourceSize} bytes",
                        out problem
                    );
                }

                if (inflated.Length > RatioFloor && inflated.Length / compressed >= limits.MaxArchiveCompressionRatio)
                {
                    return Limit(
                        $"has the entry '{name}' with a compression ratio above {limits.MaxArchiveCompressionRatio}:1",
                        out problem
                    );
                }
            }

            content = inflated.ToArray();
            return true;
        }
        catch (Exception exception)
            when (exception is InvalidDataException or IOException or NotSupportedException or ArgumentException)
        {
            return Invalid($"is not a readable ZIP (XTSE3002): {exception.Message}", out problem);
        }

        bool Invalid(string detail, out SchematronProblem result)
        {
            result = new SchematronProblem(
                SchematronDiagnosticCodes.ModuleInvalid,
                $"The archive '{systemId}' {detail}.",
                at
            );
            return false;
        }

        bool Limit(string detail, out SchematronProblem result)
        {
            result = new SchematronProblem(
                CoreDiagnosticCodes.ResourceSizeLimitExceeded,
                $"The archive '{systemId}' {detail}.",
                at
            );
            return false;
        }
    }

    // ZipArchive shows neither the method nor (on netstandard2.0) the encryption flag, and it also inflates Deflate64. So every central
    // directory header of the name is checked; one must exist. A look-alike in the data of an entry can only cause a rejection.
    private static bool IsStoredOrDeflated(ReadOnlySpan<byte> archive, string name)
    {
        const int HeaderLength = 46;
        var expected = Encoding.UTF8.GetBytes(name);
        var matched = false;
        ReadOnlySpan<byte> signature = [(byte)'P', (byte)'K', 1, 2];
        int next;
        while ((next = archive.IndexOf(signature)) >= 0)
        {
            var header = archive.Slice(next);
            archive = header.Slice(signature.Length);
            if (
                header.Length < HeaderLength + expected.Length
                || BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(28)) != expected.Length
                || !header.Slice(HeaderLength, expected.Length).SequenceEqual(expected)
            )
            {
                continue;
            }

            var flags = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(8));
            var method = BinaryPrimitives.ReadUInt16LittleEndian(header.Slice(10));
            if ((flags & 1) != 0 || method is not (0 or 8))
            {
                return false;
            }

            matched = true;
        }

        return matched;
    }
}
