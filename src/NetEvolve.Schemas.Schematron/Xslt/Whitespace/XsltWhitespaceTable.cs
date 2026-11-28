namespace NetEvolve.Schemas.Schematron.Xslt.Whitespace;

using System;
using System.Collections.Generic;

/// <summary>
/// The whitespace declarations of a stylesheet after the import precedence was applied (XSLT 2.0 section 4.3): the element name tests of
/// every <c>xsl:strip-space</c> and <c>xsl:preserve-space</c> with their precedence, default priority, and position. For an element name
/// the matching test with the highest import precedence wins, then the one with the highest priority, then the one that occurs last,
/// which is how the specification lets a processor recover from two equal matches.
/// </summary>
internal sealed class XsltWhitespaceTable
{
    private readonly Rule[] _rules;

    private XsltWhitespaceTable(Rule[] rules)
    {
        _rules = rules;
        foreach (var rule in rules)
        {
            HasStrip |= rule.Strip;
        }
    }

    /// <summary>Gets the table without a declaration.</summary>
    internal static XsltWhitespaceTable Empty { get; } = new([]);

    /// <summary>Gets a value indicating whether a declaration strips anything; without one no instance has a node to strip.</summary>
    internal bool HasStrip { get; }

    /// <summary>Determines whether the whitespace-only text children of an element are stripped by the declarations.</summary>
    /// <param name="namespaceName">The namespace name of the element, empty for none.</param>
    /// <param name="local">The local name of the element.</param>
    /// <returns><see langword="true"/> when the winning declaration is a <c>xsl:strip-space</c>.</returns>
    internal bool Strips(string namespaceName, string local)
    {
        ArgumentNullException.ThrowIfNull(namespaceName);
        ArgumentNullException.ThrowIfNull(local);

        var found = false;
        var best = default(Rule);
        foreach (var rule in _rules)
        {
            if (rule.Matches(namespaceName, local) && (!found || rule.Beats(best)))
            {
                best = rule;
                found = true;
            }
        }

        return found && best.Strip;
    }

    /// <summary>Collects the declarations of all modules and builds the table.</summary>
    internal sealed class Builder
    {
        private readonly List<Rule> _rules = [];

        /// <summary>Adds a declaration at the precedence of its module; the order of the calls is the order of the stylesheet.</summary>
        /// <param name="declaration">The declaration.</param>
        /// <param name="precedence">The import precedence; a higher value wins.</param>
        internal void Add(XsltWhitespaceDeclaration declaration, int precedence)
        {
            ArgumentNullException.ThrowIfNull(declaration);

            foreach (var test in declaration.Tests)
            {
                _rules.Add(new Rule(test, declaration.Strip, precedence, _rules.Count));
            }
        }

        /// <summary>Builds the table.</summary>
        /// <returns>The table, <see cref="Empty"/> when no declaration was added.</returns>
        internal XsltWhitespaceTable Build() => _rules.Count == 0 ? Empty : new XsltWhitespaceTable([.. _rules]);
    }

    private readonly struct Rule(XsltWhitespaceTest test, bool strip, int precedence, int order)
    {
        internal bool Strip { get; } = strip;

        private double Priority { get; } = test.Priority;

        private int Precedence { get; } = precedence;

        private int Order { get; } = order;

        internal bool Matches(string namespaceName, string local) => test.Matches(namespaceName, local);

        internal bool Beats(Rule other)
        {
            if (Precedence != other.Precedence)
            {
                return Precedence > other.Precedence;
            }

            return Priority != other.Priority ? Priority > other.Priority : Order > other.Order;
        }
    }
}
