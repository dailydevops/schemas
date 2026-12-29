namespace NetEvolve.Schemas.Schematron.Seams;

/// <summary>What a module reference points at.</summary>
internal enum ModuleKind : byte
{
    SchematronInclude = 0,
    SchematronExtends = 1,
    XsltInclude = 2,
    XsltImport = 3,
    XsltPackage = 4,

    /// <summary>A package of an <c>xsl:package-location</c>, unlike one of the package resolver of the host.</summary>
    XsltPackageLocation = 5,
}
