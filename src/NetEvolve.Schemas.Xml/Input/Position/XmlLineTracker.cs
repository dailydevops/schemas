namespace NetEvolve.Schemas.Xml.Input.Position;

using System;
using System.Runtime.InteropServices;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>
/// Normalizes line ends (XML 1.0 Fifth Edition, section 2.11) and tracks the position of the decoded character stream.
/// </summary>
/// <remarks>
/// CRLF and a lone CR become one LF and advance the line by one; the column counts UTF-16 code units and a tab is one column.
/// A CR at the end of a chunk is emitted as LF at once and a LF that starts the next chunk is dropped, so no chunk
/// boundary changes the result. The offset counts the decoded input, so CRLF advances it by two.
/// With <see cref="Xml11"/> set (XML 1.1, section 2.11), NEL (U+0085) and LINE SEPARATOR (U+2028) are line ends as well, and
/// CR NEL is one pair like CRLF; otherwise they are ordinary characters.
/// </remarks>
[StructLayout(LayoutKind.Auto)]
internal struct XmlLineTracker
{
    private static readonly char[] Xml11Ends = ['\r', '\n', '\u0085', '\u2028'];

    // Line and column saturate here, so the one-based value stays int.MaxValue on a document above 2 GiB; the offset stays exact.
    internal const int MaxZeroBased = int.MaxValue - 1;

    // Zero-based; Position reports one-based values.
    private int _line;
    private int _column;
    private long _offset;
    private bool _afterCr;

    /// <summary>Gets or sets a value indicating whether the document is XML 1.1, where NEL and LINE SEPARATOR are line ends.</summary>
    internal bool Xml11 { get; set; }

    // Seeds a position, zero-based; the tests use it to reach the saturation point without 2 GiB of input.
    internal XmlLineTracker(int line, int column)
    {
        _line = line;
        _column = column;
        _offset = 0;
        _afterCr = false;
    }

    /// <summary>Gets the position of the next input character.</summary>
    internal readonly XmlPosition Position => new(_line + 1, _column + 1, _offset);

    /// <summary>Copies <paramref name="input"/> to <paramref name="destination"/> with normalized line ends and advances the position.</summary>
    /// <param name="input">The next chunk of decoded characters.</param>
    /// <param name="destination">The target; its length must be at least that of <paramref name="input"/>.</param>
    /// <returns>The number of characters written.</returns>
    internal int Normalize(ReadOnlySpan<char> input, Span<char> destination)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(destination.Length, input.Length);

        if (input.IsEmpty)
        {
            return 0;
        }

        var read = 0;
        var written = 0;

        if (_afterCr)
        {
            _afterCr = false;
            if (input[0] == '\n' || (Xml11 && input[0] == '\u0085'))
            {
                read = 1;
                _offset++;
            }
        }

        while (read < input.Length)
        {
            var rest = input.Slice(read);
            var index = Xml11 ? rest.IndexOfAny(Xml11Ends) : rest.IndexOfAny('\r', '\n');
            var run = index < 0 ? rest.Length : index;

            rest.Slice(0, run).CopyTo(destination.Slice(written));
            written += run;
            read += run;
            _column = (int)Math.Min((long)_column + run, MaxZeroBased);
            _offset += run;

            if (index < 0)
            {
                break;
            }

            destination[written++] = '\n';
            _line = Math.Min(_line + 1, MaxZeroBased);
            _column = 0;
            _offset++;

            if (input[read++] == '\r')
            {
                if (read == input.Length)
                {
                    _afterCr = true;
                }
                else if (input[read] == '\n' || (Xml11 && input[read] == '\u0085'))
                {
                    read++;
                    _offset++;
                }
            }
        }

        return written;
    }
}
