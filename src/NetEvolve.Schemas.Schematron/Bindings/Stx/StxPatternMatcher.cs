namespace NetEvolve.Schemas.Schematron.Bindings.Stx;

using System;
using System.Collections.Generic;

/// <summary>Matches a pattern against a streamed node and its open ancestors.</summary>
internal static class StxPatternMatcher
{
    /// <summary>Tests whether a node matches a pattern.</summary>
    /// <param name="pattern">The pattern.</param>
    /// <param name="chain">The open elements from the root down, then the node itself last. Empty stands for the document node.</param>
    /// <returns><see langword="true"/> when the node matches.</returns>
    internal static bool IsMatch(StxPattern pattern, IReadOnlyList<StxNodeEvent> chain)
    {
        ArgumentNullException.ThrowIfNull(pattern);
        ArgumentNullException.ThrowIfNull(chain);

        foreach (var path in pattern.Alternatives)
        {
            // "/" alone has no steps and matches only the document node.
            var matched =
                path.Steps.Count == 0
                    ? chain.Count == 0
                    : chain.Count > 0 && MatchStep(path, path.Steps.Count - 1, chain, chain.Count - 1);
            if (matched)
            {
                return true;
            }
        }

        return false;
    }

    // Matches steps[i] against chain[j], then the rest of the steps against the ancestors; recursion depth is bounded by the pattern length.
    private static bool MatchStep(StxPathPattern path, int i, IReadOnlyList<StxNodeEvent> chain, int j)
    {
        var step = path.Steps[i];
        if (!MatchTest(step, chain[j]))
        {
            return false;
        }

        if (i == 0)
        {
            // Relative: anywhere. Absolute: after "//" anywhere, after "/" directly below the document node.
            return !path.IsAbsolute || step.AfterDescendantSeparator || j == 0;
        }

        if (!step.AfterDescendantSeparator)
        {
            return j > 0 && MatchStep(path, i - 1, chain, j - 1);
        }

        for (var k = j - 1; k >= 0; k--)
        {
            if (MatchStep(path, i - 1, chain, k))
            {
                return true;
            }
        }

        return false;
    }

    // ponytail: prefixes are compared lexically (the pattern has no namespace context); resolve by URI once the binding supplies in-scope namespaces.
    private static bool MatchTest(StxPatternStep step, StxNodeEvent node)
    {
        var test = step.Test;
        if (step.IsAttribute != (node.Kind == StxNodeKind.Attribute))
        {
            return false;
        }

        return test.Kind switch
        {
            StxNodeTestKind.Name => IsNamed(step, node)
                && string.Equals(test.Prefix, node.Prefix, StringComparison.Ordinal)
                && string.Equals(test.LocalName, node.LocalName, StringComparison.Ordinal),
            StxNodeTestKind.AnyName => IsNamed(step, node),
            StxNodeTestKind.AnyLocalName => IsNamed(step, node)
                && string.Equals(test.Prefix, node.Prefix, StringComparison.Ordinal),
            StxNodeTestKind.AnyPrefix => IsNamed(step, node)
                && string.Equals(test.LocalName, node.LocalName, StringComparison.Ordinal),
            StxNodeTestKind.Node => true,
            StxNodeTestKind.Text => node.Kind is StxNodeKind.Text or StxNodeKind.Cdata,
            StxNodeTestKind.Cdata => node.Kind == StxNodeKind.Cdata,
            StxNodeTestKind.Comment => node.Kind == StxNodeKind.Comment,
            StxNodeTestKind.ProcessingInstruction => node.Kind == StxNodeKind.ProcessingInstruction
                && (test.LocalName is null || string.Equals(test.LocalName, node.LocalName, StringComparison.Ordinal)),
            _ => false,
        };
    }

    // The name axis of the step: attributes for "@", elements otherwise. The attribute/element split is already checked.
    private static bool IsNamed(StxPatternStep step, StxNodeEvent node) =>
        node.Kind == (step.IsAttribute ? StxNodeKind.Attribute : StxNodeKind.Element);
}
