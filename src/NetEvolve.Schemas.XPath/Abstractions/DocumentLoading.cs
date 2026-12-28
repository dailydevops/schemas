namespace NetEvolve.Schemas.XPath.Abstractions;

using System;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Functions.Documents;

/// <summary>
/// The entry point of the document loader for the hosts of the XPath package: <c>fn:doc</c> and the <c>document()</c> function of
/// XSLT load through the same code, so that the resolver of the evaluation context, the document pool, and the options of a load are
/// the same for both and the same absolute URI under the same options is the same node.
/// </summary>
internal static class DocumentLoading
{
    /// <summary>Loads the document of an absolute reference under the options of the load, from the pool of the context.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <param name="reference">The reference; a relative one is unresolvable, because the loader holds no base URI.</param>
    /// <param name="loadOptions">The options of the load.</param>
    /// <param name="tree">The document when the result is <see langword="true"/>.</param>
    /// <param name="invalid"><see langword="true"/> when the load failed because the document is not valid against the schema.</param>
    /// <returns><see langword="true"/> when the document is loaded or was pooled; <see langword="false"/> for an invalid reference, a refusal of the resolver, a miss, or a document that the options cannot load.</returns>
    /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
    internal static bool TryLoad(
        XPathEvaluationContext context,
        string reference,
        XPathDocumentLoadOptions loadOptions,
        out XmlDocumentTree? tree,
        out bool invalid
    )
    {
        var status = DocumentFunction.Load(context, reference, null, XmlReaderOptions.Default, loadOptions, out tree);
        invalid = status == DocumentStatus.Invalid;
        return status == DocumentStatus.Loaded;
    }
}
