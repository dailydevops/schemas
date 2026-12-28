namespace NetEvolve.Schemas.Schematron.Xslt.Streaming;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Accumulators;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.Schematron.Xslt.Templates;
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
    // The modes that streamed source documents apply, checked when every mode is known.
    private readonly List<(string Mode, DocumentLocation Location)> _appliedModes = [];

    /// <summary>
    /// Under strict streaming, reports XTSE3430 for a mode that is applied to streamed nodes without being streamable, and for a
    /// template rule of a streamable mode that is not guaranteed to be streamable.
    /// </summary>
    internal bool CheckModes(XsltTemplateTable table, IProblemSink problems)
    {
        if (!strict)
        {
            return true;
        }

        var ok = true;
        foreach (var (mode, location) in _appliedModes)
        {
            if (!table.ModeOf(mode).Streamable)
            {
                Report($"the mode '{mode}' is not streamable", location);
            }
        }

        foreach (var rule in table.Rules)
        {
            var template = rule.Template;
            if (!InStreamableMode(table, template))
            {
                continue;
            }

            if (template.NotStreamableReason is { } reason)
            {
                Report(reason, template.Location);
                continue;
            }

            foreach (var mode in template.AppliedModes)
            {
                if (!table.ModeOf(mode, template.Owner).Streamable)
                {
                    Report($"the mode '{mode}' is not streamable", template.Location);
                }
            }
        }

        return ok;

        void Report(string reason, DocumentLocation location)
        {
            ok = false;
            problems.Add(
                new SchematronProblem(
                    SchematronDiagnosticCodes.XsltUnsupported,
                    $"The construct is declared streamable, but it is not guaranteed to be streamable: {reason}.",
                    location,
                    "XTSE3430"
                )
            );
        }
    }

    private static bool InStreamableMode(XsltTemplateTable table, XsltTemplateComponent template)
    {
        foreach (var mode in template.Modes ?? [XsltModes.Default])
        {
            if (mode == XsltModes.All ? table.HasStreamableMode : table.ModeOf(mode, template.Owner).Streamable)
            {
                return true;
            }
        }

        return false;
    }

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
            instruction.Name.LocalName is "source-document" or "template" or "merge"
            || (strict && instruction.Name.LocalName is "accumulator")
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
            var ok = !streamable || !registry.Strict || instruction.Name.LocalName is "template" || Check(context);

            // The instruction compiles also after a failed check, so its own problems are reported too.
            ok = instruction.TryCompile(context, out executable, out problem) && ok;
            if (ok && streamable && instruction.Name.LocalName is "source-document" && IsStreamable(context.Element))
            {
                executable = StreamedSourcePlan.Apply(context, executable, registry.IsInstruction);
            }

            if (ok && streamable && instruction.Name.LocalName is "merge")
            {
                executable = StreamedMergePlan.Apply(context, executable, registry.IsInstruction);
            }

            if (ok && streamable && executable is XsltTemplateDeclaration declaration)
            {
                Analyze(context.Element, declaration.Component);
            }

            return ok;
        }

        // Whether the mode of the template is streamable is not known here, so every template is analyzed.
        private void Analyze(XPathNode element, XsltTemplateComponent template)
        {
            var analyzer = new StreamabilityInstructionAnalyzer(registry.IsInstruction);
            var analysis = analyzer.AnalyzeTemplate(element);
            template.NotStreamableReason = analysis.IsStreamable ? null : analysis.Reason;
            template.AppliedModes = analyzer.AppliedModes;
        }

        private bool Check(XsltCompileContext context)
        {
            var element = context.Element;
            var analyzer = new StreamabilityInstructionAnalyzer(registry.IsInstruction);
            switch (instruction.Name.LocalName)
            {
                case "source-document":
                    if (!IsStreamable(element))
                    {
                        return true;
                    }

                    var body = analyzer.AnalyzeBody(element, StreamPosture.Striding);
                    foreach (var mode in analyzer.AppliedModes)
                    {
                        registry._appliedModes.Add((mode, XsltElementResolver.LocationOf(element, null)));
                    }

                    return Report(context, element, body) && CheckAccumulators(context);
                case "accumulator":
                    return !IsStreamable(element) || Report(context, element, analyzer.AnalyzeAccumulator(element));
                default:
                    return CheckMerge(context, element);
            }
        }

        // Every source with streamable="yes" must be one that is read while the merge runs, and the merge action must be grounded.
        private bool CheckMerge(XsltCompileContext context, XPathNode element)
        {
            var ok = true;
            var anyStreamable = false;
            for (var child = element.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
            {
                var source = new XPathNode(child);
                if (!XsltElementReader.IsXslt(child, "merge-source") || !IsStreamable(source))
                {
                    continue;
                }

                anyStreamable = true;
                ok &=
                    StreamedMergePlan.TryCheck(source, out _, out var reason)
                    || Report(context, source, StreamAnalysis.NotStreamable(reason));
            }

            return (
                    !anyStreamable
                    || Report(context, element, StreamedMergePlan.Analyze(element, registry.IsInstruction))
                ) && ok;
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
