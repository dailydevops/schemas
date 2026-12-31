namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Collections.Generic;

/// <summary>The static rules of Invisible XML 1.0: every rule is defined once, every nonterminal is defined, and every character set is well formed.</summary>
internal static class IxmlValidator
{
    private static readonly HashSet<string> Classes = new(StringComparer.Ordinal)
    {
        "L",
        "Lu",
        "Ll",
        "Lt",
        "Lm",
        "Lo",
        "M",
        "Mn",
        "Mc",
        "Me",
        "N",
        "Nd",
        "Nl",
        "No",
        "P",
        "Pc",
        "Pd",
        "Ps",
        "Pe",
        "Pi",
        "Pf",
        "Po",
        "S",
        "Sm",
        "Sc",
        "Sk",
        "So",
        "Z",
        "Zs",
        "Zl",
        "Zp",
        "C",
        "Cc",
        "Cf",
        "Cs",
        "Co",
        "Cn",
    };

    /// <summary>Determines whether a string names a Unicode general category or a major class of them.</summary>
    internal static bool IsClass(string code) => Classes.Contains(code);

    /// <summary>Checks a grammar.</summary>
    /// <param name="grammar">The grammar.</param>
    /// <exception cref="IxmlGrammarException">A static rule is broken.</exception>
    internal static void Validate(IxmlGrammar grammar)
    {
        if (grammar.Rules.Count == 0)
        {
            throw new IxmlGrammarException("A grammar needs at least one rule");
        }

        var defined = new HashSet<string>(StringComparer.Ordinal);
        foreach (var rule in grammar.Rules)
        {
            if (!defined.Add(rule.Name))
            {
                throw new IxmlGrammarException("The nonterminal '" + rule.Name + "' is defined twice");
            }
        }

        foreach (var rule in grammar.Rules)
        {
            if (rule.Alts.Count == 0)
            {
                throw new IxmlGrammarException("The rule '" + rule.Name + "' has no alternative");
            }

            foreach (var alt in rule.Alts)
            {
                CheckAlt(alt, defined);
            }
        }
    }

    private static void CheckAlt(List<IxmlTerm> alt, HashSet<string> defined)
    {
        foreach (var term in alt)
        {
            CheckTerm(term, defined);
        }
    }

    private static void CheckTerm(IxmlTerm term, HashSet<string> defined)
    {
        switch (term)
        {
            case IxmlNonterminal nonterminal when !defined.Contains(nonterminal.Name):
                throw new IxmlGrammarException("The nonterminal '" + nonterminal.Name + "' is not defined");
            case IxmlCharSet set:
                foreach (var member in set.Members)
                {
                    if (member.Kind == IxmlMemberKind.Class && !Classes.Contains(member.Text))
                    {
                        throw new IxmlGrammarException("'" + member.Text + "' is not a Unicode character class");
                    }

                    if (member.Kind == IxmlMemberKind.Range && member.From > member.To)
                    {
                        throw new IxmlGrammarException("A range ends before it starts");
                    }
                }

                break;
            case IxmlGroup group:
                if (group.Alts.Count == 0)
                {
                    throw new IxmlGrammarException("A group has no alternative");
                }

                foreach (var alt in group.Alts)
                {
                    CheckAlt(alt, defined);
                }

                break;
            case IxmlOption option:
                CheckTerm(option.Factor, defined);
                break;
            case IxmlRepeat repeat:
                CheckTerm(repeat.Factor, defined);
                if (repeat.Separator is { } separator)
                {
                    CheckTerm(separator, defined);
                }

                break;
        }
    }
}
