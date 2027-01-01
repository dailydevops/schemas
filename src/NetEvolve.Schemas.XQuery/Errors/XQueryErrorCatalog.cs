namespace NetEvolve.Schemas.XQuery.Errors;

using System.Collections.Generic;

/// <summary>
/// The catalog of the <c>XPST</c>, <c>XQST</c>, <c>XQDY</c>, and <c>XQTY</c> codes this package raises (XQuery 1.0, appendix F, and the codes of
/// XQuery 3.0 that the language levels of the package add as they are implemented, such as <c>XQDY0101</c> and <c>XQDY0102</c>). The
/// <c>XPDY</c>, <c>XPTY</c>, and <c>FO</c> families belong to the XPath package and its function library.
/// </summary>
/// <remarks>
/// The list is every code of those four families in XQuery 1.0 (Second Edition), appendix F, except the ones the specification marks
/// as not currently used, sorted by code, and the XQuery 3.0 codes that a slice has added. The descriptions follow the first sentence of the
/// specification. A slice that raises a code of XQuery 3.0 adds its entry.
/// </remarks>
internal static class XQueryErrorCatalog
{
    /// <summary>Gets the entries, sorted by code.</summary>
    public static IReadOnlyList<XQueryErrorEntry> All { get; } =
    [
        new(
            "XPST0001",
            "Analysis of an expression relies on some component of the static context that has not been assigned a value."
        ),
        new("XPST0003", "An expression is not a valid instance of the grammar defined in A.1 EBNF."),
        new(
            "XPST0005",
            "During the analysis phase, it is a static error if the static type assigned to an expression other than the expression () or data(()) is empty-sequence()."
        ),
        new(
            "XPST0008",
            "An expression refers to an element name, attribute name, schema type name, namespace prefix, or variable name that is not defined in the static context, except for an ElementName in an ElementTest or an AttributeName in an AttributeTest."
        ),
        new("XPST0010", "It encounters a reference to an axis that it does not support."),
        new(
            "XPST0017",
            "The expanded QName and number of arguments in a function call do not match the name and arity of a function signature in the static context."
        ),
        new(
            "XPST0051",
            "A QName that is used as an AtomicType in a SequenceType is not defined in the in-scope schema types as an atomic type."
        ),
        new("XPST0080", "The target type of a cast or castable expression is xs:NOTATION or xs:anyAtomicType."),
        new(
            "XPST0081",
            "A QName used in a query contains a namespace prefix that cannot be expanded into a namespace URI by using the statically known namespaces."
        ),
        new(
            "XQDY0025",
            "Any attribute of a constructed element does not have a name that is distinct from the names of all other attributes of the constructed element."
        ),
        new(
            "XQDY0026",
            "The result of the content expression of a computed processing instruction constructor contains the string \"?>\"."
        ),
        new(
            "XQDY0027",
            "In a validate expression, it is a dynamic error if the root element information item in the PSVI resulting from validation does not have the expected validity property: valid if validation mode is strict, or either valid or notKnown if validation mode is lax."
        ),
        new(
            "XQDY0041",
            "The value of the name expression in a computed processing instruction constructor cannot be cast to the type xs:NCName."
        ),
        new(
            "XQDY0044",
            "The node-name of a node constructed by a computed attribute constructor has any of the following properties: Its namespace prefix is xmlns."
        ),
        new(
            "XQDY0061",
            "The operand of a validate expression is a document node whose children do not consist of exactly one element node and zero or more comment and processing instruction nodes, in any order."
        ),
        new(
            "XQDY0064",
            "The value of the name expression in a computed processing instruction constructor is equal to \"XML\" (in any combination of upper and lower case)."
        ),
        new(
            "XQDY0072",
            "The result of the content expression of a computed comment constructor contains two adjacent hyphens or ends with a hyphen."
        ),
        new(
            "XQDY0074",
            "The value of the name expression in a computed element or attribute constructor cannot be converted to an expanded QName (for example, because it contains a namespace prefix not found in statically known namespaces.)"
        ),
        new(
            "XQDY0084",
            "The element validated by a validate statement does not have a top-level element declaration in the in-scope element declarations, if validation mode is strict."
        ),
        new(
            "XQDY0091",
            "An implementation MAY raise a dynamic error if an xml:id error, as defined in [XML ID], is encountered during construction of an attribute named xml:id."
        ),
        new(
            "XQDY0092",
            "An implementation MAY raise a dynamic error if a constructed attribute named xml:space has a value other than preserve or default."
        ),
        new(
            "XQDY0096",
            "The node-name of a node constructed by a computed element constructor has any of the following properties: Its namespace prefix is xmlns."
        ),
        new(
            "XQDY0101",
            "A computed namespace constructor attempts to bind the prefix xmlns, the prefix xml to another namespace, a reserved namespace URI, or a prefix to a zero-length namespace URI."
        ),
        new(
            "XQDY0102",
            "The namespace bindings of a constructed element conflict: a prefix is bound to two namespace URIs, or a default namespace is bound on an element whose name is in no namespace."
        ),
        new(
            "XQST0009",
            "An implementation that does not support the Schema Import Feature must raise a static error if a Prolog contains a schema import."
        ),
        new(
            "XQST0012",
            "The set of definitions contained in all schemas imported by a Prolog do not satisfy the conditions for schema validity specified in Sections 3 and 5 of [XML Schema] Part 1--i.e., each definition must be valid, complete, and unique."
        ),
        new("XQST0013", "An implementation recognizes a pragma but determines that its content is invalid."),
        new(
            "XQST0016",
            "An implementation that does not support the Module Feature raises a static error if it encounters a module declaration or a module import."
        ),
        new("XQST0022", "The value of a namespace declaration attribute is not a URILiteral."),
        new(
            "XQST0031",
            "The version number specified in a version declaration is not supported by the implementation."
        ),
        new("XQST0032", "A Prolog contains more than one base URI declaration."),
        new("XQST0033", "A module contains multiple bindings for the same namespace prefix."),
        new(
            "XQST0034",
            "Multiple functions declared or imported by a module have the same number of arguments and their expanded QNames are equal (as defined by the eq operator)."
        ),
        new(
            "XQST0035",
            "Import two schema components that both define the same name in the same symbol space and in the same scope."
        ),
        new(
            "XQST0036",
            "Import a module if the in-scope schema definitions of the importing module do not include all of the following: An in-scope schema type for each type-name that appears: in the type of a variable that is declared in the imported module and referenced in the importing module, OR in a parameter-type or result-type of a function that is declared in the imported module and referenced in the importing module."
        ),
        new(
            "XQST0038",
            "A Prolog contains more than one default collation declaration, or the value specified by a default collation declaration is not present in statically known collations."
        ),
        new("XQST0039", "A function declaration to have more than one parameter with the same name."),
        new(
            "XQST0040",
            "The attributes specified by a direct element constructor do not have distinct expanded QNames."
        ),
        new(
            "XQST0045",
            "The function name in a function declaration is in one of the following namespaces: http://www.w3.org/XML/1998/namespace, http://www.w3.org/2001/XMLSchema, http://www.w3.org/2001/XMLSchema-instance, http://www.w3.org/2005/xpath-functions."
        ),
        new(
            "XQST0046",
            "An implementation MAY raise a static error if the value of a URILiteral is of nonzero length and is not in the lexical space of xs:anyURI."
        ),
        new("XQST0047", "Multiple module imports in the same Prolog specify the same target namespace."),
        new(
            "XQST0048",
            "A function or variable declared in a library module is not in the target namespace of the library module."
        ),
        new(
            "XQST0049",
            "Two or more variables declared or imported by a module have equal expanded QNames (as defined by the eq operator.)"
        ),
        new("XQST0054", "A variable depends on itself."),
        new("XQST0055", "A Prolog contains more than one copy-namespaces declaration."),
        new(
            "XQST0057",
            "A schema import binds a namespace prefix but does not specify a target namespace other than a zero-length string."
        ),
        new("XQST0058", "Multiple schema imports specify the same target namespace."),
        new(
            "XQST0059",
            "An implementation is unable to process a schema or module import by finding a schema or module with the specified target namespace."
        ),
        new(
            "XQST0060",
            "The name of a function in a function declaration is not in a namespace (expanded QName has a null namespace URI)."
        ),
        new("XQST0065", "A Prolog contains more than one ordering mode declaration."),
        new(
            "XQST0066",
            "A Prolog contains more than one default element/type namespace declaration, or more than one default function namespace declaration."
        ),
        new("XQST0067", "A Prolog contains more than one construction declaration."),
        new("XQST0068", "A Prolog contains more than one boundary-space declaration."),
        new("XQST0069", "A Prolog contains more than one empty order declaration."),
        new(
            "XQST0070",
            "One of the predefined prefixes xml or xmlns appears in a namespace declaration, or if any of the following conditions is statically detected in any expression or declaration: The prefix xml is bound to some namespace URI other than http://www.w3.org/XML/1998/namespace."
        ),
        new(
            "XQST0071",
            "The namespace declaration attributes of a direct element constructor do not have distinct names."
        ),
        new(
            "XQST0075",
            "An implementation that does not support the Validation Feature must raise a static error if it encounters a validate expression."
        ),
        new(
            "XQST0076",
            "A collation subclause in an order by clause of a FLWOR expression does not identify a collation that is present in statically known collations."
        ),
        new(
            "XQST0079",
            "An extension expression contains neither a pragma that is recognized by the implementation nor an expression enclosed in curly braces."
        ),
        new(
            "XQST0085",
            "The namespace URI in a namespace declaration attribute is a zero-length string, and the implementation does not support [XML Names 1.1]."
        ),
        new(
            "XQST0087",
            "The encoding specified in a Version Declaration does not conform to the definition of EncName specified in [XML 1.0]."
        ),
        new(
            "XQST0088",
            "The literal that specifies the target namespace in a module import or a module declaration is of zero length."
        ),
        new(
            "XQST0089",
            "A variable bound in a for clause of a FLWOR expression, and its associated positional variable, do not have distinct names (expanded QNames)."
        ),
        new(
            "XQST0090",
            "A character reference does not identify a valid character in the version of XML that is in use."
        ),
        new("XQST0093", "Import a module M1 if there exists a sequence of modules M1 ..."),
        new(
            "XQST0094",
            "The name of a grouping variable without an expression must be equal to the name of a variable binding that is in scope (XQuery 3.0)."
        ),
        new(
            "XQST0104",
            "In a validate expression, the type name is not found in the in-scope schema types, or the name of the element to validate is not found in the in-scope element declarations."
        ),
        new("XQST0103", "The variables of a window clause do not all have distinct names (XQuery 3.0)."),
        new(
            "XQST0097",
            "A decimal format declaration gives a character property a value that is not a single character, or gives zero-digit a character that is not a Unicode digit with the value zero."
        ),
        new(
            "XQST0098",
            "A decimal format declaration gives two properties that must differ the same character, or gives one of them a character of the digit family of zero-digit."
        ),
        new("XQST0108", "An output declaration occurs in a library module."),
        new(
            "XQST0109",
            "The local name of an output declaration is not the name of a serialization parameter that a prolog may set."
        ),
        new("XQST0110", "The same serialization parameter is declared more than once by output declarations."),
        new("XQST0111", "A Prolog contains more than one decimal format declaration for the same name."),
        new("XQST0114", "A decimal format declaration specifies the same property more than once."),
        new(
            "XQST0118",
            "In a direct element constructor, the name used in the end tag must exactly match the name used in the corresponding start tag."
        ),
        new("XQST0134", "A step selects namespace nodes, and XQuery has no namespace axis (XQuery 3.0)."),
        new(
            "XQTY0024",
            "The content sequence in an element constructor contains an attribute node following a node that is not an attribute node."
        ),
        new(
            "XQTY0030",
            "The argument of a validate expression does not evaluate to exactly one document or element node."
        ),
        new(
            "XQTY0086",
            "The typed value of a copied element or attribute node is namespace-sensitive when construction mode is preserve and copy-namespaces mode is no-preserve."
        ),
        new("XQTY0105", "The content sequence in an element constructor contains a function item."),
    ];
}
