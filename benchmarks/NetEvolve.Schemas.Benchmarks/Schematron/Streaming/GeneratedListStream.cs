namespace NetEvolve.Schemas.Benchmarks.Schematron.Streaming;

using System.Text;

/// <summary>
/// A read-only stream of the document <c>&lt;list&gt;&lt;i n="0"&gt;1&lt;/i&gt;...&lt;/list&gt;</c> with a given number of items, produced while it is read, so the
/// input is never held in memory. The text is the same for the same count; it needs no library reference.
/// </summary>
internal sealed class GeneratedListStream : Stream
{
    private const string Header = "<list>";
    private const string Footer = "</list>";

    private readonly int _items;
    private readonly Action<int>? _progress;
    private readonly byte[] _pending = new byte[64];
    private int _pendingStart;
    private int _pendingEnd;
    private int _next;
    private bool _headerDone;
    private bool _footerDone;

    /// <summary>Initializes a new instance of the <see cref="GeneratedListStream"/> class.</summary>
    /// <param name="items">The number of <c>i</c> elements.</param>
    /// <param name="progress">Called with the number of items produced so far each time the reader asks for more, or <see langword="null"/>.</param>
    public GeneratedListStream(int items, Action<int>? progress = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(items);

        _items = items;
        _progress = progress;
    }

    /// <summary>Gets the number of bytes of the whole document.</summary>
    public static long LengthOf(int items)
    {
        long total = Header.Length + Footer.Length;
        for (var i = 0; i < items; i++)
        {
            total += "<i n=\"\">1</i>".Length + Digits(i);
        }

        return total;
    }

    /// <inheritdoc />
    public override bool CanRead => true;

    /// <inheritdoc />
    public override bool CanSeek => false;

    /// <inheritdoc />
    public override bool CanWrite => false;

    /// <inheritdoc />
    public override long Length => throw new NotSupportedException();

    /// <inheritdoc />
    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <inheritdoc />
    public override int Read(byte[] buffer, int offset, int count)
    {
        ArgumentNullException.ThrowIfNull(buffer);

        var written = 0;
        while (written < count)
        {
            if (_pendingStart == _pendingEnd && !Refill())
            {
                break;
            }

            var take = Math.Min(count - written, _pendingEnd - _pendingStart);
            Buffer.BlockCopy(_pending, _pendingStart, buffer, offset + written, take);
            _pendingStart += take;
            written += take;
        }

        _progress?.Invoke(_next);
        return written;
    }

    /// <inheritdoc />
    public override void Flush() { }

    /// <inheritdoc />
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void SetLength(long value) => throw new NotSupportedException();

    /// <inheritdoc />
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    private bool Refill()
    {
        string text;
        if (!_headerDone)
        {
            _headerDone = true;
            text = Header;
        }
        else if (_next < _items)
        {
            text = string.Concat(
                "<i n=\"",
                _next.ToString(System.Globalization.CultureInfo.InvariantCulture),
                "\">1</i>"
            );
            _next++;
        }
        else if (!_footerDone)
        {
            _footerDone = true;
            text = Footer;
        }
        else
        {
            return false;
        }

        _pendingStart = 0;
        _pendingEnd = Encoding.ASCII.GetBytes(text, 0, text.Length, _pending, 0);
        return true;
    }

    private static int Digits(int value)
    {
        var digits = 1;
        while (value >= 10)
        {
            value /= 10;
            digits++;
        }

        return digits;
    }
}
