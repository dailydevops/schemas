namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.XPath.Api;

/// <summary>A host function that the caller registered for one build (#1371), with the prefix that binds it to a namespace.</summary>
/// <param name="function">The function.</param>
/// <param name="prefix">The prefix of a namespace declaration of the schema, or <see langword="null"/> or empty for none.</param>
internal sealed class HostFunctionRegistration(XPathHostFunction function, string? prefix)
{
    internal XPathHostFunction Function { get; } = function;

    internal string? Prefix { get; } = prefix;

    /// <summary>
    /// Resolves the registrations against a schema: a registration whose prefix the schema declares takes that namespace, any other
    /// keeps the expanded name of its function.
    /// </summary>
    /// <param name="registrations">The registrations in call order.</param>
    /// <param name="schema">The effective schema.</param>
    /// <returns>The functions to add to the static context.</returns>
    internal static List<XPathHostFunction> Resolve(
        IReadOnlyList<HostFunctionRegistration> registrations,
        SchematronSchema schema
    )
    {
        var functions = new List<XPathHostFunction>(registrations.Count);
        foreach (var registration in registrations)
        {
            var function = registration.Function;
            var prefix = registration.Prefix;
            var bound = function;
            if (!string.IsNullOrEmpty(prefix))
            {
                for (var i = schema.Namespaces.Count - 1; i >= 0; i--)
                {
                    if (string.Equals(schema.Namespaces[i].Prefix, prefix, System.StringComparison.Ordinal))
                    {
                        bound = new Rebound(function, schema.Namespaces[i].NamespaceName);
                        break;
                    }
                }
            }

            functions.Add(bound);
        }

        return functions;
    }

    private sealed class Rebound(XPathHostFunction inner, string namespaceName)
        : XPathHostFunction(new XPathQName(namespaceName, inner.Name.LocalName), inner.MinArity, inner.MaxArity)
    {
        public override XPathVersionMask Versions => inner.Versions;

        public override XPathHostRequirements HostRequirements => inner.HostRequirements;

        public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation) => inner.Invoke(ref invocation);
    }
}
