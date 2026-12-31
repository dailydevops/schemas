namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Model.Loading;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Runs one case through the internal stylesheet runner (<see cref="XsltStylesheetRunner"/>) with the default streaming mode of the
/// compile options (<c>Fallback</c>), for every case alike. A pass therefore proves the result, not that the case streamed.
/// </summary>
/// <remarks>
/// The stylesheet and the documents it loads are served by <see cref="Xslt30ConfinedResolver"/> as streams. The document of the
/// global context item is read to a tree (the runner takes a node there). A case with a package is not run: the runner has no package resolver here.
/// </remarks>
internal static class Xslt30Engine
{
    public static Xslt30Observation Run(Xslt30Case testCase, string suiteRoot, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            if (testCase.Packages.Count > 0)
            {
                return Xslt30Observation.Failure(
                    "NOTRUN",
                    "The case uses packages; this suite has no package resolver."
                );
            }

            if (testCase.StylesheetFile is null)
            {
                return Xslt30Observation.Failure("NOTRUN", "The case has no stylesheet.");
            }

            using var context = new XPathEvaluationContext
            {
                ResourceResolver = new Xslt30ConfinedResolver(suiteRoot),
                CancellationToken = cancellationToken,
            };
            var options = Options(testCase);
            var result = new XsltStylesheetRunner().Transform(options, context);
            return
                XdmMap.TryRead(in result, out var map)
                && map!.TryGet(XdmItem.FromString("output"), out var output)
                && output.Count == 1
                ? Xslt30Observation.Result(output[0])
                : Xslt30Observation.Failure("NORESULT", "The run delivered no principal result.");
        }
        catch (OperationCanceledException)
        {
            return Xslt30Observation.Failure("CANCELLED", "The run was cancelled.");
        }
        catch (XPathException exception)
        {
            return Xslt30Observation.Failure(exception.Diagnostic.Code.ToString(), exception.Message);
        }
        catch (Exception exception) when (exception is not (OutOfMemoryException or StackOverflowException))
        {
            return Xslt30Observation.Failure("UNEXPECTED", $"{exception.GetType().Name}: {exception.Message}");
        }
    }

    private static XdmSequence Options(Xslt30Case testCase)
    {
        // The suite measures the XSLT 3.0 processor, also for the forwards-compatibility cases that declare a later version.
        var map = XdmMap
            .Empty.Put(
                XdmItem.FromString("stylesheet-location"),
                XdmSequence.Create(XdmItem.FromString(new Uri(testCase.StylesheetFile!).AbsoluteUri))
            )
            .Put(XdmItem.FromString("xslt-version"), XdmSequence.Create(XdmItem.FromInteger(3)));
        if (testCase.InitialTemplate is { } template)
        {
            map = map.Put(
                XdmItem.FromString("initial-template"),
                XdmSequence.Create(XdmItem.FromString(ExpandedName(template, testCase.Namespaces)))
            );
        }

        if (testCase.InitialMode is { } mode)
        {
            map = map.Put(
                XdmItem.FromString("initial-mode"),
                XdmSequence.Create(XdmItem.FromString(ExpandedName(mode, testCase.Namespaces)))
            );
        }

        // Without an initial template, a mode, or a source, the default initial template runs (XSLT 3.0, 2.3).
        if (testCase.InitialTemplate is null && testCase.InitialMode is null && testCase.ContextSource?.File is null)
        {
            map = map.Put(
                XdmItem.FromString("initial-template"),
                XdmSequence.Create(XdmItem.FromString("Q{http://www.w3.org/1999/XSL/Transform}initial-template"))
            );
        }

        if (testCase.ContextSource?.File is { } contextFile)
        {
            var node = XdmItem.FromNode(
                new XPathNode(
                    XmlDocumentLoader
                        .LoadFromMemory(
                            File.ReadAllBytes(contextFile),
                            XmlReaderOptions.Default.WithDtdProcessing(true),
                            new Uri(contextFile)
                        )
                        .Document
                )
            );
            map = map.Put(XdmItem.FromString("global-context-item"), XdmSequence.Create(node));
            if (testCase.InitialTemplate is null)
            {
                map = map.Put(XdmItem.FromString("source-node"), XdmSequence.Create(node));
            }
        }

        map = WithParams(map, "stylesheet-params", testCase.Params.Where(p => !p.IsStatic));
        map = WithParams(map, "static-params", testCase.Params.Where(p => p.IsStatic));
        return map.ToSequence();
    }

    private static XdmMap WithParams(XdmMap map, string key, IEnumerable<Xslt30Param> parameters)
    {
        var values = XdmMap.Empty;
        var any = false;
        foreach (var parameter in parameters)
        {
            values = values.Put(QName(parameter.Name, parameter.Namespaces), Evaluate(parameter));
            any = true;
        }

        return any ? map.Put(XdmItem.FromString(key), values.ToSequence()) : map;
    }

    // A lexical QName with a prefix becomes the EQName Q{uri}local; an unprefixed name has no namespace.
    private static string ExpandedName(string lexical, IReadOnlyDictionary<string, string> namespaces)
    {
        var colon = lexical.IndexOf(':', StringComparison.Ordinal);
        return colon > 0 && namespaces.TryGetValue(lexical[..colon], out var uri)
            ? $"Q{{{uri}}}{lexical[(colon + 1)..]}"
            : lexical;
    }

    private static XdmItem QName(string lexical, IReadOnlyDictionary<string, string> namespaces)
    {
        var name = ExpandedName(lexical, namespaces);
        var uri = name.StartsWith("Q{", StringComparison.Ordinal)
            ? name[2..name.IndexOf('}', StringComparison.Ordinal)]
            : string.Empty;
        var local = name.StartsWith("Q{", StringComparison.Ordinal)
            ? name[(name.IndexOf('}', StringComparison.Ordinal) + 1)..]
            : name;
        return Evaluate($"QName('{uri}', '{local}')", namespaces)[0];
    }

    private static XdmSequence Evaluate(Xslt30Param parameter) =>
        parameter.Select is null ? XdmSequence.Empty : Evaluate(parameter.Select, parameter.Namespaces);

    private static XdmSequence Evaluate(string expression, IReadOnlyDictionary<string, string> namespaces)
    {
        var builder = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V31);
        foreach (var (prefix, uri) in namespaces)
        {
            if (prefix.Length > 0)
            {
                _ = builder.WithNamespace(prefix, uri);
            }
        }

        using var context = new XPathEvaluationContext();
        var compiled = XPathExpression.TryCompile(expression.AsSpan(), builder.Build(), XPathEngine.AllSlots);
        return compiled.Success
            ? compiled.Expression!.Evaluate(context)
            : throw new InvalidOperationException(
                $"The expression '{expression}' does not compile: {compiled.Diagnostic.Message}"
            );
    }
}
