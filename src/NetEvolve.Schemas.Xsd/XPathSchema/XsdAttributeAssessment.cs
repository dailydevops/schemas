namespace NetEvolve.Schemas.Xsd.XPathSchema;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.Xsd.Attributes.Declarations;
using NetEvolve.Schemas.Xsd.ComplexTypes.Definitions;
using NetEvolve.Schemas.Xsd.Components;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Validation.Tree;

/// <summary>
/// The assessment of an attribute operand of <c>fn:xsd-validator</c>, on its own, without its element: no schema location hint is followed
/// and no <c>xsi:type</c> is read. The validator assesses elements, so the value goes through a stand-in element: as its attribute, where the
/// lax wildcard of <c>xs:anyType</c> finds the global declaration, or as its content, assessed against a type.
/// </summary>
internal static class XsdAttributeAssessment
{
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";

    internal static XPathXsdOutcome Validate(
        TreeValidator tree,
        XsdSchemaSet? schema,
        IXsdComponent? rootType,
        XPathXsdValidatorOptions options,
        XmlNode attribute,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();

        var names = attribute.Tree!.Names;
        var name = attribute.Name;
        var prefix = names.GetString(name.Prefix);
        var local = names.GetString(name.Local);
        var namespaceName = names.GetString(name.NamespaceUri);
        var value = attribute.StringValue;

        // The type of the value when it is assessed as content; null leaves it to the global declaration of the attribute.
        var type = options.Mode == XPathXsdMode.ByType ? rootType : null;
        var assessed = true;
        if (type is ComplexTypeDefinition)
        {
            return Invalid(options, "An attribute cannot have a complex type.", null);
        }

        if (options.Mode != XPathXsdMode.ByType)
        {
            var qname = new XPathQName(namespaceName, local);
            var declared =
                schema is not null && schema.TryGet(XsdComponentKind.AttributeDeclaration, qname, out var component)
                    ? component as AttributeDeclaration
                    : null;
            var declaration = declared ?? (schema is null ? null : XsdBuiltInAttributes.Find(schema.Version, qname));
            if (declaration is null)
            {
                if (options.Mode != XPathXsdMode.Lax)
                {
                    return Invalid(
                        options,
                        $"There is no global declaration of the attribute {local}.",
                        "cvc-attribute.1"
                    );
                }

                assessed = false;
            }
            else if (declared is null || string.Equals(namespaceName, XsiNamespace, StringComparison.Ordinal))
            {
                // The wildcard of the stand-in run does not know the implicit declarations, and an xsi attribute of the stand-in
                // element would control the assessment instead of being assessed.
                type = declaration.TypeDefinition;
            }
        }

        XmlDocumentTree? annotated = null;
        XsdAnnotatedResult? result = null;
        var issues = new List<XPathXsdIssue>();
        if (assessed)
        {
            var source = StandIn(attribute, prefix, local, namespaceName, value, type is not null);
            result = tree.ValidateLoaded(
                source.Document,
                null,
                false,
                type ?? ComplexTypeDefinition.AnyType,
                cancellationToken,
                detachElement: true
            );
            var valid = true;
            foreach (var issue in result.Result.Issues)
            {
                // IDREF resolution is a constraint of a whole document, which an attribute on its own is not.
                if (
                    issue.Severity != IssueSeverity.Error
                    || string.Equals(issue.Constraint, "cvc-id.1", StringComparison.Ordinal)
                )
                {
                    continue;
                }

                valid = false;
                if (options.ReturnErrorDetails)
                {
                    issues.Add(new XPathXsdIssue(issue.Message, issue.Constraint, null, 0, 0));
                }
            }

            if (!valid)
            {
                return new XPathXsdOutcome(false, null, default, issues);
            }

            annotated = result.Document;
        }

        if (!options.ReturnTypedNode)
        {
            return new XPathXsdOutcome(true, null, default, issues);
        }

        using var builder = new XmlTreeBuilder();
        builder.Attribute(Intern(builder.Names, prefix, local, namespaceName), value.AsSpan());
        var copy = builder.Complete();
        var target =
            annotated is null ? default
            : type is null ? annotated.Document.FirstAttribute
            : annotated.Document;

        return new XPathXsdOutcome(
            true,
            new XPathValidatedDocument(copy, new AttributeTypes(copy.Document, target, result)),
            copy.Document,
            issues
        );
    }

    private static XPathXsdOutcome Invalid(XPathXsdValidatorOptions options, string message, string? rule) =>
        new(false, null, default, options.ReturnErrorDetails ? [new XPathXsdIssue(message, rule, null, 0, 0)] : []);

    // The namespaces in scope on the owner element come along, because the prefix of a QName or NOTATION value needs them.
    private static XmlDocumentTree StandIn(
        XmlNode attribute,
        string prefix,
        string local,
        string namespaceName,
        string value,
        bool asContent
    )
    {
        using var builder = new XmlTreeBuilder();
        var element = Intern(builder.Names, string.Empty, "attribute", string.Empty);
        builder.StartElement(element, default);
        var owner = attribute.Parent;
        if (owner.Tree is { } tree)
        {
            for (var ns = owner.FirstNamespace; ns.Tree is not null; ns = ns.NextNamespace)
            {
                var bound = tree.Names.GetString(ns.Name.Local);
                if (!string.Equals(bound, "xml", StringComparison.Ordinal))
                {
                    builder.NamespaceDeclaration(builder.Names.Intern(bound), builder.Names.Intern(ns.StringValue));
                }
            }
        }

        if (asContent)
        {
            builder.Text(value.AsSpan(), XmlTextKind.Text);
        }
        else
        {
            builder.Attribute(Intern(builder.Names, prefix, local, namespaceName), value.AsSpan());
        }

        builder.EndElement(element);
        return builder.Complete();
    }

    private static XmlName Intern(XmlNameTable names, string prefix, string local, string namespaceName) =>
        names.Intern(prefix.AsSpan(), local.AsSpan(), namespaceName.AsSpan());

    // The types of the parentless attribute are those of the node of the stand-in run that carried its value.
    private sealed class AttributeTypes(XmlNode attribute, XmlNode target, IXPathTypedDocument? types)
        : IXPathTypedDocument
    {
        public bool TryGetTypeAnnotation(in XPathNode node, out XdmTypeId type)
        {
            if (Maps(in node, out var source))
            {
                return types!.TryGetTypeAnnotation(in source, out type);
            }

            type = node.TypeAnnotation;
            return false;
        }

        public bool TryGetTypedValue(in XPathNode node, out XdmSequence typedValue)
        {
            if (Maps(in node, out var source))
            {
                return types!.TryGetTypedValue(in source, out typedValue);
            }

            typedValue = XdmSequence.Empty;
            return false;
        }

        public bool HasTypedValue(in XPathNode node) =>
            !Maps(in node, out var source) || types!.HasTypedValue(in source);

        public bool IsNilled(in XPathNode node) => false;

        private bool Maps(in XPathNode node, out XPathNode source)
        {
            source = target.Tree is null ? default : new XPathNode(target);
            return target.Tree is not null && node.Node == attribute;
        }
    }
}
