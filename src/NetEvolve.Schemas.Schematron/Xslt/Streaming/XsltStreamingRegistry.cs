namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Xdm.Nodes;

/// <summary>
/// The registry of a build whose streaming mode is not <see cref="SchematronStreamingMode.Off"/>: it streams an
/// <c>xsl:source-document</c> that declares <c>streamable="yes"</c> when <see cref="StreamedSourcePlan"/> can. Under
/// <see cref="SchematronStreamingMode.Strict"/> it also checks the streamability of the elements that declare
/// <c>streamable="yes"</c> before their instruction compiles them, and reports XTSE3430.
/// </summary>
internal sealed class XsltStreamingRegistry(IXsltInstructionRegistry inner, bool strict) : IXsltInstructionRegistry
{
    public XsltElementClass Classify(in XPathQName name, XsltPosition where, out IXsltInstruction instruction)
    {
        var result = inner.Classify(in name, where, out instruction);
        if (result == XsltElementClass.Registered)
        {
            instruction = Wrap(instruction);
        }

        return result;
    }

    public bool TryGet(in XPathQName name, out IXsltInstruction instruction)
    {
        if (!inner.TryGet(in name, out instruction))
        {
            return false;
        }

        instruction = Wrap(instruction);
        return true;
    }

    public bool TryGetSynthetic(XsltSyntheticElement kind, out IXsltInstruction instruction) =>
        inner.TryGetSynthetic(kind, out instruction);

    public bool IsAvailable(in XPathQName name) => inner.IsAvailable(in name);

    /// <summary>Whether the element declares <c>streamable="yes"</c>.</summary>
    internal static bool IsStreamable(XPathNode element) =>
        XsltElementReader.TryGetAttribute(element, "streamable", out var value)
        && value.Trim() is "yes" or "true" or "1";

    private bool Strict => strict;

    private IXsltInstruction Wrap(IXsltInstruction instruction) =>
        string.Equals(instruction.Name.NamespaceName, XsltInstructionRegistry.Namespace, StringComparison.Ordinal)
        && (
            instruction.Name.LocalName is "source-document"
            || (strict && instruction.Name.LocalName is "accumulator" or "merge")
        )
            ? new Checked(instruction, this)
            : instruction;

    private bool IsInstruction(XPathQName name) =>
        inner.Classify(in name, XsltPosition.Instruction, out _) != XsltElementClass.NotXslt;

    private sealed class Checked(IXsltInstruction instruction, XsltStreamingRegistry registry) : IXsltInstruction
    {
        public XPathQName Name => instruction.Name;

        public XsltPosition Position => instruction.Position;

        public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
        {
            var streamable = context.Binding is { } binding && QueryBindingNames.IsXslt3OrLater(binding.Name);
            var ok = !streamable || !registry.Strict || Check(context);

            // The instruction compiles also after a failed check, so its own problems are reported too.
            ok = instruction.TryCompile(context, out executable, out problem) && ok;
            if (ok && streamable && instruction.Name.LocalName is "source-document" && IsStreamable(context.Element))
            {
                executable = StreamedSourcePlan.Apply(context, executable, registry.IsInstruction);
            }

            return ok;
        }

        private bool Check(XsltCompileContext context)
        {
            var element = context.Element;
            var analyzer = new StreamabilityInstructionAnalyzer(registry.IsInstruction);
            switch (instruction.Name.LocalName)
            {
                case "source-document":
                    return !IsStreamable(element)
                        || (
                            Report(context, element, analyzer.AnalyzeBody(element, StreamPosture.Striding))
                            && CheckAccumulators(context)
                        );
                case "accumulator":
                    return !IsStreamable(element) || Report(context, element, analyzer.AnalyzeAccumulator(element));
                default:
                    var ok = true;
                    for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
                    {
                        if (XsltElementReader.IsXslt(child, "merge-source") && IsStreamable(new XPathNode(child)))
                        {
                            ok &= Report(
                                context,
                                new XPathNode(child),
                                StreamAnalysis.NotStreamable("xsl:merge-source is outside the streamable subset")
                            );
                        }
                    }

                    return ok;
            }
        }

        // An invalid use-accumulators list is left to the compile of the instruction, which reports it.
        private bool CheckAccumulators(XsltCompileContext context) =>
            !XsltUseAccumulators.TryRead(context, out var names, report: false)
            || StreamedSourcePlan.AreStreamable(context, names, registry.IsInstruction)
            || Report(
                context,
                context.Element,
                StreamAnalysis.NotStreamable("use-accumulators names an accumulator that is not streamable")
            );

        private static bool Report(XsltCompileContext context, XPathNode element, StreamAnalysis analysis)
        {
            if (analysis.IsStreamable)
            {
                return true;
            }

            XsltProblems.Report(
                context.Problems,
                SchematronDiagnosticCodes.XsltUnsupported,
                $"The construct is declared streamable, but it is not guaranteed to be streamable: {analysis.Reason}.",
                element,
                "XTSE3430"
            );
            return false;
        }
    }
}
