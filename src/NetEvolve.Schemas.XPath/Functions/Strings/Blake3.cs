namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using System.Buffers.Binary;

/// <summary>
/// The BLAKE3 hash function (https://github.com/BLAKE3-team/BLAKE3-specs) in its default mode with a 32-byte output: chunks of 1,024
/// bytes in blocks of 64, compressed with a chain value, and merged in a binary tree whose left subtree is the largest full one.
/// </summary>
internal static class Blake3
{
    private const int BlockLength = 64;
    private const int ChunkLength = 1024;
    private const uint ChunkStart = 1;
    private const uint ChunkEnd = 2;
    private const uint Parent = 4;
    private const uint Root = 8;

    private static readonly uint[] InitialValue =
    [
        0x6A09E667,
        0xBB67AE85,
        0x3C6EF372,
        0xA54FF53A,
        0x510E527F,
        0x9B05688C,
        0x1F83D9AB,
        0x5BE0CD19,
    ];

    private static readonly byte[] Permutation = [2, 6, 3, 10, 7, 0, 4, 13, 1, 11, 12, 5, 9, 14, 15, 8];

    /// <summary>Hashes the data.</summary>
    /// <param name="data">The octets.</param>
    /// <returns>The 32-octet hash.</returns>
    public static byte[] Hash(ReadOnlySpan<byte> data)
    {
        var words = new uint[8];
        Subtree(data, 0, root: true, words);
        var result = new byte[32];
        for (var i = 0; i < 8; i++)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(i * 4), words[i]);
        }

        return result;
    }

    // The chain value of a subtree (the first eight words of the output for the root).
    private static void Subtree(ReadOnlySpan<byte> data, long firstChunk, bool root, uint[] output)
    {
        if (data.Length <= ChunkLength)
        {
            Chunk(data, firstChunk, root, output);
            return;
        }

        var chunks = (data.Length + ChunkLength - 1) / ChunkLength;
        var leftChunks = 1;
        while (leftChunks * 2 < chunks)
        {
            leftChunks *= 2;
        }

        var left = new uint[8];
        var right = new uint[8];
        Subtree(data.Slice(0, leftChunks * ChunkLength), firstChunk, root: false, left);
        Subtree(data.Slice(leftChunks * ChunkLength), firstChunk + leftChunks, root: false, right);
        var block = new uint[16];
        left.CopyTo(block, 0);
        right.CopyTo(block, 8);
        var state = Compress(InitialValue, block, 0, BlockLength, Parent | (root ? Root : 0));
        Fold(state, output);
    }

    private static void Chunk(ReadOnlySpan<byte> data, long index, bool root, uint[] output)
    {
        var chain = (uint[])InitialValue.Clone();
        var blocks = Math.Max(1, (data.Length + BlockLength - 1) / BlockLength);
        var block = new uint[16];
        Span<byte> padded = stackalloc byte[BlockLength];
        for (var i = 0; i < blocks; i++)
        {
            var part = data.Slice(i * BlockLength, Math.Min(BlockLength, data.Length - (i * BlockLength)));
            padded.Clear();
            part.CopyTo(padded);
            for (var w = 0; w < 16; w++)
            {
                block[w] = BinaryPrimitives.ReadUInt32LittleEndian(padded.Slice(w * 4));
            }

            var flags = (i == 0 ? ChunkStart : 0) | (i == blocks - 1 ? ChunkEnd | (root ? Root : 0) : 0);
            var state = Compress(chain, block, (ulong)index, part.Length, flags);
            Fold(state, i == blocks - 1 ? output : chain);
        }
    }

    // The new chain value: the first half of the state xor the second half.
    private static void Fold(uint[] state, uint[] target)
    {
        for (var i = 0; i < 8; i++)
        {
            target[i] = state[i] ^ state[i + 8];
        }
    }

    private static uint[] Compress(uint[] chain, uint[] block, ulong counter, int blockLength, uint flags)
    {
        var state = new uint[16];
        Array.Copy(chain, state, 8);
        Array.Copy(InitialValue, 0, state, 8, 4);
        state[12] = (uint)counter;
        state[13] = (uint)(counter >> 32);
        state[14] = (uint)blockLength;
        state[15] = flags;
        var message = (uint[])block.Clone();
        for (var round = 0; round < 7; round++)
        {
            Mix(state, 0, 4, 8, 12, message[0], message[1]);
            Mix(state, 1, 5, 9, 13, message[2], message[3]);
            Mix(state, 2, 6, 10, 14, message[4], message[5]);
            Mix(state, 3, 7, 11, 15, message[6], message[7]);
            Mix(state, 0, 5, 10, 15, message[8], message[9]);
            Mix(state, 1, 6, 11, 12, message[10], message[11]);
            Mix(state, 2, 7, 8, 13, message[12], message[13]);
            Mix(state, 3, 4, 9, 14, message[14], message[15]);
            if (round < 6)
            {
                var next = new uint[16];
                for (var i = 0; i < 16; i++)
                {
                    next[i] = message[Permutation[i]];
                }

                message = next;
            }
        }

        return state;
    }

    private static void Mix(uint[] state, int a, int b, int c, int d, uint x, uint y)
    {
        state[a] = state[a] + state[b] + x;
        state[d] = RotateRight(state[d] ^ state[a], 16);
        state[c] += state[d];
        state[b] = RotateRight(state[b] ^ state[c], 12);
        state[a] = state[a] + state[b] + y;
        state[d] = RotateRight(state[d] ^ state[a], 8);
        state[c] += state[d];
        state[b] = RotateRight(state[b] ^ state[c], 7);
    }

    private static uint RotateRight(uint value, int count) => (value >> count) | (value << (32 - count));
}
