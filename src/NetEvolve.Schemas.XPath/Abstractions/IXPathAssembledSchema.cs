namespace NetEvolve.Schemas.XPath.Abstractions;

using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;

/// <summary>A schema that <see cref="IXPathSchemaAssemblingValidator.Assemble"/> assembled.</summary>
internal interface IXPathAssembledSchema
{
    /// <summary>Validates a document node or an element node, and the subtree below it, or an attribute node on its own.</summary>
    /// <param name="node">The node.</param>
    /// <param name="cancellationToken">The token of the evaluation.</param>
    /// <returns>The outcome.</returns>
    XPathXsdOutcome Validate(XmlNode node, CancellationToken cancellationToken);
}
