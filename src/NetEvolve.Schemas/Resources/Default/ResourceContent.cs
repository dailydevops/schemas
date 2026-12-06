namespace NetEvolve.Schemas.Resources.Default;

using System;
using System.Buffers;
using System.IO;

/// <summary>Reads the content of a found <see cref="ResourceResult"/> under the <see cref="ValidationLimits.MaxResourceSize"/> cap.</summary>
/// <remarks>Limitation: a stream is copied once into memory, so a loader holds at most one resource of at most the limit.</remarks>
internal static class ResourceContent
{
    private const int BufferLength = 8192;

    /// <summary>Reads the content of a found result.</summary>
    /// <param name="result">The found result; the caller disposes it.</param>
    /// <param name="limit">The maximum size in bytes.</param>
    /// <param name="content">The content, empty when the size exceeds <paramref name="limit"/>.</param>
    /// <returns><see langword="true"/> when the content is at most <paramref name="limit"/> bytes.</returns>
    internal static bool TryRead(in ResourceResult result, long limit, out ReadOnlyMemory<byte> content)
    {
        content = default;
        var stream = result.Stream;
        if (stream is null)
        {
            if (result.Content.Length > limit)
            {
                return false;
            }

            content = result.Content;
            return true;
        }

        if (stream.CanSeek && stream.Length > limit)
        {
            return false;
        }

        using var buffer = new MemoryStream();
        var rented = ArrayPool<byte>.Shared.Rent(BufferLength);
        try
        {
            long total = 0;
            if (stream.CanSeek)
            {
                // The length is known and at most the limit: one exact-size array, one copy.
                var remaining = (int)Math.Max(0, stream.Length - stream.Position);
                var bytes = Allocate(remaining);
                var filled = Fill(stream, bytes);
                if (filled < bytes.Length)
                {
                    content = bytes.AsMemory(0, filled);
                    return true;
                }

                // Exactly Length bytes arrived: probe that the stream really ended (a file can grow).
                var extra = stream.Read(rented, 0, rented.Length);
                if (extra == 0)
                {
                    content = bytes;
                    return true;
                }

                // Rare: the stream is longer than reported. Continue on the growing path.
                total = bytes.Length + extra;
                if (total > limit)
                {
                    return false;
                }

                buffer.Write(bytes, 0, bytes.Length);
                buffer.Write(rented, 0, extra);
            }

            int read;
            while ((read = stream.Read(rented, 0, rented.Length)) > 0)
            {
                total += read;
                if (total > limit)
                {
                    return false;
                }

                buffer.Write(rented, 0, read);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(rented);
        }

        content = buffer.ToArray();
        return true;
    }

    private static byte[] Allocate(int length) =>
#if NET10_0_OR_GREATER
        GC.AllocateUninitializedArray<byte>(length);
#else
        new byte[length];
#endif

    private static int Fill(Stream stream, byte[] bytes)
    {
#if NET10_0_OR_GREATER
        return stream.ReadAtLeast(bytes, bytes.Length, throwOnEndOfStream: false);
#else
        var total = 0;
        int read;
        while (total < bytes.Length && (read = stream.Read(bytes, total, bytes.Length - total)) > 0)
        {
            total += read;
        }

        return total;
#endif
    }
}
