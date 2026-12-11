namespace NetEvolve.Schemas.Schematron.Bindings.Stx.Interop;

using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using NetEvolve.Schemas.Formats;

/// <summary>Opens an instance as an <see cref="XmlReader"/> and streams it through <see cref="StxReaderEvaluator"/>; the only place of the stx run that touches System.Xml.</summary>
internal static class StxInstanceStream
{
    /// <summary>Streams one copy of the instance and reports every node matched by a rule.</summary>
    /// <param name="bytes">The instance as bytes, or <see langword="null"/> when it is text.</param>
    /// <param name="text">The instance as text, used when <paramref name="bytes"/> is <see langword="null"/>.</param>
    /// <param name="systemId">The system id of the instance.</param>
    /// <param name="limits">The limits of the validator.</param>
    /// <param name="rules">The rules.</param>
    /// <param name="failure">Receives the message and position when the instance is not well-formed or exceeds a limit; the stream then ends.</param>
    /// <param name="withPaths">Whether each hit carries the location path of its node.</param>
    /// <returns>The hits, produced lazily while the reader advances.</returns>
    internal static IEnumerable<StxRuleHit> Evaluate(
        byte[]? bytes,
        string? text,
        string? systemId,
        ValidationLimits limits,
        IReadOnlyList<StxRule> rules,
        StxInstanceFailure failure,
        bool withPaths = false
    )
    {
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            XmlResolver = null,
            MaxCharactersInDocument = limits.MaxInputSize,
            MaxCharactersFromEntities = limits.MaxEntityExpansion,
            CloseInput = true,
        };
        using var reader = bytes is not null
            ? XmlReader.Create(new MemoryStream(bytes), settings, systemId)
            : XmlReader.Create(new StringReader(text!), settings, systemId);
        using var hits = StxReaderEvaluator
            .Evaluate(reader, rules, limits.MaxDepth, limits.MaxAttributesPerElement, withPaths)
            .GetEnumerator();
        while (true)
        {
            try
            {
                if (!hits.MoveNext())
                {
                    yield break;
                }
            }
            catch (StxLimitException error)
            {
                (failure.Code, failure.Message, failure.Line, failure.Column) = (
                    error.Code,
                    error.Message,
                    error.Line,
                    error.Column
                );
                yield break;
            }
            catch (XmlException error)
            {
                (failure.Message, failure.Line, failure.Column) = (error.Message, error.LineNumber, error.LinePosition);
                yield break;
            }

            yield return hits.Current;
        }
    }
}
