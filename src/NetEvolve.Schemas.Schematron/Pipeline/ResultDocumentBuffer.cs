namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Serialization;
using NetEvolve.Schemas.Schematron.Xslt.Transform;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The result documents of one validation run: each is checked and serialized when the instruction runs, and all are handed to the
/// writer of the host only when the run completed (#2717).
/// </summary>
internal sealed class ResultDocumentBuffer : IXsltResultDocuments
{
    private readonly ResultDocumentSettings _settings;
    private readonly List<SchematronResultDocument> _documents = [];
    private readonly HashSet<string> _paths = new(StringComparer.OrdinalIgnoreCase);
    private long _size;

    internal ResultDocumentBuffer(ResultDocumentSettings settings) => _settings = settings;

    /// <inheritdoc />
    public bool TryAdd(
        string href,
        XdmItem document,
        XdmMap? serialization,
        string? format,
        string[]? characterMaps,
        string owner,
        DocumentLocation location,
        out SchematronProblem problem
    )
    {
        problem = default;
        var reason =
            href.Length == 0
                ? "xsl:result-document needs an href: a validation run has no principal output."
                : ResultDocumentPath.Check(href);
        if (reason is not null)
        {
            problem = new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, reason, location);
            return false;
        }

        if (!_paths.Add(href))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.EvaluationFailed,
                $"Two result documents have the path '{href}' (XTDE1490).",
                location,
                "XTDE1490"
            );
            return false;
        }

        if (_documents.Count >= _settings.Limits.MaxDocuments)
        {
            problem = Limit("The run has more result documents than MaxDocuments allows.", location);
            return false;
        }

        string method;
        byte[] content;
        try
        {
            var map = XsltStylesheetRunner.DocumentParameters(
                _settings.Definitions,
                serialization,
                format,
                characterMaps,
                owner,
                null
            );
            var sequence = XdmSequence.Create(document);
            var parameters = SerializationParameters.Read(
                XsltSerializationDefaults.Apply(map, in sequence, _settings.Profile).ToSequence(),
                _settings.Profile
            );
            method = NameOf(parameters.Method);
            var text = SerializeFunction.SerializeItems(in sequence, parameters, XPathLimits.Default);
            content = Encode(text, parameters.Encoding ?? new UTF8Encoding(false), map);
        }
        catch (XPathException failure)
        {
            problem = new SchematronProblem(SchematronDiagnosticCodes.EvaluationFailed, failure.Message, location);
            return false;
        }

        _size += content.Length;
        if (_size > _settings.Limits.MaxTotalSize)
        {
            problem = Limit("The result documents of the run are larger than MaxTotalSize allows.", location);
            return false;
        }

        _documents.Add(new SchematronResultDocument(href, method, content));
        return true;
    }

    /// <summary>Hands the documents to the writer; a failure is a problem and stops the writing.</summary>
    internal void Commit(IProblemSink problems, CancellationToken cancellationToken)
    {
        foreach (var document in _documents)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                _settings.Writer.Write(in document, cancellationToken);
            }
            catch (Exception failure) when (failure is not OperationCanceledException)
            {
                var problem = new SchematronProblem(
                    SchematronDiagnosticCodes.ResultDocumentWriteFailed,
                    $"The result document '{document.RelativePath}' was not written: {failure.GetType().Name}.",
                    default
                );
                problems.Add(in problem);
                return;
            }
        }
    }

    private static string NameOf(SerializationMethod method) =>
        method switch
        {
            SerializationMethod.Text => "text",
            SerializationMethod.Html => "html",
            SerializationMethod.Xhtml => "xhtml",
            SerializationMethod.Json => "json",
            SerializationMethod.Adaptive => "adaptive",
            _ => "xml",
        };

    private static SchematronProblem Limit(string message, DocumentLocation location) =>
        new(SchematronDiagnosticCodes.EvaluationLimitStop, message, location);

    // The byte-order mark has an effect only here, where the string becomes bytes.
    private static byte[] Encode(string text, Encoding encoding, XdmMap parameters)
    {
        var bytes = encoding.GetBytes(text);
        if (
            !parameters.TryGet(XdmItem.FromString("byte-order-mark"), out var flag)
            || flag.Count != 1
            || !flag[0].TryGetBoolean(out var mark)
            || !mark
        )
        {
            return bytes;
        }

        var preamble =
            encoding.CodePage == Encoding.UTF8.CodePage ? Encoding.UTF8.GetPreamble() : encoding.GetPreamble();
        var result = new byte[preamble.Length + bytes.Length];
        preamble.CopyTo(result, 0);
        bytes.CopyTo(result, preamble.Length);
        return result;
    }
}

/// <summary>What a compiled schema needs to write result documents.</summary>
internal sealed class ResultDocumentSettings(
    ISchematronResultDocumentWriter writer,
    SchematronResultDocumentLimits limits,
    XsltOutputDefinitions definitions,
    SerializationProfile profile
)
{
    internal ISchematronResultDocumentWriter Writer { get; } = writer;

    internal SchematronResultDocumentLimits Limits { get; } = limits;

    internal XsltOutputDefinitions Definitions { get; } = definitions;

    internal SerializationProfile Profile { get; } = profile;
}
