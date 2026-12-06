namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;

/// <summary>
/// What the compile of XSLT declarations and the planner of the global slots need to know about the place the declarations come from:
/// the prefixes in scope, the location that anchors a problem and the base URI, the edition, and the schema-level parameters and lets.
/// A Schematron schema is one origin (it converts implicitly); a stylesheet that runs without a schema is the other
/// (<c>XsltStylesheetOrigin</c>).
/// </summary>
internal abstract class XsltOrigin
{
    /// <summary>Gets the location of the origin.</summary>
    internal abstract DocumentLocation Location { get; }

    /// <summary>Gets the edition that the expressions compile for.</summary>
    internal abstract SchematronEdition Edition { get; }

    /// <summary>Gets the namespace prefixes that the expressions of the declarations see.</summary>
    internal abstract IReadOnlyList<SchematronNamespace> Namespaces { get; }

    /// <summary>Gets the parameters that sit in front of the globals of the plan.</summary>
    internal abstract IReadOnlyList<SchematronParameter> Parameters { get; }

    /// <summary>Gets the lets that sit after the globals of the plan.</summary>
    internal abstract IReadOnlyList<SchematronLet> Lets { get; }

    /// <summary>Views a schema as an origin; <see langword="null"/> stays <see langword="null"/>, so a guard clause still reports it.</summary>
    /// <param name="schema">The schema.</param>
    public static implicit operator XsltOrigin(SchematronSchema schema) =>
        schema is null ? null! : new SchemaOrigin(schema);

    private sealed class SchemaOrigin : XsltOrigin
    {
        private readonly SchematronSchema _schema;

        internal SchemaOrigin(SchematronSchema schema) => _schema = schema;

        internal override DocumentLocation Location => _schema.Location;

        internal override SchematronEdition Edition => _schema.Edition;

        internal override IReadOnlyList<SchematronNamespace> Namespaces => _schema.Namespaces;

        internal override IReadOnlyList<SchematronParameter> Parameters => _schema.Parameters;

        internal override IReadOnlyList<SchematronLet> Lets => _schema.Lets;
    }
}
