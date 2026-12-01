namespace NetEvolve.Schemas.Xml.Dtd.Declarations;

/// <summary>
/// Turns an index in one text of the declaration parser (the internal subset, an external entity, or the replacement text of
/// an internal parameter entity) into a <see cref="DocumentLocation"/> (design #122, D2). The parser asks for indices in
/// increasing order, so the cursor counts line ends incrementally and the work stays linear in the length of the text. The
/// instance also identifies its text: two positions are in the same replacement text exactly when they share the cursor
/// (Proper Declaration/PE Nesting, Proper Group/PE Nesting, Proper Conditional Section/PE Nesting).
/// </summary>
internal sealed class DtdTextCursor
{
    private readonly string? _source;
    private readonly bool _pinned;
    private int _line;
    private int _column;
    private int _index;

    /// <summary>Initializes a new instance of the <see cref="DtdTextCursor"/> class.</summary>
    /// <param name="source">The URI of the entity that holds the text, <see langword="null"/> when unknown.</param>
    /// <param name="line">The line of the first character.</param>
    /// <param name="column">The column of the first character.</param>
    /// <param name="pinned"><see langword="true"/> when every index maps to the one location, for the replacement text of an internal entity, which has no position of its own.</param>
    internal DtdTextCursor(string? source, int line, int column, bool pinned = false)
    {
        _source = source;
        _line = line;
        _column = column;
        _pinned = pinned;
    }

    /// <summary>Gets the location of an index.</summary>
    /// <param name="text">The text; the same instance as in the previous call unless <see cref="Restart"/> ran.</param>
    /// <param name="index">The index, not smaller than the one of the previous call.</param>
    /// <returns>The location.</returns>
    internal DocumentLocation Locate(string text, int index)
    {
        if (!_pinned)
        {
            for (; _index < index && _index < text.Length; _index++)
            {
                var c = text[_index];
                if (c == '\n' || (c == '\r' && (_index + 1 >= text.Length || text[_index + 1] != '\n')))
                {
                    _line++;
                    _column = 1;
                }
                else if (c != '\r')
                {
                    _column++;
                }
            }
        }

        return new DocumentLocation(_source, _line, _column);
    }

    /// <summary>Makes the next call count from the start of a text that continues at the current location, after the window of a streamed entity was refilled.</summary>
    internal void Restart() => _index = 0;
}
