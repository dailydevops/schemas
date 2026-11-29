namespace NetEvolve.Schemas.Schematron.Pipeline;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Modules;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// Compiles the XSLT instructions in the content of a property for the assertion compiler (#855), through the compile step of the XSLT
/// declarations. The compiled content keeps the slots of the rule that its expressions read, so the run binds them before it starts.
/// </summary>
internal sealed class XsltPropertyContentCompiler : IPropertyContentCompiler
{
    private readonly SchematronSchema _schema;
    private readonly IQueryBinding _binding;
    private readonly XsltModuleSet? _modules;

    internal XsltPropertyContentCompiler(SchematronSchema schema, IQueryBinding binding, XsltModuleSet? modules)
    {
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(binding);

        _schema = schema;
        _binding = binding;
        _modules = modules;
    }

    /// <inheritdoc />
    public bool TryCompile(
        XPathNode element,
        QueryStaticScope scope,
        IProblemSink problems,
        out IPropertyContent content
    )
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(problems);

        content = null!;
        if (
            !XsltDeclarations.TryCompilePropertyInstruction(
                _schema,
                _modules,
                _binding,
                element,
                scope,
                problems,
                out var executable
            )
        )
        {
            return false;
        }

        // The slots above the scope of the rule are locals of the instruction, which it binds itself.
        var reads = new List<int>();
        if (executable is IXsltSlotReader reader)
        {
            foreach (var slot in reader.ReferencedSlots)
            {
                if (slot < scope.VariableNames.Count)
                {
                    reads.Add(slot);
                }
            }
        }

        content = new XsltPropertyContent(executable, reads.ToArray());
        return true;
    }
}
