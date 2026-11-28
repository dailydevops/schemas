namespace NetEvolve.Schemas.Schematron.Xslt.Whitespace;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>
/// The compiled form of an <c>xsl:strip-space</c> or <c>xsl:preserve-space</c> declaration: its name tests. It does nothing when
/// executed, because a declaration produces no output; the module compiler merges it into the <see cref="XsltWhitespaceTable"/>.
/// </summary>
internal sealed class XsltWhitespaceDeclaration : XsltExecutable
{
    internal XsltWhitespaceDeclaration(bool strip, IReadOnlyList<XsltWhitespaceTest> tests)
    {
        ArgumentNullException.ThrowIfNull(tests);

        Strip = strip;
        Tests = tests;
    }

    /// <summary>Gets a value indicating whether the declaration is <c>xsl:strip-space</c>; otherwise it is <c>xsl:preserve-space</c>.</summary>
    internal bool Strip { get; }

    /// <summary>Gets the name tests of the <c>elements</c> attribute.</summary>
    internal IReadOnlyList<XsltWhitespaceTest> Tests { get; }

    /// <inheritdoc />
    internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(sink);

        return QueryStatus.Ok;
    }
}
