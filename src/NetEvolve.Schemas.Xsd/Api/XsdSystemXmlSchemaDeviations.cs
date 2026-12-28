#pragma warning disable NE0002 // Approved public namespace NetEvolve.Schemas.Xsd for the compatibility switches (design #146 DP-1)

namespace NetEvolve.Schemas.Xsd;

using System;

/// <summary>
/// The switches of the System.Xml.Schema compatibility mode: one named switch per documented deviation between this library and
/// <c>System.Xml.Schema</c> (<c>docs/xsd/system-xml-schema-deviations.md</c>, design DEF-77 #89).
/// </summary>
/// <remarks>
/// <para>
/// Every switch is off by default, so the validator follows the XSD specification. A switch that is on reproduces the behavior of
/// <c>System.Xml.Schema</c> for exactly one deviation and is therefore a deliberate deviation from the standard: a schema or an
/// instance can get a verdict that the specification does not give.
/// </para>
/// <para>
/// The compatibility mode is limited to the documented deviations; a difference that the document lists as a position difference or
/// a defect of this library has no switch.
/// </para>
/// </remarks>
[Flags]
public enum XsdSystemXmlSchemaDeviations
{
    /// <summary>No switch: the validator follows the specification.</summary>
    None = 0,

    /// <summary>
    /// Deviation from the standard: accepts <c>extension</c> in the <c>final</c> attribute of a simple type in XSD 1.0, which
    /// Structures 1.0, 3.14.2 does not allow (a schema error by default).
    /// </summary>
    AllowExtensionInSimpleTypeFinal = 1,

    /// <summary>
    /// Deviation from the standard: rejects a restriction step that states <c>length</c> together with <c>minLength</c> or
    /// <c>maxLength</c>, even where Datatypes 1.0, 4.3.1.4 allows it because the base type states the other facet with the same value
    /// (a schema error by default).
    /// </summary>
    RejectLengthWithMinOrMaxLength = 2,

    /// <summary>
    /// Deviation from the standard: rejects a default or fixed value with more than one item for a list type that carries an
    /// enumeration, even where the value is one of the enumerated values (Datatypes 1.0, 4.3.5.4; a valid schema by default).
    /// </summary>
    RejectListValueConstraintInEnumeration = 4,

    /// <summary>
    /// Deviation from the standard: accepts a facet value that is not a value of the base type where <c>System.Xml.Schema</c> does,
    /// and leaves that facet out of the restriction. The values are the legacy <c>--MM--</c> form of <c>gMonth</c>, a string that
    /// <see cref="Uri"/> reads as a URI reference for <c>anyURI</c>, a <c>base64Binary</c> value with non-zero padding bits, and
    /// an exclusive bound at the edge of the range of the base type (Datatypes 1.0, 4.3.5.5 and 4.3.7 to 4.3.10; a schema error by default).
    /// </summary>
    /// <remarks>For <c>xs:anyURI</c>, <see cref="System.Uri"/> of the running runtime decides which facet value counts as a URI reference, so the result can differ between runtimes.</remarks>
    AcceptFacetValueOutsideBaseValueSpace = 8,

    /// <summary>
    /// Deviation from the standard: accepts a <c>minLength</c> or <c>maxLength</c> on a restriction of a built-in list type
    /// (<c>NMTOKENS</c>, <c>IDREFS</c>, <c>ENTITIES</c>) that lies below the minimum length of one that the built-in type implies, as
    /// <c>System.Xml.Schema</c> does by checking only the facets that a schema states (Datatypes 1.0, 4.3.2.4 and 4.3.3.4; a schema
    /// error by default).
    /// </summary>
    AcceptListLengthBelowBuiltInMinimum = 16,

    /// <summary>
    /// Deviation from the standard: rejects a local attribute declaration in a schema document whose target namespace is the XML Schema
    /// instance namespace, as <c>System.Xml.Schema</c> does, even though an unqualified local attribute has an absent target namespace
    /// and so does not violate Structures 1.0, 3.2.6 (a valid schema by default).
    /// </summary>
    RejectLocalAttributeInXsiNamespaceSchema = 32,

    /// <summary>
    /// Deviation from the standard: rejects an <c>enumeration</c> value of a restriction of <c>NOTATION</c> that has no prefix, as
    /// <c>System.Xml.Schema</c> does, even where the default namespace resolves it to a declared notation (Datatypes 1.0, 3.2.19; a
    /// valid schema by default).
    /// </summary>
    RejectUnprefixedNotationEnumeration = 64,

    /// <summary>
    /// Deviation from the standard: accepts a reference to a component of a namespace that the referencing schema document does not
    /// import, as <c>System.Xml.Schema</c> does, which reports a warning only or resolves the reference through another document of
    /// the schema set (Structures 1.0, 3.15.3 <c>src-resolve</c> and 4.2.3 <c>src-import</c>; a schema error by default).
    /// </summary>
    AcceptReferenceToNamespaceNotImported = 128,

    /// <summary>
    /// Deviation from the standard: rejects a <c>pattern</c> that uses a block escape for a Unicode block outside the Basic
    /// Multilingual Plane (<c>\p{IsGothic}</c>, <c>\p{IsTags}</c>, and seven others), as <c>System.Xml.Schema</c> does because the
    /// .NET regular expression engine does not know these block names (Datatypes 1.0, Appendix F; a valid schema by default).
    /// </summary>
    RejectBlockEscapeOutsideBasicMultilingualPlane = 256,

    /// <summary>
    /// Deviation from the standard: rejects a complex type with <c>simpleContent</c> whose base type is a simple type that depends on
    /// an absent type (for example a list of an undeclared item type), or a complex type with such simple content, as
    /// <c>System.Xml.Schema</c> does, even though Structures 1.0, 5.3 leaves the schema usable and only the use of the type invalid
    /// (a valid schema by default in XSD 1.0).
    /// </summary>
    RejectAbsentTypeBelowSimpleContent = 512,

    /// <summary>
    /// Deviation from the standard: treats the <c>schemaLocation</c> of an <c>include</c> or a <c>redefine</c> without redefinitions
    /// as a hint in XSD 1.0, as <c>System.Xml.Schema</c> does: a document that the resolver cannot supply is skipped and the schema is
    /// built without it, where Structures 1.0, 4.2.1 and 4.2.2 make it a schema error (a schema error by default).
    /// </summary>
    AcceptUnreadableSchemaLocation = 1024,

    /// <summary>
    /// Deviation from the standard: skips an imported schema document that is not well-formed, as <c>System.Xml.Schema</c> does with a
    /// warning, and builds the schema without it, where Structures 1.0, 4.2.1 and 5.1 make a document that is not well-formed a schema
    /// error (a schema error by default).
    /// </summary>
    AcceptMalformedImportedSchemaDocument = 2048,

    /// <summary>
    /// Deviation from the standard: accepts a reference to a global element declaration that no schema document declares when the
    /// referencing particle has <c>maxOccurs="0"</c>, as <c>System.Xml.Schema</c> does, which ignores a prohibited particle without
    /// resolving it (Structures 1.0, 3.9.3 and 3.15.3 <c>src-resolve</c>; a schema error by default).
    /// </summary>
    AcceptProhibitedReferenceToAbsentElement = 4096,

    /// <summary>
    /// Deviation from the standard: rejects a schema document that declares XML 1.1 (<c>version="1.1"</c>), as
    /// <c>System.Xml.Schema</c> does, even where the document uses only content that XML 1.0 allows (XML 1.0 Fifth Edition, 2.8 and
    /// Structures 1.0, 3.15.2; a valid schema by default).
    /// </summary>
    RejectXml11SchemaDocument = 8192,

    /// <summary>
    /// Deviation from the standard: accepts two schema documents that redefine the same component of each other, as
    /// <c>System.Xml.Schema</c> does, where Structures 1.0, 4.2.2 (<c>src-redefine</c>) and 3.4.6 (<c>ct-props-correct.3</c>) make the
    /// circular definition a schema error (a schema error by default).
    /// </summary>
    AcceptCircularRedefinition = 16384,

    /// <summary>
    /// Deviation from the standard: rejects union types that name each other as member types in XSD 1.0, as
    /// <c>System.Xml.Schema</c> does, where Structures 1.0, 3.14.6 (<c>st-props-correct.2</c>) follows only the base type, which is the
    /// ur-type for a union, so the circularity is not stated as an error (a valid schema by default in XSD 1.0).
    /// </summary>
    RejectCircularUnionMembers = 262144,

    /// <summary>
    /// Deviation from the standard: accepts a content model in which an element and a member of the substitution group of another
    /// element of the same model can match the same element name, as <c>System.Xml.Schema</c> does, which compares only the declared
    /// names of the particles and not their substitution group members (Structures 1.0, 3.8.6 <c>cos-nonambig</c>; a schema error by
    /// default). Two particles of one declared name stay ambiguous.
    /// </summary>
    AcceptSubstitutionGroupAmbiguity = 32768,

    /// <summary>
    /// Deviation from the standard: accepts a <c>QName</c> or <c>NOTATION</c> value with the prefix <c>xmlns</c> (<c>xmlns:xsi</c>),
    /// as <c>System.Xml.Schema</c> does, where that prefix is bound to no namespace and Structures 1.0, 3.15.4
    /// (<c>cvc-resolve-instance</c>) makes the value invalid (an instance is invalid by default). Other unbound prefixes stay invalid.
    /// </summary>
    AcceptQNameWithXmlnsPrefix = 131072,

    /// <summary>
    /// Deviation from the standard: evaluates the <c>length</c>, <c>minLength</c>, and <c>maxLength</c> facets of a restriction of
    /// <c>QName</c> or <c>NOTATION</c> against the expanded name (<c>namespace:local</c>), as <c>System.Xml.Schema</c> does, where Datatypes 1.0, 4.3.1.3 and
    /// 3.2.18.1 make every value valid for them (an instance is valid by default).
    /// </summary>
    /// <remarks>Default and fixed values of the schema are not measured.</remarks>
    EnforceLengthFacetsOnQName = 65536,

    /// <summary>
    /// Deviation from the standard: accepts a root element that has no declaration in a namespace that no schema document defines, as
    /// <c>System.Xml.Schema</c> does, which treats the element as not validated and reports no error, where Structures 1.0, 3.3.4 (<c>cvc-assess-elt</c>, clause 1.1.1) makes the
    /// strict assessment fail (an instance is invalid by default). An undeclared root in a defined namespace stays invalid.
    /// </summary>
    AcceptRootWithoutDeclaration = 524288,

    /// <summary>
    /// Deviation from the standard: skips a schema document that an <c>xsi:schemaLocation</c> hint names and that is not well-formed,
    /// as <c>System.Xml.Schema</c> does with a warning, and treats a root element of that namespace without a declaration as not
    /// validated, where Structures 1.0, 3.3.4 (<c>cvc-assess-elt</c>, clause 1.1.1) and 4.3.2 make the hint an error and the
    /// strict assessment fail (an instance is invalid by default).
    /// </summary>
    AcceptMalformedSchemaLocationHint = 1048576,

    /// <summary>
    /// Deviation from the standard: leaves an unprefixed name in an <c>enumeration</c> facet of <c>QName</c> in no namespace, as
    /// <c>System.Xml.Schema</c> does, where Datatypes 1.0, 3.2.18 and 4.3.5.4 resolve it through the default namespace declaration in
    /// scope (an instance value that equals the enumerated name is valid by default).
    /// </summary>
    EnumerateUnprefixedQNameWithoutNamespace = 2097152,

    /// <summary>
    /// Deviation from the standard: leaves the <c>xsi</c> attributes (<c>xsi:nil</c>, <c>xsi:type</c>, ...) out of the attributes that
    /// an identity-constraint field <c>@*</c> selects, as <c>System.Xml.Schema</c> does, where Structures 1.0, 3.11.4 and 3.2.2 count
    /// them, so that the field selects more than one node and the instance is invalid (an instance is invalid by default).
    /// </summary>
    IgnoreXsiAttributesInIdentityFields = 4194304,

    /// <summary>
    /// Deviation from the standard: reads the characters <c>^</c> and <c>$</c> outside a character class of a pattern facet as
    /// anchors, as <c>System.Xml.Schema</c> does, where the XSD regular expression grammar (Datatypes 1.0, appendix F) reads them
    /// as literal characters (a value that does not contain them does not match by default).
    /// </summary>
    AcceptPatternAnchors = 8388608,

    /// <summary>
    /// Deviation from the standard: rejects an instance value of a list type with an enumeration when the value has more than one
    /// item, or when the items are of a union type, as <c>System.Xml.Schema</c> does, even where the value is one of the enumerated
    /// values (Datatypes 1.0, 4.3.5.4; the instance is valid by default).
    /// </summary>
    RejectListValueInEnumeration = 16777216,

    /// <summary>
    /// Deviation from the standard: reads the <c>pattern</c> facets of a restriction step as one .NET regular expression, translated
    /// as <c>System.Xml.Schema</c> translates them, where Datatypes 1.0, appendix F defines another grammar (a pattern outside that
    /// grammar is a schema error by default).
    /// </summary>
    /// <remarks>
    /// The .NET engine backtracks and has no step limit, so a match ends after one second of wall-clock time and the value is then
    /// invalid. Back references and nested quantifiers can reach that limit for every value: use the switch for trusted schemas only.
    /// </remarks>
    UseDotNetPatternDialect = 33554432,
}
