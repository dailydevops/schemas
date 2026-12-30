namespace NetEvolve.Schemas.Xsd.Validation.Assembly;

using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Compilation;

/// <summary>
/// What a validator was built from: its schema documents and the settings of the compilation, so that <c>fn:xsd-validator</c> can compile the imported
/// schema together with further documents. Holding it keeps the bytes of the schema documents alive as long as the validator lives.
/// </summary>
internal sealed class ValidatorRecipe
{
    /// <summary>Initializes a new instance of the <see cref="ValidatorRecipe"/> class.</summary>
    /// <param name="inputs">The schema documents of the builder, in order.</param>
    /// <param name="dtdProcessing">Whether instances may carry a document type declaration.</param>
    /// <param name="deviations">The switches of the System.Xml.Schema compatibility mode.</param>
    /// <param name="psvi">Whether the validator records the full post-schema-validation infoset.</param>
    /// <param name="xml11Processing">Whether instances may declare XML 1.1.</param>
    /// <param name="unboundedTemporal">Whether the temporal types are compiled over the big value types.</param>
    internal ValidatorRecipe(
        IReadOnlyList<SchemaInput> inputs,
        bool dtdProcessing,
        XsdSystemXmlSchemaDeviations deviations,
        bool psvi,
        bool xml11Processing,
        bool unboundedTemporal
    )
    {
        Inputs = inputs;
        DtdProcessing = dtdProcessing;
        Deviations = deviations;
        Psvi = psvi;
        Xml11Processing = xml11Processing;
        UnboundedTemporal = unboundedTemporal;
    }

    /// <summary>Gets the schema documents of the builder, in order.</summary>
    internal IReadOnlyList<SchemaInput> Inputs { get; }

    /// <summary>Gets a value indicating whether instances may carry a document type declaration.</summary>
    internal bool DtdProcessing { get; }

    /// <summary>Gets the switches of the System.Xml.Schema compatibility mode.</summary>
    internal XsdSystemXmlSchemaDeviations Deviations { get; }

    /// <summary>Gets a value indicating whether the validator records the full post-schema-validation infoset.</summary>
    internal bool Psvi { get; }

    /// <summary>Gets a value indicating whether instances may declare XML 1.1.</summary>
    internal bool Xml11Processing { get; }

    /// <summary>Gets a value indicating whether the temporal types are compiled over the big value types.</summary>
    internal bool UnboundedTemporal { get; }
}
