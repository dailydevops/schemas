namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The signal channel of one running <c>xsl:iterate</c> (XSLT 3.0 section 8.1): <c>xsl:break</c> and <c>xsl:next-iteration</c> sit in
/// tail position of the body, so they run last and leave their request here for the loop to read after the body returned. The new
/// parameter values of <c>xsl:next-iteration</c> are evaluated together before any of them is bound.
/// </summary>
internal sealed class XsltIteration
{
    internal XsltIteration(int parameterCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(parameterCount, 0);

        Values = new XdmSequence[parameterCount];
        Supplied = new bool[parameterCount];
    }

    /// <summary>Gets the new values of the parameters, by parameter index.</summary>
    internal XdmSequence[] Values { get; }

    /// <summary>Gets which parameters the last <c>xsl:next-iteration</c> supplied.</summary>
    internal bool[] Supplied { get; }

    /// <summary>Gets or sets a value indicating whether <c>xsl:break</c> ran in the current iteration.</summary>
    internal bool Broke { get; set; }

    /// <summary>Forgets the requests of the last iteration.</summary>
    internal void Reset()
    {
        Array.Clear(Supplied, 0, Supplied.Length);
        Broke = false;
    }
}
