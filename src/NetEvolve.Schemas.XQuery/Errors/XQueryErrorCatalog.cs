namespace NetEvolve.Schemas.XQuery.Errors;

using System.Collections.Generic;

/// <summary>
/// The catalog of the <c>XPST</c>, <c>XQST</c>, <c>XQDY</c>, and <c>XQTY</c> codes this package raises (XQuery 1.0, appendix F). The
/// <c>XPDY</c> and <c>FO</c> families belong to the XPath package and its function library. Codes the XPath package raises for
/// the expression grammar, such as <c>XPST0008</c>, are not repeated here.
/// </summary>
/// <remarks>The list is sorted by code; each slice that raises a new code adds its entry here, in its own work package.</remarks>
internal static class XQueryErrorCatalog
{
    /// <summary>Gets the entries, sorted by code.</summary>
    public static IReadOnlyList<XQueryErrorEntry> All { get; } =
    [
        new("XPST0001", "The static context component that is needed is absent."),
        new("XPST0003", "The query is not valid against the grammar."),
        new("XPST0005", "A static type is the empty sequence where a type is required."),
        new("XPST0008", "A name is not defined in the static context."),
        new("XPST0010", "An axis is not supported."),
        new("XPST0017", "A function call matches no function signature."),
        new("XPST0051", "A name in a type is not an atomic type."),
        new("XPST0081", "A prefix of a name is not bound to a namespace."),
        new("XPST0083", "A value of a pragma or option is not valid."),
        new("XQDY0025", "Two attributes of an element have the same name."),
        new("XQDY0026", "The content of a processing instruction contains the string '?>'."),
        new("XQDY0027", "The root of a validated node is not an element or a document."),
        new("XQDY0041", "The name of a processing instruction is not an NCName."),
        new("XQDY0044", "The name of a computed attribute is xmlns or has the namespace of xmlns."),
        new("XQDY0052", "The validation of a node failed."),
        new("XQDY0061", "The operand of a validate expression is not a document or an element."),
        new("XQDY0064", "The name of a processing instruction is 'xml' in any case."),
        new("XQDY0072", "The content of a comment contains '--' or ends with '-'."),
        new("XQDY0074", "The name of a computed element or attribute is not a QName."),
        new("XQDY0084", "The root element of a validated document has no declaration."),
        new("XQDY0091", "An xml:id attribute has a value that is not an NCName."),
        new("XQDY0092", "An xml:space attribute has a value other than default or preserve."),
        new("XQDY0096", "The name of a computed element has the namespace of xmlns or the prefix xmlns."),
        new("XQST0009", "The processor does not support the schema import feature."),
        new("XQST0016", "The processor does not support the module feature."),
        new("XQST0022", "The value of a namespace declaration attribute is not a literal."),
        new("XQST0031", "The version declaration names a version the processor does not support."),
        new("XQST0032", "The prolog declares the base URI more than once."),
        new("XQST0033", "A module declares the same namespace prefix more than once."),
        new("XQST0034", "Two functions of the same name and arity are declared."),
        new("XQST0038", "The prolog declares the default collation more than once."),
        new("XQST0039", "A function declaration has two parameters of the same name."),
        new("XQST0040", "A direct element constructor has two attributes of the same name."),
        new("XQST0045", "A function is declared in a namespace that is reserved."),
        new("XQST0046", "A URI literal is not a valid URI."),
        new("XQST0047", "Two module imports name the same target namespace."),
        new("XQST0048", "A function or variable of a library module is not in its target namespace."),
        new("XQST0049", "Two global variables of the same name are declared."),
        new("XQST0054", "A global variable depends on itself."),
        new("XQST0055", "The prolog declares copy-namespaces more than once."),
        new("XQST0057", "A schema import binds a prefix to the empty namespace."),
        new("XQST0058", "Two schema imports name the same target namespace."),
        new("XQST0059", "A schema or module for an import cannot be found."),
        new("XQST0060", "A function declaration has a name in no namespace."),
        new("XQST0065", "The prolog declares the ordering mode more than once."),
        new("XQST0066", "The prolog declares a default element or function namespace more than once."),
        new("XQST0067", "The prolog declares the construction mode more than once."),
        new("XQST0068", "The prolog declares the boundary-space policy more than once."),
        new("XQST0069", "The prolog declares the empty order more than once."),
        new("XQST0070", "A declaration binds the prefix xml or xmlns, or the namespace of xml."),
        new("XQST0071", "A direct element constructor has two namespace declarations of the same prefix."),
        new("XQST0075", "The processor does not support the validation feature."),
        new("XQST0076", "A collation of an order by clause is not known."),
        new("XQST0079", "An extension expression has no pragma the processor knows and no expression."),
        new("XQST0085", "A namespace declaration of a constructor binds a prefix to the empty namespace."),
        new("XQST0087", "The encoding name of the version declaration is not an EncName."),
        new("XQST0088", "A module import names the empty target namespace."),
        new("XQST0089", "A for variable and its positional variable have the same name."),
        new("XQST0090", "A character reference names a character that XML does not allow."),
        new("XQST0093", "A module imports itself, directly or through other modules."),
        new("XQTY0024", "An attribute node follows a node that is not an attribute in element content."),
        new("XQTY0030", "The operand of a validate expression is not a single node."),
        new("XQTY0086", "A typed value of a copied node is a namespace-sensitive type under strict copy-namespaces."),
    ];
}
