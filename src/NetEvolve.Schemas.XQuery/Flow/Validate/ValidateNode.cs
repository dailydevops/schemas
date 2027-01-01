namespace NetEvolve.Schemas.XQuery.Flow.Validate;

using System;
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
/// The validator of the host assembles the schema once for the call, with the imported schema only: the node asks for no schema document, no schema
/// location, no <c>xsi:schemaLocation</c> hint, and no resolver, so the expression reads nothing that the host did not hand in. A host without an assembling
/// validator cannot serve the expression, and the expression never returns an operand it did not validate: it is the error XQST0075.
/// </para>
/// <para>
/// Errors: XQTY0030 (the operand is not one document or element node), XQDY0061 (a document node without exactly one element child), XQDY0084 (strict mode and
/// the element has no top-level declaration, recognized by the rule <c>cvc-assess-elt.1</c>, which the validator reports for an undeclared root element only), XQDY0027 (any other invalidity), XQST0104
/// (the validator of the host does not define the type of <c>validate type</c>; it is raised when the expression runs, because the schema is known then).
/// </para>
/// </remarks>
internal sealed class ValidateNode : ExecutableNode
{
    private readonly ValidateMode _mode;
    private readonly XPathQName? _type;
    private readonly ExecutableNode _operand;
    private readonly SourceSpan _location;

    /// <summary>Initializes a new instance of the <see cref="ValidateNode"/> class.</summary>
    /// <param name="mode">The validation mode.</param>
    /// <param name="type">The expanded name of the type for <see cref="ValidateMode.ByType"/>.</param>
    /// <param name="operand">The operand.</param>
    /// <param name="location">The location of the expression in the query.</param>
    public ValidateNode(ValidateMode mode, XPathQName? type, ExecutableNode operand, SourceSpan location)
    {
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

        var options = new XPathXsdValidatorOptions
        {
            UseImportedSchema = true,
            Mode = _mode switch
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

        // No resolver: the validation never loads a schema document.
        var assembled = validator.Assemble(options, null, context.CancellationToken)
            ?? throw (
                _mode == ValidateMode.ByType
                    ? Error("XQST0104", "The type of the validate expression is not defined in the schema of the host.")
                    : Error(
                        "XQST0075",
                        "The validator of the host cannot assemble a schema, so a validate expression cannot be evaluated."
                    )
            );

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
