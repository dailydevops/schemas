namespace NetEvolve.Schemas.XPath.Syntax.Parser;

using System;

/// <summary>
/// A host language front end whose string literals hold more than doubled quotes (XQuery 1.0, section 3.1.1: entity and character
/// references): the parser asks it for the value of a literal it reads itself, such as the one of a kind test.
/// </summary>
internal interface IDecodesStringLiterals
{
    /// <summary>Decodes a string literal.</summary>
    /// <param name="literal">The literal with its quotes, as it stands in the text.</param>
    /// <param name="offset">The offset of the literal in the text.</param>
    /// <returns>The value.</returns>
    string DecodeStringLiteral(ReadOnlySpan<char> literal, int offset);
}
