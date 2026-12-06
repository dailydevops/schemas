namespace NetEvolve.Schemas.Xsd.Compilation;

using System;
using System.Buffers;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.SchemaDocuments;

/// <summary>
/// The order and number of the children of every schema element (the content models of the schema for schemas, Structures
/// appendix A), which the document grammar leaves out: it checks only that a child may appear at all and that an annotation
/// comes first.
/// </summary>
/// <remarks>
/// <para>
/// A content model is written as a list of child names with <c>?</c>, <c>*</c>, <c>+</c>, <c>|</c>, and parentheses, and is matched by
/// following the set of reachable positions in the child list, so no model can fail by backtracking. Only the children in the schema
/// namespace count; an element of another namespace is not a child of the model. The models of XSD 1.1 are the union of both
/// versions: a 1.1 element in a 1.0 schema is rejected by the strict 1.0 gate, not here.
/// </para>
/// <para>Limitation: the content of <c>annotation</c>, <c>appinfo</c>, and <c>documentation</c> is not checked.</para>
/// </remarks>
internal static class SchemaStructure
{
    private const string Facets =
        "(minExclusive|minInclusive|maxExclusive|maxInclusive|totalDigits|fractionDigits|length|minLength|maxLength|enumeration|whiteSpace|pattern|assertion|explicitTimezone|maxScale|minScale)";
    private const string Attributes = "(attribute|attributeGroup)* anyAttribute? assert*";
    private const string Particles = "(group|all|choice|sequence)?";

    // The elements whose only child is an annotation.
    private static readonly string[] LeafElements =
    [
        "include",
        "import",
        "attributeGroup@reference",
        "group@reference",
        "anyAttribute",
        "any",
        "selector",
        "field",
        "notation",
        "assert",
        "minExclusive",
        "minInclusive",
        "maxExclusive",
        "maxInclusive",
        "totalDigits",
        "fractionDigits",
        "maxScale",
        "minScale",
        "length",
        "minLength",
        "maxLength",
        "enumeration",
        "whiteSpace",
        "pattern",
        "assertion",
        "explicitTimezone",
    ];

    private static readonly Dictionary<string, Node> Models = Build();

    // A model never changes the list, so the many elements without children share one.
    private static readonly string[] NoNames = [];

    /// <summary>Tells whether the children of an element are in an order and number that its content model allows.</summary>
    /// <param name="node">The element, an element of the schema namespace.</param>
    /// <param name="version">
    /// The XSD version: under 1.1 a <c>unique</c>, <c>key</c>, or <c>keyref</c> with a <see langword="ref"/> attribute has no required selector and field;
    /// that it has none is the rule <c>src-identity-constraint.4</c> of the reference, not of the structure.
    /// </param>
    /// <returns><see langword="true"/> when the content is valid or the element has no content model.</returns>
    internal static bool IsValid(SchemaSyntaxNode node, XsdVersion version = XsdVersion.V10)
    {
        ArgumentNullException.ThrowIfNull(node);

        var key = KeyOf(node);
        if (version == XsdVersion.V11 && key is "unique" or "key" or "keyref" && node.FindAttribute("ref") is not null)
        {
            key = "identityConstraint@ref";
        }

        if (!Models.TryGetValue(key, out var model))
        {
            return true;
        }

        if (node.ChildCount == 0)
        {
            return model.Step(Positions.Start, NoNames, 0).Contains(0);
        }

        // The child names go into a pooled buffer, so checking an element allocates no list.
        var names = ArrayPool<string>.Shared.Rent(node.ChildCount);
        try
        {
            var count = 0;
            for (var i = 0; i < node.ChildCount; i++)
            {
                var child = node.GetChildNode(i);
                if (string.Equals(child.Name.NamespaceName, SchemaGrammar.Namespace, StringComparison.Ordinal))
                {
                    names[count++] = child.Name.LocalName;
                }
            }

            return model.Step(Positions.Start, names, count).Contains(count);
        }
        finally
        {
            ArrayPool<string>.Shared.Return(names, clearArray: true);
        }
    }

    /// <summary>Gets the content model of an element in a readable form.</summary>
    /// <param name="node">The element.</param>
    /// <returns>The model, <see langword="null"/> when the element has none.</returns>
    internal static string? DescribeModel(SchemaSyntaxNode node)
    {
        ArgumentNullException.ThrowIfNull(node);

        return Models.TryGetValue(KeyOf(node), out var model) ? model.Text : null;
    }

    // restriction, extension, group, and attributeGroup have one model per context.
    private static string KeyOf(SchemaSyntaxNode node)
    {
        var parent = node.Parent?.Name.LocalName ?? string.Empty;
        var name = node.Name.LocalName;
        return name switch
        {
            "restriction" => parent switch
            {
                "simpleType" => "restriction@simpleType",
                "simpleContent" => "restriction@simpleContent",
                _ => "restriction@complexContent",
            },
            "extension" => string.Equals(parent, "simpleContent", StringComparison.Ordinal)
                ? "extension@simpleContent"
                : "extension@complexContent",
            "group" => parent is "schema" or "redefine" or "override" ? "group@definition" : "group@reference",
            "attributeGroup" => parent is "schema" or "redefine" or "override"
                ? "attributeGroup@definition"
                : "attributeGroup@reference",
            _ => name,
        };
    }

    private static Dictionary<string, Node> Build()
    {
        var models = new Dictionary<string, Node>(StringComparer.Ordinal);
        AddDocumentModels(models);
        AddTypeModels(models);
        AddParticleModels(models);
        foreach (var name in LeafElements)
        {
            models.Add(name, Parse("annotation?"));
        }

        return models;
    }

    private static void AddDocumentModels(Dictionary<string, Node> models)
    {
        models["schema"] = Parse(
            "(include|import|redefine|override|annotation)* (defaultOpenContent annotation*)? ((simpleType|complexType|group|attributeGroup|element|attribute|notation) annotation*)*"
        );
        models["redefine"] = Parse("(annotation|simpleType|complexType|group|attributeGroup)*");
        models["override"] = Parse(
            "(annotation|simpleType|complexType|group|attributeGroup|element|attribute|notation)*"
        );
        models["openContent"] = Parse("annotation? any?");
        models["defaultOpenContent"] = Parse("annotation? any?");
    }

    private static void AddTypeModels(Dictionary<string, Node> models)
    {
        models["simpleType"] = Parse("annotation? (restriction|list|union)");
        models["restriction@simpleType"] = Parse($"annotation? simpleType? {Facets}*");
        models["list"] = Parse("annotation? simpleType?");
        models["union"] = Parse("annotation? simpleType*");
        models["complexType"] = Parse(
            $"annotation? (simpleContent|complexContent|(openContent? {Particles} {Attributes}))"
        );
        models["simpleContent"] = Parse("annotation? (restriction|extension)");
        models["complexContent"] = Parse("annotation? (restriction|extension)");
        models["restriction@simpleContent"] = Parse($"annotation? simpleType? {Facets}* {Attributes}");
        models["extension@simpleContent"] = Parse($"annotation? {Attributes}");
        models["restriction@complexContent"] = Parse($"annotation? openContent? {Particles} {Attributes}");
        models["extension@complexContent"] = Parse($"annotation? openContent? {Particles} {Attributes}");
        models["attribute"] = Parse("annotation? simpleType?");
        models["attributeGroup@definition"] = Parse("annotation? (attribute|attributeGroup)* anyAttribute?");
    }

    private static void AddParticleModels(Dictionary<string, Node> models)
    {
        models["element"] = Parse("annotation? (simpleType|complexType)? alternative* (unique|key|keyref)*");
        models["alternative"] = Parse("annotation? (simpleType|complexType)?");
        models["group@definition"] = Parse("annotation? (all|choice|sequence)");
        models["all"] = Parse("annotation? (element|any|group)*");
        models["choice"] = Parse("annotation? (element|group|choice|sequence|any)*");
        models["sequence"] = Parse("annotation? (element|group|choice|sequence|any)*");
        models["unique"] = Parse("annotation? selector field+");
        models["key"] = Parse("annotation? selector field+");
        models["keyref"] = Parse("annotation? selector field+");
        models["identityConstraint@ref"] = Parse("annotation? selector? field*");
    }

    private static Node Parse(string text) => new Parser(text).ParseAll();

    // A set of positions in a child list, as a bit set. A set whose positions share one 64-bit word (the usual case, also deep in a
    // long child list: a step reaches the neighbors of a position) holds that word inline and allocates nothing; a set that spans
    // words holds all of them in an array indexed by word.
    private readonly struct Positions
    {
        private readonly int _index;
        private readonly ulong _word;
        private readonly ulong[]? _words;

        private Positions(int index, ulong word)
        {
            _index = index;
            _word = word;
            _words = null;
        }

        private Positions(ulong[] words)
        {
            _index = 0;
            _word = 0;
            _words = words;
        }

        internal static Positions Empty => default;

        internal static Positions Start => new(0, 1);

        internal bool IsEmpty => _words is null ? _word == 0 : IsWideEmpty();

        private int WordCount => _words?.Length ?? _index + 1;

        internal bool Contains(int position) => (Word(position >> 6) & (1UL << (position & 63))) != 0;

        internal Positions Add(int position) => Union(new Positions(position >> 6, 1UL << (position & 63)));

        internal Positions Union(Positions other)
        {
            if (_words is null && other._words is null)
            {
                if (_word == 0)
                {
                    return other;
                }

                if (other._word == 0)
                {
                    return this;
                }

                if (_index == other._index)
                {
                    return new Positions(_index, _word | other._word);
                }
            }

            var words = new ulong[Math.Max(WordCount, other.WordCount)];
            CopyTo(words);
            for (var i = 0; i < other.WordCount; i++)
            {
                words[i] |= other.Word(i);
            }

            return new Positions(words);
        }

        // Adds the positions of the other set to this one. The array of a set that the caller owns (it came out of this method) is
        // written in place, sized once for a child list of the given length, so a repeat that walks a long child list does not
        // allocate a fresh array per step.
        internal Positions UnionInto(Positions other, int capacity, ref bool owned)
        {
            if (owned && _words is not null && other.WordCount <= _words.Length)
            {
                for (var i = 0; i < other.WordCount; i++)
                {
                    _words[i] |= other.Word(i);
                }

                return this;
            }

            if (_words is null && other._words is null && (_word == 0 || other._word == 0 || _index == other._index))
            {
                return Union(other);
            }

            var words = new ulong[Math.Max(Math.Max(WordCount, other.WordCount), capacity)];
            CopyTo(words);
            for (var i = 0; i < other.WordCount; i++)
            {
                words[i] |= other.Word(i);
            }

            owned = true;
            return new Positions(words);
        }

        internal bool IsSupersetOf(Positions other)
        {
            for (var i = 0; i < other.WordCount; i++)
            {
                if ((other.Word(i) & ~Word(i)) != 0)
                {
                    return false;
                }
            }

            return true;
        }

        // The first position from the given one on, or -1.
        internal int Next(int from)
        {
            var words = WordCount;
            var position = from;
            while ((position >> 6) < words)
            {
                var bits = Word(position >> 6) >> (position & 63);
                if (bits != 0)
                {
#if NET
                    return position + System.Numerics.BitOperations.TrailingZeroCount(bits);
#else
                    while ((bits & 1) == 0)
                    {
                        bits >>= 1;
                        position++;
                    }

                    return position;
#endif
                }

                position = ((position >> 6) + 1) << 6;
            }

            return -1;
        }

        private ulong Word(int index) =>
            _words is null ? (index == _index ? _word : 0)
            : index < _words.Length ? _words[index]
            : 0;

        private void CopyTo(ulong[] words)
        {
            if (_words is null)
            {
                words[_index] = _word;
            }
            else
            {
                _words.CopyTo(words, 0);
            }
        }

        private bool IsWideEmpty()
        {
            foreach (var word in _words!)
            {
                if (word != 0)
                {
                    return false;
                }
            }

            return true;
        }
    }

    private abstract class Node
    {
        internal string Text { get; set; } = string.Empty;

        // The positions in the child list that follow from the given positions by matching this model.
        internal abstract Positions Step(Positions from, string[] names, int count);
    }

    private sealed class Name(string name) : Node
    {
        internal override Positions Step(Positions from, string[] names, int count)
        {
            var to = Positions.Empty;
            for (var position = from.Next(0); position >= 0; position = from.Next(position + 1))
            {
                if (position < count && string.Equals(names[position], name, StringComparison.Ordinal))
                {
                    to = to.Add(position + 1);
                }
            }

            return to;
        }
    }

    private sealed class Sequence(List<Node> items) : Node
    {
        internal override Positions Step(Positions from, string[] names, int count)
        {
            var current = from;
            foreach (var item in items)
            {
                current = item.Step(current, names, count);
            }

            return current;
        }
    }

    private sealed class Choice(List<Node> alternatives) : Node
    {
        internal override Positions Step(Positions from, string[] names, int count)
        {
            var to = Positions.Empty;
            foreach (var alternative in alternatives)
            {
                to = to.Union(alternative.Step(from, names, count));
            }

            return to;
        }
    }

    private sealed class Repeat(Node item, bool allowsNone, bool allowsMany) : Node
    {
        internal override Positions Step(Positions from, string[] names, int count)
        {
            var to = allowsNone ? from : Positions.Empty;
            var owned = false;
            var capacity = (count >> 6) + 1;
            var current = item.Step(from, names, count);
            while (!current.IsEmpty && !to.IsSupersetOf(current))
            {
                to = to.UnionInto(current, capacity, ref owned);
                if (!allowsMany)
                {
                    break;
                }

                current = item.Step(current, names, count);
            }

            return to;
        }
    }

    private sealed class Parser(string text)
    {
        private int _position;

        internal Node ParseAll()
        {
            var node = ParseChoice();
            node.Text = text;
            return node;
        }

        private Node ParseChoice()
        {
            var alternatives = new List<Node> { ParseSequence() };
            while (Peek() == '|')
            {
                _position++;
                alternatives.Add(ParseSequence());
            }

            return alternatives.Count == 1 ? alternatives[0] : new Choice(alternatives);
        }

        private Node ParseSequence()
        {
            var items = new List<Node>();
            while (Peek() is not ('|' or ')' or '\0'))
            {
                items.Add(ParseItem());
            }

            return items.Count == 1 ? items[0] : new Sequence(items);
        }

        private Node ParseItem()
        {
            Node atom;
            if (Peek() == '(')
            {
                _position++;
                atom = ParseChoice();
                _position++;
            }
            else
            {
                var start = _position;
                while (char.IsLetter(Current()))
                {
                    _position++;
                }

                atom = new Name(text.Substring(start, _position - start));
            }

            var suffix = Current();
            if (suffix is '?' or '*' or '+')
            {
                _position++;
                atom = new Repeat(atom, suffix != '+', suffix != '?');
            }

            return atom;
        }

        private char Current() => _position < text.Length ? text[_position] : '\0';

        private char Peek()
        {
            while (_position < text.Length && text[_position] == ' ')
            {
                _position++;
            }

            return Current();
        }
    }
}
