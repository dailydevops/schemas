namespace NetEvolve.Schemas.Schematron.Xslt.Registry;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The default registry plus the extension instructions that the host registered for one build (#1712). Extension names are
/// outside the XSLT namespace, so they never reach <see cref="Classify"/>; the resolver finds them with <see cref="TryGet"/>
/// once <c>extension-element-prefixes</c> designates the namespace.
/// </summary>
internal sealed class XsltExtensionRegistry : IXsltInstructionRegistry
{
    private readonly IXsltInstructionRegistry _inner;
    private readonly Dictionary<XPathQName, IXsltInstruction> _instructions;

    internal XsltExtensionRegistry(
        IXsltInstructionRegistry inner,
        IReadOnlyDictionary<XPathQName, SchematronExtensionInstruction> extensions
    )
    {
        ArgumentNullException.ThrowIfNull(inner);
        ArgumentNullException.ThrowIfNull(extensions);

        _inner = inner;
        _instructions = new Dictionary<XPathQName, IXsltInstruction>(extensions.Count);
        foreach (var pair in extensions)
        {
            _instructions[pair.Key] = new Instruction(pair.Key, pair.Value);
        }
    }

    /// <inheritdoc />
    public XsltElementClass Classify(in XPathQName name, XsltPosition where, out IXsltInstruction instruction) =>
        _inner.Classify(in name, where, out instruction);

    /// <inheritdoc />
    public bool TryGet(in XPathQName name, out IXsltInstruction instruction) =>
        _instructions.TryGetValue(name, out instruction!) || _inner.TryGet(in name, out instruction);

    /// <inheritdoc />
    public bool TryGetSynthetic(XsltSyntheticElement kind, out IXsltInstruction instruction) =>
        _inner.TryGetSynthetic(kind, out instruction);

    /// <inheritdoc />
    public bool IsAvailable(in XPathQName name) => _instructions.ContainsKey(name) || _inner.IsAvailable(in name);

    // A host registered instruction (#1712): the literal attributes go to the host, its text goes to the result.
    private sealed class Instruction(XPathQName name, SchematronExtensionInstruction instruction) : IXsltInstruction
    {
        public XPathQName Name { get; } = name;

        public XsltPosition Position => XsltPosition.Instruction;

        public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
        {
            ArgumentNullException.ThrowIfNull(context);

            var attributes = new Dictionary<string, string>(StringComparer.Ordinal);
            var names = context.Element.Tree!.Names;
            for (
                var attribute = context.Element.Node.FirstAttribute;
                !attribute.IsEmpty;
                attribute = attribute.NextAttribute
            )
            {
                var qualified = attribute.Name;
                if (qualified.NamespaceUri.IsEmpty)
                {
                    attributes[names.GetString(qualified.Local)] = attribute.StringValue;
                }
            }

            problem = default;
            executable = new Executable(instruction, attributes);
            return true;
        }
    }

    private sealed class Executable(
        SchematronExtensionInstruction instruction,
        IReadOnlyDictionary<string, string> attributes
    ) : XsltExecutable
    {
        internal override QueryStatus TryExecute(XsltFrame frame, ISequenceSink sink)
        {
            ArgumentNullException.ThrowIfNull(sink);

            sink.Text(instruction(attributes).AsSpan());
            return QueryStatus.Ok;
        }
    }
}
