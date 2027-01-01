namespace NetEvolve.Schemas.XQuery.Flow.Validate;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Errors;

/// <summary>
/// The executable form of a validate expression: the operand must be one document or element node, which the validator of the host assesses, and the result
/// is the annotated copy of it. The copy is a tree of its own, so the operand stays untyped, and the types of the copy are registered, so that <c>fn:id</c>,
/// <c>fn:idref</c>, and <c>fn:element-with-id</c> read the ID and IDREF types of the schema.
/// </summary>
/// <remarks>
/// <para>
/// The schema is the one of the <c>import schema</c> declarations of the query when it has any: the documents that the host resolver returned, compiled together by
/// the validator of the host, and nothing else, so the imports replace the schema of the validator for the expression. A query without an import uses the
/// schema of the validator. The node asks for no schema document, no schema location, no <c>xsi:schemaLocation</c> hint, and no resolver: an imported document
/// that includes or imports another one has that request denied, so the schema is compiled without the named document (nested includes wait for the library module
/// slice), and the expression reads nothing that the host did not hand in. A host without an assembling validator cannot serve the expression, and the expression never returns an operand it did not
/// validate: it is the error XQST0075.
/// </para>
/// <para>
/// Errors: XQTY0030 (the operand is not one document or element node), XQDY0061 (a document node without exactly one element child), XQDY0084 (strict mode and
/// the element has no top-level declaration, recognized by the rule <c>cvc-assess-elt.1</c>, which the validator reports for an undeclared root element only), XQDY0027 (any other invalidity), XQST0104
/// (the schema in use does not define the type of <c>validate type</c>), XQST0059 (an imported document is not a schema for its namespace, or cannot be compiled on its own); the last two are raised when the expression runs, because the schema is known then.
/// The schema is compiled for each evaluation of the expression; there is no cache.
/// </para>
/// </remarks>
internal sealed class ValidateNode : ExecutableNode
{
    private readonly ValidateMode _mode;
    private readonly XPathQName? _type;
    private readonly ExecutableNode _operand;
    private readonly SourceSpan _location;
    private readonly ImportedSchemas _imports;

    /// <summary>Initializes a new instance of the <see cref="ValidateNode"/> class.</summary>
    /// <param name="mode">The validation mode.</param>
    /// <param name="type">The expanded name of the type for <see cref="ValidateMode.ByType"/>.</param>
    /// <param name="operand">The operand.</param>
    /// <param name="location">The location of the expression in the query.</param>
    /// <param name="imports">The documents of the <c>import schema</c> declarations of the module; empty for a query without one.</param>
    public ValidateNode(
        ValidateMode mode,
        XPathQName? type,
        ExecutableNode operand,
        SourceSpan location,
        ImportedSchemas imports
    )
    {
        _imports = imports;
        _mode = mode;
        _type = type;
        _operand = operand;
        _location = location;
    }

    /// <inheritdoc />
    public override XdmSequence Evaluate(XPathEvaluationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var validator =
            context.Host.ExpressionValidator as IXPathSchemaAssemblingValidator
            ?? throw Error(
                "XQST0075",
                "The host has no validator that can assemble a schema, so a validate expression cannot be evaluated."
            );

        var operand = _operand.Evaluate(context);
        if (operand.Count != 1 || !operand[0].TryGetNode(out var node) || !IsValidated(node.Kind))
        {
            throw Error(
                "XQTY0030",
                "The operand of a validate expression must be exactly one document or element node."
            );
        }

        if (node.Kind == XdmNodeKind.Document && !HasOneElement(node.Node))
        {
            throw Error(
                "XQDY0061",
                "The children of a document node that is validated must be exactly one element and any number of comments and processing instructions."
            );
        }

        foreach (var document in _imports.Documents)
        {
            if (!document.MatchesImport)
            {
                throw Error("XQST0059", "An imported document is not a schema for the target namespace of its import.");
            }
        }

        var imported = _imports.Documents.Count > 0;
        var options = Options(_mode, imported);

        // The schema that was compiled for the types of the query is the one to validate with when it is the validator of the host that runs the query: the types
        // of the nodes it returns are then the ones the sequence types of the query are bound to. Otherwise the schema is assembled here, as without the opt-in.
        // No resolver: the validation never loads a schema document.
        var assembled =
            _imports.Compiled is { } compiled && ReferenceEquals(_imports.TypeValidator, validator)
                ? compiled.ForOptions(options)
                    ?? throw Error(
                        "XQST0104",
                        "The type of the validate expression is not defined in the imported schemas."
                    )
                : validator.Assemble(options, null, context.CancellationToken) ?? throw Unassembled(validator, context);

        context.CancellationToken.ThrowIfCancellationRequested();
        var outcome = assembled.Validate(node.Node, context.CancellationToken);
        if (!outcome.IsValid)
        {
            throw _mode == ValidateMode.Strict && IsUndeclaredRoot(outcome)
                ? Error("XQDY0084", "The element has no top-level element declaration in the schema of the host.")
                : Error("XQDY0027", "The validation of the operand of the validate expression did not succeed.");
        }

        if (outcome.Typed is not { } typed)
        {
            throw Error(
                "XQST0075",
                "The validator of the host returned no typed node, so a validate expression cannot be evaluated."
            );
        }

        ValidatedTreeAnnotationSource.Register(typed);
        return XdmSequence.Create(XdmItem.FromNode(new XPathNode(outcome.TypedRoot)));
    }

    // The options of one assembly. With imports the schema of the query is compiled on its own, with the documents the host resolver returned: the schema of the
    // validator is left out, which keeps the requests for a document that an import names away from every resolver of the host.
    private XPathXsdValidatorOptions Options(ValidateMode mode, bool imported)
    {
        var schemas = new List<XPathXsdSchemaDocument>(_imports.Documents.Count);
        foreach (var document in _imports.Documents)
        {
            schemas.Add(new XPathXsdSchemaDocument(document.Text, null));
        }

        return new XPathXsdValidatorOptions
        {
            UseImportedSchema = !imported,
            Schemas = schemas,
            Mode = mode switch
            {
                ValidateMode.Lax => XPathXsdMode.Lax,
                ValidateMode.ByType => XPathXsdMode.ByType,
                _ => XPathXsdMode.Strict,
            },
            TypeNamespace = _type?.NamespaceName,
            TypeLocalName = _type?.LocalName,
            ReturnTypedNode = true,
            ReturnErrorDetails = true,
        };
    }

    // The validator answers null both for a schema that cannot be assembled and for a type that the schema does not define.
    private XPathException Unassembled(IXPathSchemaAssemblingValidator validator, XPathEvaluationContext context)
    {
        if (_imports.Documents.Count == 0)
        {
            return _mode == ValidateMode.ByType
                ? Error("XQST0104", "The type of the validate expression is not defined in the schema of the host.")
                : Error(
                    "XQST0075",
                    "The validator of the host cannot assemble a schema, so a validate expression cannot be evaluated."
                );
        }

        // The same schema in lax mode tells a missing type from documents that cannot be compiled.
        if (
            _mode == ValidateMode.ByType
            && validator.Assemble(Options(ValidateMode.Lax, true), null, context.CancellationToken) is not null
        )
        {
            return Error("XQST0104", "The type of the validate expression is not defined in the imported schemas.");
        }

        return Error("XQST0059", "The imported schema documents cannot be compiled on their own.");
    }

    private static bool IsValidated(XdmNodeKind kind) => kind is XdmNodeKind.Document or XdmNodeKind.Element;

    private static bool IsUndeclaredRoot(XPathXsdOutcome outcome) =>
        outcome.Issues.Count > 0 && string.Equals(outcome.Issues[0].Rule, "cvc-assess-elt.1", StringComparison.Ordinal);

    // The children are exactly one element and any number of comments and processing instructions.
    private static bool HasOneElement(XmlNode document)
    {
        var elements = 0;
        for (var child = document.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            switch (child.Kind)
            {
                case XmlNodeKind.Element:
                    elements++;
                    break;
                case XmlNodeKind.Comment:
                case XmlNodeKind.ProcessingInstruction:
                    break;
                default:
                    return false;
            }
        }

        return elements == 1;
    }

    private XPathException Error(string code, string message) =>
        XQueryErrors.CreateException(code, message, _location.Offset, _location.Length);
}
