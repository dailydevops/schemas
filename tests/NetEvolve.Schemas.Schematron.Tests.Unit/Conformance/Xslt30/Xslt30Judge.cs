namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Xml.Linq;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Decides the assertions of a case against what the run produced. A case passes only when every assertion is one the judge knows and holds:
/// <c>assert-xml</c>, <c>assert</c>, <c>assert-string-value</c>, <c>error</c>, <c>all-of</c>, and <c>any-of</c>. Any other kind
/// (<c>assert-message</c>, <c>assert-result-document</c>, the serialization assertions) fails with a reason and is never counted as a pass.
/// </summary>
internal static class Xslt30Judge
{
    private static readonly XNamespace Ns = "http://www.w3.org/2012/10/xslt-test-catalog";
    private static readonly XPathQName ResultName = new(string.Empty, "result");

    public static Xslt30Verdict Judge(XElement result, Xslt30Observation observation)
    {
        var children = result.Elements().ToList();
        return children.Count == 0
            ? new Xslt30Verdict(false, "The case states no assertion.")
            : All(children, observation);
    }

    private static Xslt30Verdict All(IEnumerable<XElement> assertions, Xslt30Observation observation)
    {
        foreach (var assertion in assertions)
        {
            var verdict = One(assertion, observation);
            if (!verdict.Passed)
            {
                return verdict;
            }
        }

        return new Xslt30Verdict(true, null);
    }

    private static Xslt30Verdict One(XElement assertion, Xslt30Observation observation)
    {
        var kind = assertion.Name.LocalName;
        if (kind == "error")
        {
            return Error(assertion, observation);
        }

        if (kind == "all-of")
        {
            return All(assertion.Elements(), observation);
        }

        if (kind == "any-of")
        {
            var reasons = new List<string>();
            foreach (var child in assertion.Elements())
            {
                var verdict = One(child, observation);
                if (verdict.Passed)
                {
                    return verdict;
                }

                reasons.Add(verdict.Reason ?? "failed");
            }

            return new Xslt30Verdict(false, "No alternative of any-of holds: " + string.Join(" | ", reasons));
        }

        if (kind is not ("assert-xml" or "assert" or "assert-string-value"))
        {
            return new Xslt30Verdict(false, $"The assertion '{kind}' is not supported by the judge.");
        }

        if (!observation.Succeeded)
        {
            return new Xslt30Verdict(
                false,
                $"The run failed ({string.Join(",", observation.Codes)}): {observation.Message}"
            );
        }

        return kind switch
        {
            "assert" => Assert(assertion, observation),
            "assert-string-value" => StringValue(assertion, observation),
            _ => Xml(assertion, observation),
        };
    }

    private static Xslt30Verdict Error(XElement assertion, Xslt30Observation observation)
    {
        if (observation.Succeeded)
        {
            return new Xslt30Verdict(
                false,
                $"An error {(string?)assertion.Attribute("code")} was expected, the run succeeded."
            );
        }

        var code = (string?)assertion.Attribute("code") ?? "*";
        return (code == "*" && observation.IsSpecifiedError) || observation.Codes.Contains(code, StringComparer.Ordinal)
            ? new Xslt30Verdict(true, null)
            : new Xslt30Verdict(
                false,
                $"The error {code} was expected, the run raised {string.Join(",", observation.Codes)}."
            );
    }

    private static Xslt30Verdict Assert(XElement assertion, Xslt30Observation observation) =>
        Evaluate($"boolean({assertion.Value})", assertion, observation, out var sequence) is { } failure ? failure
        : sequence.Count == 1 && sequence[0].TryGetBoolean(out var holds) && holds ? new Xslt30Verdict(true, null)
        : new Xslt30Verdict(false, $"The assertion '{assertion.Value.Trim()}' does not hold.");

    private static Xslt30Verdict StringValue(XElement assertion, Xslt30Observation observation)
    {
        if (Evaluate("string($result)", assertion, observation, out var sequence) is { } failure)
        {
            return failure;
        }

        _ = sequence[0].TryGetString(out var actual);
        var expected = assertion.Value;
        if ((string?)assertion.Attribute("normalize-space") is "true" or "yes")
        {
            actual = string.Join(
                " ",
                (actual ?? string.Empty).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)
            );
            expected = string.Join(" ", expected.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
        }

        return string.Equals(actual, expected, StringComparison.Ordinal)
            ? new Xslt30Verdict(true, null)
            : new Xslt30Verdict(false, $"The string value is '{actual}', expected '{expected}'.");
    }

    private static Xslt30Verdict Xml(XElement assertion, Xslt30Observation observation)
    {
        if (
            Evaluate(
                "serialize($result, map{'method':'xml','omit-xml-declaration':true(),'indent':false()})",
                assertion,
                observation,
                out var sequence
            ) is
            { } failure
        )
        {
            return failure;
        }

        _ = sequence[0].TryGetString(out var actual);
        try
        {
            var expected = Xslt30CanonicalXml.Of(assertion.Value);
            var canonical = Xslt30CanonicalXml.Of(actual ?? string.Empty);
            return expected == canonical
                ? new Xslt30Verdict(true, null)
                : new Xslt30Verdict(false, $"The result is {canonical}, expected {expected}.");
        }
        catch (System.Xml.XmlException exception)
        {
            return new Xslt30Verdict(false, "The result or the expected XML is not well formed: " + exception.Message);
        }
    }

    // Returns a failing verdict, or null with the value in the out parameter.
    private static Xslt30Verdict? Evaluate(
        string expression,
        XElement assertion,
        Xslt30Observation observation,
        out XdmSequence value
    )
    {
        value = default;
        var builder = XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V31);
        foreach (var (prefix, uri) in Namespaces(assertion))
        {
            _ = builder.WithNamespace(prefix, uri);
        }

        var compiled = XPathExpression.TryCompile(
            expression.AsSpan(),
            builder.WithVariable(ResultName).Build(),
            XPathEngine.AllSlots
        );
        if (!compiled.Success)
        {
            return new Xslt30Verdict(
                false,
                $"The expression does not compile: {compiled.Diagnostic.Code} {compiled.Diagnostic.Message}"
            );
        }

        using var context = new XPathEvaluationContext();
        context.SetContextItem(observation.Document!.Value);
        context.Variables.Set(ResultName, XdmSequence.Create(observation.Document!.Value));
        var result = compiled.Expression!.TryEvaluate(context);
        if (result.Status != XPathEvaluationStatus.Ok)
        {
            return new Xslt30Verdict(
                false,
                $"The expression does not evaluate: {result.Diagnostic.Code} {result.Diagnostic.Message}"
            );
        }

        value = result.Value;
        return null;
    }

    private static IEnumerable<KeyValuePair<string, string>> Namespaces(XElement assertion)
    {
        var scope = Xslt30TestSetReader.InScope(assertion);
        foreach (
            var (prefix, uri) in new[]
            {
                ("xs", "http://www.w3.org/2001/XMLSchema"),
                ("map", "http://www.w3.org/2005/xpath-functions/map"),
                ("array", "http://www.w3.org/2005/xpath-functions/array"),
                ("math", "http://www.w3.org/2005/xpath-functions/math"),
                ("fn", "http://www.w3.org/2005/xpath-functions"),
            }
        )
        {
            _ = scope.TryAdd(prefix, uri);
        }

        return scope.Where(p => p.Key.Length > 0 && p.Value != Ns.NamespaceName);
    }
}
