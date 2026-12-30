namespace NetEvolve.Schemas.XPath.Functions.InvisibleXml;

using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// A grammar lowered to plain productions: groups, options, repetitions, and insertions become helper nonterminals, and a literal becomes
/// one terminal per character, so no construct copies another. Immutable after <see cref="Compile"/>.
/// </summary>
internal sealed class IxmlProgram
{
    /// <summary>The most productions a grammar may lower to.</summary>
    internal const int MaxProductions = 200_000;

    private static readonly Dictionary<string, uint> ClassMasks = BuildClassMasks();

    private readonly List<string> _names = [];
    private readonly List<IxmlRole> _roles = [];
    private readonly List<string?> _insertions = [];
    private readonly List<List<int>> _productionsOf = [];
    private readonly List<int> _lhs = [];
    private readonly List<IxmlSymbol[]> _rhs = [];
    private readonly List<IxmlTerminal> _terminals = [];
    private readonly Dictionary<int, int> _singleCharacters = [];
    private readonly Dictionary<string, int> _insertionIds = new(StringComparer.Ordinal);
    private int _helpers;

    private IxmlProgram() { }

    /// <summary>Gets the name of every nonterminal; the start nonterminal is zero.</summary>
    internal string[] Names { get; private set; } = [];

    /// <summary>Gets the default role of every nonterminal, from the mark of its rule.</summary>
    internal IxmlRole[] Roles { get; private set; } = [];

    /// <summary>Gets the text of every insertion nonterminal, <see langword="null"/> for the others.</summary>
    internal string?[] Insertions { get; private set; } = [];

    /// <summary>Gets the production numbers of every nonterminal.</summary>
    internal int[][] ProductionsOf { get; private set; } = [];

    /// <summary>Gets the left-hand side of every production.</summary>
    internal int[] Lhs { get; private set; } = [];

    /// <summary>Gets the right-hand side of every production.</summary>
    internal IxmlSymbol[][] Rhs { get; private set; } = [];

    /// <summary>Gets the terminals.</summary>
    internal IxmlTerminal[] Terminals { get; private set; } = [];

    /// <summary>Gets the first dotted-rule number of every production; production <c>p</c> owns the numbers from there for its length plus one.</summary>
    internal int[] DotBase { get; private set; } = [];

    /// <summary>Gets the production of every dotted-rule number.</summary>
    internal int[] DotProduction { get; private set; } = [];

    /// <summary>Compiles a validated grammar.</summary>
    /// <param name="grammar">The grammar, checked by <see cref="IxmlValidator"/>.</param>
    /// <returns>The program.</returns>
    /// <exception cref="Errors.XPathException">The grammar lowers to more than <see cref="MaxProductions"/> productions.</exception>
    internal static IxmlProgram Compile(IxmlGrammar grammar)
    {
        var program = new IxmlProgram();
        var ids = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var rule in grammar.Rules)
        {
            ids.Add(rule.Name, program.NewNonterminal(rule.Name, RoleOf(rule.Mark), null));
        }

        foreach (var rule in grammar.Rules)
        {
            foreach (var alt in rule.Alts)
            {
                program.AddProduction(ids[rule.Name], program.LowerAlt(alt, ids));
            }
        }

        program.Seal();
        return program;
    }

    private void Seal()
    {
        Names = [.. _names];
        Roles = [.. _roles];
        Insertions = [.. _insertions];
        Lhs = [.. _lhs];
        Rhs = [.. _rhs];
        Terminals = [.. _terminals];
        ProductionsOf = new int[_productionsOf.Count][];
        for (var i = 0; i < ProductionsOf.Length; i++)
        {
            ProductionsOf[i] = [.. _productionsOf[i]];
        }

        DotBase = new int[Rhs.Length];
        var total = 0;
        for (var p = 0; p < Rhs.Length; p++)
        {
            DotBase[p] = total;
            total += Rhs[p].Length + 1;
        }

        DotProduction = new int[total];
        for (var p = 0; p < Rhs.Length; p++)
        {
            for (var d = 0; d <= Rhs[p].Length; d++)
            {
                DotProduction[DotBase[p] + d] = p;
            }
        }
    }

    private static IxmlRole RoleOf(char mark) =>
        mark switch
        {
            '-' => IxmlRole.Hidden,
            '@' => IxmlRole.Attribute,
            _ => IxmlRole.Element,
        };

    private int NewNonterminal(string name, IxmlRole role, string? insertion)
    {
        _names.Add(name);
        _roles.Add(role);
        _insertions.Add(insertion);
        _productionsOf.Add([]);
        return _names.Count - 1;
    }

    private int NewHelper() =>
        NewNonterminal("$" + (++_helpers).ToString(CultureInfo.InvariantCulture), IxmlRole.Hidden, null);

    private void AddProduction(int lhs, List<IxmlSymbol> rhs)
    {
        if (_lhs.Count >= MaxProductions)
        {
            throw IxmlErrors.Limit(
                "grammar size of " + MaxProductions.ToString(CultureInfo.InvariantCulture) + " productions"
            );
        }

        _productionsOf[lhs].Add(_lhs.Count);
        _lhs.Add(lhs);
        _rhs.Add([.. rhs]);
    }

    private List<IxmlSymbol> LowerAlt(List<IxmlTerm> alt, Dictionary<string, int> ids)
    {
        var symbols = new List<IxmlSymbol>();
        foreach (var term in alt)
        {
            Lower(term, symbols, ids);
        }

        return symbols;
    }

    private void Lower(IxmlTerm term, List<IxmlSymbol> into, Dictionary<string, int> ids)
    {
        switch (term)
        {
            case IxmlNonterminal nonterminal:
                var id = ids[nonterminal.Name];
                into.Add(new IxmlSymbol(id, nonterminal.Mark == '\0' ? _roles[id] : RoleOf(nonterminal.Mark)));
                break;
            case IxmlLiteral literal:
                var role = literal.Mark == '-' ? IxmlRole.Hide : IxmlRole.Show;
                foreach (var point in CodePoints.Decode(literal.Text))
                {
                    into.Add(new IxmlSymbol(SingleCharacter(point), role));
                }

                break;
            case IxmlCharSet set:
                into.Add(new IxmlSymbol(Set(set), set.Mark == '-' ? IxmlRole.Hide : IxmlRole.Show));
                break;
            case IxmlInsertion insertion:
                if (!_insertionIds.TryGetValue(insertion.Text, out var inserted))
                {
                    inserted = NewNonterminal("$insertion", IxmlRole.Insertion, insertion.Text);
                    AddProduction(inserted, []);
                    _insertionIds.Add(insertion.Text, inserted);
                }

                into.Add(new IxmlSymbol(inserted, IxmlRole.Insertion));
                break;
            case IxmlGroup group:
                var groupId = NewHelper();
                foreach (var alt in group.Alts)
                {
                    AddProduction(groupId, LowerAlt(alt, ids));
                }

                into.Add(new IxmlSymbol(groupId, IxmlRole.Hidden));
                break;
            case IxmlOption option:
                var optionId = NewHelper();
                var factor = new List<IxmlSymbol>();
                Lower(option.Factor, factor, ids);
                AddProduction(optionId, factor);
                AddProduction(optionId, []);
                into.Add(new IxmlSymbol(optionId, IxmlRole.Hidden));
                break;
            case IxmlRepeat repeat:
                LowerRepeat(repeat, into, ids);
                break;
        }
    }

    // f+ is  P: f | P, sep, f   (left recursive, so Earley items stay linear); f* is  Q: | P.  The factor and the separator are lowered once.
    private void LowerRepeat(IxmlRepeat repeat, List<IxmlSymbol> into, Dictionary<string, int> ids)
    {
        var factor = new List<IxmlSymbol>();
        Lower(repeat.Factor, factor, ids);
        var separator = new List<IxmlSymbol>();
        if (repeat.Separator is { } term)
        {
            Lower(term, separator, ids);
        }

        var many = NewHelper();
        AddProduction(many, factor);
        var recursive = new List<IxmlSymbol> { new(many, IxmlRole.Hidden) };
        recursive.AddRange(separator);
        recursive.AddRange(factor);
        AddProduction(many, recursive);
        if (repeat.AtLeastOne)
        {
            into.Add(new IxmlSymbol(many, IxmlRole.Hidden));
            return;
        }

        var optional = NewHelper();
        AddProduction(optional, []);
        AddProduction(optional, [new IxmlSymbol(many, IxmlRole.Hidden)]);
        into.Add(new IxmlSymbol(optional, IxmlRole.Hidden));
    }

    private int SingleCharacter(int point)
    {
        if (!_singleCharacters.TryGetValue(point, out var index))
        {
            index = ~_terminals.Count;
            _terminals.Add(new IxmlTerminal(false, [point, point], 0));
            _singleCharacters.Add(point, index);
        }

        return index;
    }

    private int Set(IxmlCharSet set)
    {
        var ranges = new List<int>();
        uint categories = 0;
        foreach (var member in set.Members)
        {
            switch (member.Kind)
            {
                case IxmlMemberKind.String:
                    foreach (var point in CodePoints.Decode(member.Text))
                    {
                        ranges.Add(point);
                        ranges.Add(point);
                    }

                    break;
                case IxmlMemberKind.Hex:
                case IxmlMemberKind.Range:
                    ranges.Add(member.From);
                    ranges.Add(member.To);
                    break;
                default:
                    categories |= ClassMasks[member.Text];
                    break;
            }
        }

        _terminals.Add(new IxmlTerminal(set.IsExclusion, [.. ranges], categories));
        return ~(_terminals.Count - 1);
    }

    private static Dictionary<string, uint> BuildClassMasks()
    {
        var masks = new Dictionary<string, uint>(StringComparer.Ordinal)
        {
            ["Lu"] = Bit(UnicodeCategory.UppercaseLetter),
            ["Ll"] = Bit(UnicodeCategory.LowercaseLetter),
            ["Lt"] = Bit(UnicodeCategory.TitlecaseLetter),
            ["Lm"] = Bit(UnicodeCategory.ModifierLetter),
            ["Lo"] = Bit(UnicodeCategory.OtherLetter),
            ["Mn"] = Bit(UnicodeCategory.NonSpacingMark),
            ["Mc"] = Bit(UnicodeCategory.SpacingCombiningMark),
            ["Me"] = Bit(UnicodeCategory.EnclosingMark),
            ["Nd"] = Bit(UnicodeCategory.DecimalDigitNumber),
            ["Nl"] = Bit(UnicodeCategory.LetterNumber),
            ["No"] = Bit(UnicodeCategory.OtherNumber),
            ["Pc"] = Bit(UnicodeCategory.ConnectorPunctuation),
            ["Pd"] = Bit(UnicodeCategory.DashPunctuation),
            ["Ps"] = Bit(UnicodeCategory.OpenPunctuation),
            ["Pe"] = Bit(UnicodeCategory.ClosePunctuation),
            ["Pi"] = Bit(UnicodeCategory.InitialQuotePunctuation),
            ["Pf"] = Bit(UnicodeCategory.FinalQuotePunctuation),
            ["Po"] = Bit(UnicodeCategory.OtherPunctuation),
            ["Sm"] = Bit(UnicodeCategory.MathSymbol),
            ["Sc"] = Bit(UnicodeCategory.CurrencySymbol),
            ["Sk"] = Bit(UnicodeCategory.ModifierSymbol),
            ["So"] = Bit(UnicodeCategory.OtherSymbol),
            ["Zs"] = Bit(UnicodeCategory.SpaceSeparator),
            ["Zl"] = Bit(UnicodeCategory.LineSeparator),
            ["Zp"] = Bit(UnicodeCategory.ParagraphSeparator),
            ["Cc"] = Bit(UnicodeCategory.Control),
            ["Cf"] = Bit(UnicodeCategory.Format),
            ["Cs"] = Bit(UnicodeCategory.Surrogate),
            ["Co"] = Bit(UnicodeCategory.PrivateUse),
            ["Cn"] = Bit(UnicodeCategory.OtherNotAssigned),
        };
        foreach (var major in new[] { 'L', 'M', 'N', 'P', 'S', 'Z', 'C' })
        {
            uint all = 0;
            foreach (var pair in masks)
            {
                if (pair.Key[0] == major)
                {
                    all |= pair.Value;
                }
            }

            masks[major.ToString()] = all;
        }

        return masks;
    }

    private static uint Bit(UnicodeCategory category) => 1u << (int)category;
}
