namespace NetEvolve.Schemas.XQuery.Syntax.Lexer;

using System;
using System.Collections.Generic;

/// <summary>The stack of lexer modes of a direct constructor. It is bounded: a push past the limit is refused, never grown.</summary>
internal sealed class XQueryModeStack
{
    private readonly int _limit;
    private readonly List<XQueryLexerMode> _modes = [];

    /// <summary>Initializes a new instance of the <see cref="XQueryModeStack"/> class.</summary>
    /// <param name="limit">The deepest nesting accepted.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="limit"/> is negative.</exception>
    public XQueryModeStack(int limit)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(limit);

        _limit = limit;
    }

    /// <summary>Gets the current mode; the base is <see cref="XQueryLexerMode.Operator"/>.</summary>
    public XQueryLexerMode Current => _modes.Count == 0 ? XQueryLexerMode.Operator : _modes[_modes.Count - 1];

    /// <summary>Gets the number of modes pushed above the base.</summary>
    public int Depth => _modes.Count;

    /// <summary>Pushes a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns><see langword="false"/> when the limit is reached.</returns>
    public bool TryPush(XQueryLexerMode mode)
    {
        if (_modes.Count >= _limit)
        {
            return false;
        }

        _modes.Add(mode);
        return true;
    }

    /// <summary>Pops the current mode; the base is never popped.</summary>
    /// <returns>The mode that was current.</returns>
    public XQueryLexerMode Pop()
    {
        if (_modes.Count == 0)
        {
            return XQueryLexerMode.Operator;
        }

        var mode = _modes[_modes.Count - 1];
        _modes.RemoveAt(_modes.Count - 1);
        return mode;
    }
}
