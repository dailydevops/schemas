namespace NetEvolve.Schemas.Schematron.Loading;

using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.XInclude;

/// <summary>The bridge between the problems and codes of the XInclude engine of the XPath package and those of Schematron.</summary>
internal static class IncludeProblems
{
    /// <summary>Gets the codes the XInclude engine reports under in Schematron.</summary>
    internal static XIncludeCodes Codes { get; } =
        new(
            includeCycle: SchematronDiagnosticCodes.IncludeCycle,
            moduleInvalid: SchematronDiagnosticCodes.ModuleInvalid,
            unsupported: SchematronDiagnosticCodes.Unsupported,
            attributeInvalid: SchematronDiagnosticCodes.AttributeInvalid,
            attributeMissing: SchematronDiagnosticCodes.AttributeMissing,
            elementMisplaced: SchematronDiagnosticCodes.ElementMisplaced,
            elementUnknown: SchematronDiagnosticCodes.ElementUnknown
        );

    /// <summary>Converts a problem of the engine into a problem of Schematron.</summary>
    /// <param name="problem">The problem.</param>
    /// <returns>The same code, message, and location.</returns>
    internal static SchematronProblem ToSchematron(in XIncludeProblem problem) =>
        new(problem.Code, problem.Message, problem.Location);

    /// <summary>Adapts a Schematron problem sink to the sink of the engine.</summary>
    /// <param name="sink">The sink of Schematron.</param>
    /// <returns>The sink of the engine.</returns>
    internal static IXIncludeProblemSink Sink(IProblemSink sink) => new SinkAdapter(sink);

    private sealed class SinkAdapter(IProblemSink sink) : IXIncludeProblemSink
    {
        public void Add(in XIncludeProblem problem)
        {
            var converted = ToSchematron(in problem);
            sink.Add(in converted);
        }
    }
}
