namespace NetEvolve.Schemas.XQuery.Syntax.Lexer;

using System;

/// <summary>The stack of lexer modes of a direct constructor. It is bounded: a push past the limit is refused, never grown.</summary>
internal sealed class XQueryModeStack
{
    /// <summary>Initializes a new instance of the <see cref="XQueryModeStack"/> class.</summary>
    /// <param name="limit">The deepest nesting accepted.</param>
    public XQueryModeStack(int limit) => throw new NotImplementedException();

    /// <summary>Gets the current mode; the base is <see cref="XQueryLexerMode.Operator"/>.</summary>
    public XQueryLexerMode Current => throw new NotImplementedException();

    /// <summary>Gets the number of modes pushed above the base.</summary>
    public int Depth => throw new NotImplementedException();

    /// <summary>Pushes a mode.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns><see langword="false"/> when the limit is reached.</returns>
    public bool TryPush(XQueryLexerMode mode) => throw new NotImplementedException();

    /// <summary>Pops the current mode; the base is never popped.</summary>
    /// <returns>The mode that was current.</returns>
    public XQueryLexerMode Pop() => throw new NotImplementedException();
}
