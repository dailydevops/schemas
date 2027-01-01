namespace NetEvolve.Schemas.XPath.Errors;

using System;
using System.Collections.Generic;

/// <summary>
/// The text and the identity of one module of a host language, which maps an offset in the text to the line and column that <c>$err:line-number</c>
/// and <c>$err:column-number</c> of a catch clause report (XQuery 4.0). It is a compile time object that the lowering reads from the static context.
/// </summary>
internal sealed class ErrorPositionSource
{
    private readonly string _text;
    private int[]? _lineStarts;

    /// <summary>Initializes a new instance of the <see cref="ErrorPositionSource"/> class.</summary>
    /// <param name="module">The location of the module as the host resolved it, <see langword="null"/> when it has none (the main module).</param>
    /// <param name="text">The text of the module.</param>
    /// <exception cref="ArgumentNullException"><paramref name="text"/> is <see langword="null"/>.</exception>
    public ErrorPositionSource(string? module, string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        Module = module;
        _text = text;
    }

    /// <summary>Gets the location of the module, <see langword="null"/> when it has none.</summary>
    public string? Module { get; }

    /// <summary>Maps an offset in the text of the module to a position.</summary>
    /// <param name="offset">The offset; one past the end is the end of the text.</param>
    /// <returns>The position, or <see langword="null"/> when the offset is outside the text.</returns>
    public ErrorPosition? Locate(int offset)
    {
        if (offset < 0 || offset > _text.Length)
        {
            return null;
        }

        var starts = _lineStarts ??= ComputeLineStarts(_text);
        var index = Array.BinarySearch(starts, offset);
        var line = index >= 0 ? index : ~index - 1;
        return new ErrorPosition(Module, line + 1, offset - starts[line] + 1);
    }

    // A line ends at LF, CR, or CR LF, which the line-end normalization of XML treats as one line end.
    private static int[] ComputeLineStarts(string text)
    {
        var starts = new List<int> { 0 };
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (c == '\r' && i + 1 < text.Length && text[i + 1] == '\n')
            {
                i++;
                starts.Add(i + 1);
            }
            else if (c is '\n' or '\r')
            {
                starts.Add(i + 1);
            }
        }

        return [.. starts];
    }
}
