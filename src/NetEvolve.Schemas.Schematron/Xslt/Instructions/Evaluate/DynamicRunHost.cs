namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using System;
using NetEvolve.Schemas.Schematron.Seams;

/// <summary>The host state of a run whose schema has no stylesheet declarations: the dynamic functions and the run that evaluates them.</summary>
internal sealed class DynamicRunHost
{
    internal DynamicRunHost(DynamicFunctionHost dynamic, IXsltFunctionRun run)
    {
        ArgumentNullException.ThrowIfNull(dynamic);
        ArgumentNullException.ThrowIfNull(run);

        Dynamic = dynamic;
        Run = run;
    }

    internal DynamicFunctionHost Dynamic { get; }

    internal IXsltFunctionRun Run { get; }
}
