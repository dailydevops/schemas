namespace NetEvolve.Schemas.Schematron.Pipeline;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Embedding;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Modules;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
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
    private readonly int _slotBase;
    private readonly IXsltInstructionRegistry? _registry;

    // The slot base is the first slot that no plan, function, template, or global content uses: the locals of an instruction (an
    // xsl:variable in an xsl:if, for example) take the slots from there, so a call to a function from inside the property never
    // overwrites them. The properties of different rules run one after the other and share these slots.
    internal XsltPropertyContentCompiler(
        SchematronSchema schema,
        IQueryBinding binding,
        XsltModuleSet? modules,
        int slotBase = 0,
        IXsltInstructionRegistry? registry = null
    )
    {
        _registry = registry;
        ArgumentNullException.ThrowIfNull(schema);
        ArgumentNullException.ThrowIfNull(binding);

        _schema = schema;
        _binding = binding;
        _modules = modules;
        _slotBase = slotBase;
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
        var ruleSlots = scope.VariableNames.Count;
        if (_slotBase > ruleSlots)
        {
            var names = new List<string>(scope.VariableNames);
            while (names.Count < _slotBase)
            {
                names.Add(string.Empty);
            }

            scope = new QueryStaticScope(
                scope.Namespaces,
                names,
                scope.BaseUri,
                scope.Edition,
                scope.DeclaredType,
                scope.DefaultElementNamespace,
                scope.DefaultCollation,
                scope.SchemaRole
            );
        }

        if (
            !XsltDeclarations.TryCompilePropertyInstruction(
                _schema,
                _modules,
                _binding,
                element,
                scope,
                problems,
                out var executable,
                _registry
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
                if (slot < ruleSlots)
                {
                    reads.Add(slot);
                }
            }
        }

        content = new XsltPropertyContent(executable, reads.ToArray());
        return true;
    }
}
