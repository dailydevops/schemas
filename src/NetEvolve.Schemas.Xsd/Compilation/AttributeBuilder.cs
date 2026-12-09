namespace NetEvolve.Schemas.Xsd.Compilation;

using System;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Attributes.Declarations;
using NetEvolve.Schemas.Xsd.Contracts;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.SchemaDocuments;
using NetEvolve.Schemas.Xsd.SimpleTypes.Definitions;
using NetEvolve.Schemas.Xsd.TypeAlternatives;

/// <summary>
/// Builds attribute declarations (Structures 3.2.2) and attribute uses (3.5.2) from the syntax of an <c>attribute</c> element:
/// a global declaration, a local declaration, or a reference to a global declaration. The type is built first, so a declaration
/// may use a simple type that the document declares later.
/// </summary>
/// <remarks>
/// A declaration that violates <c>src-attribute</c> is not built; the issue is reported once and a use of it is left out, so
/// the type that holds it still is built and reports no second error.
/// </remarks>
internal sealed class AttributeBuilder : IComponentBuilder
{
    private readonly BuildContext _context;

    internal AttributeBuilder(BuildContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        _context = context;
    }

    /// <inheritdoc />
    public XsdComponentKind Kind => XsdComponentKind.AttributeDeclaration;

    /// <inheritdoc />
    /// <exception cref="NotSupportedException"><paramref name="element"/> is not the syntax of a top-level <c>attribute</c> of the build context.</exception>
    public IXsdComponent Build(ISchemaSyntaxElement element, IComponentRegistry registry, XsdIssueReporter reporter)
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(registry);
        ArgumentNullException.ThrowIfNull(reporter);

        return
            element is SchemaSyntaxNode node
            && _context.DefinitionOf(node) is { } definition
            && SyntaxValues.IsSchemaElement(node, "attribute")
            ? Ensure(definition) ?? throw new NotSupportedException("The attribute declaration has an error.")
            : throw new NotSupportedException("Only the syntax of a top-level attribute can be built.");
    }

    /// <summary>Builds the global attribute declaration of a definition once and registers it.</summary>
    /// <param name="definition">The definition.</param>
    /// <returns>The declaration, <see langword="null"/> when it has an error that was reported.</returns>
    internal AttributeDeclaration? Ensure(Definition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);

        if (definition.Component is null && !definition.IsFailed)
        {
            var declaration = Declare(definition.Node, definition.Unit, isGlobal: true);
            if (declaration is null)
            {
                definition.IsFailed = true;
            }
            else
            {
                definition.Component = declaration;
                _context.Registry.Add(declaration);
            }
        }

        return definition.Component as AttributeDeclaration;
    }

    /// <summary>Builds an attribute use: from a local declaration or from a reference to a global one.</summary>
    /// <param name="node">The <c>attribute</c> child of a type or an attribute group.</param>
    /// <param name="unit">The unit that holds it.</param>
    /// <returns>The use, <see langword="null"/> after an issue was reported.</returns>
    internal AttributeUse? BuildUse(SchemaSyntaxNode node, UnitScope unit)
    {
        ArgumentNullException.ThrowIfNull(node);
        ArgumentNullException.ThrowIfNull(unit);

        var constraint = ReadConstraint(node);
        var reference = node.FindAttribute("ref");
        AttributeDeclaration? declaration;
        if (reference is null)
        {
            declaration = Declare(node, unit, isGlobal: false);
        }
        else
        {
            if (
                node.FindAttribute("name") is not null
                || node.FindAttribute("type") is not null
                || node.FindAttribute("form") is not null
                || SyntaxValues.FindChild(node, "simpleType") is not null
            )
            {
                _context.Report(
                    XsdRuleCodes.SrcAttribute,
                    node.Location,
                    "An attribute with a ref must not have a name, type, form, or an anonymous type.",
                    "src-attribute.3.2"
                );
            }

            declaration = _context.ResolveAttribute(node, unit, reference);
        }

        if (declaration is null)
        {
            return null;
        }

        // The inheritable attribute of an attribute reference overrides that of the referenced declaration.
        var use = AttributeUse.Create(
            node.Location,
            ReadUse(node),
            declaration,
            constraint,
            _context.Reporter,
            reference is not null && node.FindAttribute("inheritable") is not null
                ? AttributeInheritance.IsInheritable(node)
                : null
        );
        if (use is not null)
        {
            _context.BuiltUses.Add(use);
        }

        return use;
    }

    private AttributeDeclaration? Declare(SchemaSyntaxNode node, UnitScope unit, bool isGlobal)
    {
        var name = node.FindAttribute("name");
        if (name is null || name.Length == 0)
        {
            _context.Report(
                XsdRuleCodes.SrcAttribute,
                node.Location,
                "An attribute declaration must have a name or a ref.",
                "src-attribute.3.1"
            );
            return null;
        }

        CheckRepresentation(node, isGlobal);
        var type = ReadType(node, unit);
        if (type is null)
        {
            return null;
        }

        var constraint = ReadConstraint(node);
        var inheritable = AttributeInheritance.IsInheritable(node);
        var declaration = isGlobal
            ? AttributeDeclaration.Global(
                name,
                unit.TargetNamespace,
                node.Location,
                type,
                constraint,
                _context.Reporter,
                inheritable
            )
            : AttributeDeclaration.Local(
                name,
                // The targetNamespace attribute (XSD 1.1) names the namespace and makes the attribute qualified in it; strict 1.0 never reaches here with it.
                node.FindAttribute("targetNamespace") ?? unit.TargetNamespace,
                node.FindAttribute("targetNamespace") is not null ? AttributeForm.Qualified : FormOf(node, unit.Root),
                node.Location,
                type,
                constraint,
                _context.Reporter,
                inheritable
            );
        // Deviation from the standard (RejectLocalAttributeInXsiNamespaceSchema): System.Xml.Schema applies no-xsi to the target namespace of the
        // schema document, although an unqualified local attribute has an absent target namespace.
        if (
            declaration is not null
            && !isGlobal
            && (_context.Deviations & XsdSystemXmlSchemaDeviations.RejectLocalAttributeInXsiNamespaceSchema) != 0
            && string.Equals(
                unit.TargetNamespace,
                "http://www.w3.org/2001/XMLSchema-instance",
                StringComparison.Ordinal
            )
        )
        {
            _context.Report(
                XsdRuleCodes.NoXsi,
                node.Location,
                "An attribute must not be in the XML Schema instance namespace."
            );
            declaration = null;
        }

        if (declaration is not null)
        {
            _context.BuiltAttributes.Add(declaration);
        }

        return declaration;
    }

    // The form of a local declaration: its own attribute, else the default of the schema (Structures 3.2.2).
    private static AttributeForm FormOf(SchemaSyntaxNode node, SchemaSyntaxNode root) =>
        string.Equals(
            node.FindAttribute("form") ?? root.FindAttribute("attributeFormDefault"),
            "qualified",
            StringComparison.Ordinal
        )
            ? AttributeForm.Qualified
            : AttributeForm.Unqualified;

    private void CheckRepresentation(SchemaSyntaxNode node, bool isGlobal)
    {
        if (isGlobal && (node.FindAttribute("form") is not null || node.FindAttribute("use") is not null))
        {
            _context.Report(
                XsdRuleCodes.SrcAttribute,
                node.Location,
                "A global attribute declaration must not have a form or a use attribute.",
                "src-attribute.3.2"
            );
        }

        if (node.FindAttribute("default") is not null && node.FindAttribute("fixed") is not null)
        {
            _context.Report(
                XsdRuleCodes.SrcAttribute,
                node.Location,
                "An attribute declaration must not have both default and fixed.",
                "src-attribute.1"
            );
        }

        if (
            _context.Version == XsdVersion.V11
            && node.FindAttribute("fixed") is not null
            && string.Equals(node.FindAttribute("use"), "prohibited", StringComparison.Ordinal)
        )
        {
            // XSD 1.1 withdraws the combination that XSD 1.0 accepts (bug 14245); the XSTS expects a schema error.
            _context.Report(
                XsdRuleCodes.SrcAttribute,
                node.Location,
                "An attribute use that is prohibited must not have a fixed attribute in XSD 1.1."
            );
        }
    }

    private SimpleTypeDefinition? ReadType(SchemaSyntaxNode node, UnitScope unit)
    {
        var lexical = node.FindAttribute("type");
        var inline = SyntaxValues.FindChild(node, "simpleType");
        if (lexical is not null && inline is not null)
        {
            _context.Report(
                XsdRuleCodes.SrcAttribute,
                node.Location,
                "An attribute declaration must not have both a type attribute and an anonymous type.",
                "src-attribute.4"
            );
        }

        if (lexical is null)
        {
            return inline is null ? _context.AnySimpleType() : _context.SimpleTypes.BuildAnonymous(inline, unit);
        }

        var type = _context.ResolveType(node, unit, lexical, node.Location);
        if (type is null)
        {
            return null;
        }

        var simple = _context.AsSimple(type);
        if (simple is null)
        {
            _context.Report(
                XsdRuleCodes.SrcAttribute,
                node.Location,
                "The type of an attribute must be a simple type.",
                "src-attribute"
            );
        }

        return simple;
    }

    private static AttributeValueConstraint ReadConstraint(SchemaSyntaxNode node)
    {
        var fixedValue = node.FindAttribute("fixed");
        if (fixedValue is not null)
        {
            return new AttributeValueConstraint(AttributeValueConstraintKind.Fixed, fixedValue);
        }

        var defaultValue = node.FindAttribute("default");
        return defaultValue is not null
            ? new AttributeValueConstraint(AttributeValueConstraintKind.Default, defaultValue)
            : default;
    }

    private static AttributeUseKind ReadUse(SchemaSyntaxNode node) =>
        node.FindAttribute("use") switch
        {
            "required" => AttributeUseKind.Required,
            "prohibited" => AttributeUseKind.Prohibited,
            _ => AttributeUseKind.Optional,
        };
}
