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
    /// Deviation from the standard: reports a schema error when one restriction step states <c>length</c> together with
    /// <c>minLength</c> or <c>maxLength</c>, as Datatypes 1.0, 4.3.1.4 allows when the values agree with the base type (and as
    /// XSD 1.1 allows in any case). A step that states <c>length</c> alone stays valid.
    /// </summary>
    RejectLengthWithMinOrMaxLength = 2,

    /// <summary>All switches that this version defines.</summary>
    All = AllowExtensionInSimpleTypeFinal | RejectLengthWithMinOrMaxLength,
}
