#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the XPath integration (design #52, phase 4)

namespace NetEvolve.Schemas.Xsd;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd.Validation.Assembly;

/// <summary>Schema-aware XPath over a compiled XSD: the schema as an <see cref="IXPathSchemaProvider"/> and a validate-then-query helper.</summary>
/// <remarks>
/// Limitations: the provider exposes named simple types only; <see cref="ValidateAndQuery"/> does not hand the annotated tree to the evaluation yet (#2306), so
/// the query sees an untyped tree and uses the provider for <c>cast as</c>, <c>castable as</c>, <c>instance of</c>, and constructor functions.
/// </remarks>
public static class XsdXPathExtensions
{
    /// <summary>Gets the simple types of the schema of a validator as an XPath schema provider.</summary>
    /// <param name="validator">The validator.</param>
    /// <returns>The provider; every call for the same validator returns the same instance. Register it with <see cref="XPathStaticContext.Builder.WithSchemaProvider"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="validator"/> is <see langword="null"/> or not a validator that <c>SchemaValidator.ForXsd()</c> built.</exception>
    public static IXPathSchemaProvider ToXPathSchemaProvider(this IXsdValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);

        var own = validator as XsdValidator;
        ArgumentNullException.ThrowIfNull(own, nameof(validator));

        return own.XPathSchemaProvider;
    }

    /// <summary>Gets a validator as the validator of the documents that <c>fn:doc</c> loads with an <c>xsd-validation</c> option.</summary>
    /// <param name="validator">The validator.</param>
    /// <returns>The document validator; every call for the same validator returns the same instance. Assign it to <see cref="XPathHostSlots.DocumentValidator"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="validator"/> is <see langword="null"/> or not a validator that <c>SchemaValidator.ForXsd()</c> built.</exception>
    public static IXPathDocumentValidator ToXPathDocumentValidator(this IXsdValidator validator)
    {
        ArgumentNullException.ThrowIfNull(validator);

        var own = validator as XsdValidator;
        ArgumentNullException.ThrowIfNull(own, nameof(validator));

        return own.XPathDocumentValidator;
    }

    /// <summary>Validates a document and, when it is valid, evaluates an XPath expression against the annotated tree with the schema registered.</summary>
    /// <param name="validator">The validator.</param>
    /// <param name="document">The document to validate; it is not modified.</param>
    /// <param name="expression">The XPath 2.0 expression; the context item is the document node.</param>
    /// <param name="context">The static context for namespace prefixes and the like, <see langword="null"/> for the default; its schema provider is replaced by that of the validator.</param>
    /// <param name="cancellationToken">A token to cancel the run.</param>
    /// <returns>The validation result and the value; an invalid instance is not queried.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="validator"/>, <paramref name="document"/>, or <paramref name="expression"/> is <see langword="null"/>.</exception>
    /// <exception cref="NetEvolve.Schemas.XPath.Errors.XPathException">The expression has a static or dynamic error.</exception>
    /// <exception cref="OperationCanceledException">The token was canceled.</exception>
    public static XsdQueryResult ValidateAndQuery(
        this IXsdValidator validator,
        XmlTree document,
        string expression,
        XPathStaticContext? context = null,
        CancellationToken cancellationToken = default
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(expression);

        var provider = validator.ToXPathSchemaProvider();
        var validation = validator.ValidateTree(document, cancellationToken);
        if (!validation.Result.IsValid)
        {
            return new XsdQueryResult(validation, XdmSequence.Empty, false);
        }

        var compiled = XPathExpression.Compile(
            expression,
            (context ?? XPathStaticContext.Default).ToBuilder().WithSchemaProvider(provider).Build()
        );
        using var evaluation = new XPathEvaluationContext { CancellationToken = cancellationToken };
        evaluation.SetContextItem(XdmItem.FromNode(new XPathNode(validation.Document.Document)));
        return new XsdQueryResult(validation, compiled.Evaluate(evaluation), true);
    }
}
