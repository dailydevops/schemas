namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using NetEvolve.Schemas.Schematron.Seams;

/// <summary>Builds problems positioned inside the text of an STX expression.</summary>
internal static class StxProblems
{
    /// <summary>Creates an invalid-expression problem at an offset of the text.</summary>
    /// <param name="text">The expression text.</param>
    /// <param name="start">The location of the first character of <paramref name="text"/>.</param>
    /// <param name="offset">The offset inside the text; it may point just past the end.</param>
    /// <param name="message">The message.</param>
    /// <returns>The problem.</returns>
    internal static SchematronProblem At(string text, DocumentLocation start, int offset, string message)
    {
        var line = start.Line;
        var column = start.Column;
        for (var i = 0; i < offset; i++)
        {
            if (i < text.Length && text[i] == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }

        return new SchematronProblem(
            SchematronDiagnosticCodes.ExpressionInvalid,
            message,
            new DocumentLocation(start.Source, line, column)
        );
    }
}
