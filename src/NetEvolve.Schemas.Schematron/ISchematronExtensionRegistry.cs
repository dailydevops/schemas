namespace NetEvolve.Schemas.Schematron;

/// <summary>
/// The extension namespaces of a validation and the instructions in them (#1712). An element in a namespace that
/// <c>extension-element-prefixes</c> designates, on the stylesheet or on the element itself, runs the registered instruction of
/// its expanded name; without a registration the XSLT 2.0 section 18.2 rules stay: the <c>xsl:fallback</c> children run, and an
/// instruction without one is reported as NES3204.
/// </summary>
public interface ISchematronExtensionRegistry
{
    /// <summary>Registers an instruction under its expanded name; the last registration of a name wins.</summary>
    /// <param name="namespaceName">The extension namespace.</param>
    /// <param name="localName">The local name of the instruction element.</param>
    /// <param name="instruction">The instruction.</param>
    /// <returns>This registry.</returns>
    /// <exception cref="ArgumentException">The namespace is the XSLT or the Schematron namespace.</exception>
    ISchematronExtensionRegistry Add(
        string namespaceName,
        string localName,
        SchematronExtensionInstruction instruction
    );
}
