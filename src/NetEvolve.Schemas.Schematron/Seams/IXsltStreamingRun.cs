namespace NetEvolve.Schemas.Schematron.Seams;

using System;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;

/// <summary>What a run offers to a streamed <c>xsl:source-document</c>: the resolver stream of a document, under the limits of the run.</summary>
internal interface IXsltStreamingRun
{
    /// <summary>Gets the limits of the validator.</summary>
    ValidationLimits Limits { get; }

    /// <summary>Gets the filter that the run applies to every document it loads (<c>xsl:strip-space</c>).</summary>
    Func<XmlDocumentTree, XmlDocumentTree>? DocumentFilter { get; }

    /// <summary>
    /// Opens a document through the resolver. The read counts against <c>MaxExternalResources</c> and does not enter the document pool.
    /// </summary>
    /// <param name="uri">The absolute URI.</param>
    /// <param name="location">The location of the instruction.</param>
    /// <param name="result">The found resource, which the caller disposes.</param>
    /// <param name="problem">Why the document is not available.</param>
    /// <returns><see langword="true"/> when the resource was found.</returns>
    bool TryOpenDocument(
        string uri,
        DocumentLocation location,
        out ResourceResult result,
        out SchematronProblem problem
    );
}
