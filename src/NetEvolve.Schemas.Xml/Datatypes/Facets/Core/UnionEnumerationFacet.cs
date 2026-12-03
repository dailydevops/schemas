namespace NetEvolve.Schemas.Xml.Datatypes.Facets.Core;

using System;
using System.Collections.Generic;
using System.Diagnostics;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xml.Datatypes.Core;
using NetEvolve.Schemas.Xml.Datatypes.DateTime;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.Xml.Datatypes.Duration;
using NetEvolve.Schemas.Xml.Datatypes.Numeric;
using NetEvolve.Schemas.Xml.Datatypes.Strings;

/// <summary>
/// The <c>enumeration</c> facet of a union type (Datatypes 1.1, section 4.3.5.4): an instance satisfies it when it equals one of the listed
/// values. Each listed value belongs to the first member that accepts it, and the instance to the first member that accepts it. Values
/// compare in the value space of that member and, across members, in the value space that the members share: the integer 1 and the
/// decimal 1.0 are equal. Members of different primitive types never match, even when the lexical forms agree.
/// </summary>
/// <remarks>
/// <para>
/// Equality in a member is <see cref="XsdOrder.Equal"/> from <see cref="IDatatypeDescriptor{TValue}.Compare"/>, or identity when the values are
/// incomparable, for the members of the decimal, integer, float, double, duration, date and time, and boolean families. The integer and
/// decimal members share the decimal value space; the float, double, duration and boolean members share the value space of every other
/// member with the same value type.
/// </para>
/// <para>
/// Limitation: the date and time members compare within the member that accepts the instance only. Every other member, which includes string-like and binary members and members of variety list or union, compares the lexical
/// forms ordinally after the whitespace of the member is applied (collapse unless the member is a string type that says otherwise); a list or
/// union member is not delegated to its own descriptor, so two list values with the same items in different lexical forms are not equal. A
/// listed value that no member accepts is left out.
/// </para>
/// </remarks>
public sealed class UnionEnumerationFacet : ILexicalFacet
{
    private readonly UnionDescriptor _type;
    private readonly Slot?[] _slots;

    /// <summary>Initializes a new instance of the <see cref="UnionEnumerationFacet"/> class.</summary>
    /// <param name="type">The union type whose members define acceptance and equality.</param>
    /// <param name="values">The listed values in their lexical form.</param>
    public UnionEnumerationFacet(UnionDescriptor type, IReadOnlyList<string> values)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(values);
        _type = type;
        var listed = new List<string>?[type.Members.Count];
        foreach (var value in values)
        {
            if (type.TryGetMemberIndex(value.AsSpan(), out var index))
            {
                (listed[index] ??= []).Add(value);
            }
        }

        _slots = new Slot?[listed.Length];
        for (var i = 0; i < listed.Length; i++)
        {
            if (listed[i] is { } own)
            {
                _slots[i] = Create(type.Members[i], own);
            }
        }
    }

    /// <inheritdoc />
    public FacetKind Kind => FacetKind.Enumeration;

    /// <inheritdoc />
    public bool IsSatisfiedBy(ReadOnlySpan<char> lexical)
    {
        if (!_type.TryGetMemberIndex(lexical, out var index))
        {
            return false;
        }

        var member = _type.Members[index];
        if (_slots[index] is { } own && own.Contains(member, lexical))
        {
            return true;
        }

        // The value is also equal to a listed value of another member that shares its value space.
        for (var i = 0; i < _slots.Length; i++)
        {
            if (i != index && _slots[i] is { SharesValueSpace: true } other && other.Contains(member, lexical))
            {
                return true;
            }
        }

        return false;
    }

    private static Slot Create(IDatatypeDescriptor member, List<string> values) =>
        member switch
        {
            IDatatypeDescriptor<XsdDecimal> or IDatatypeDescriptor<XsdInteger> => DecimalSlot.Create(member, values),
            IDatatypeDescriptor<float> t => Typed(t, values, shared: true),
            IDatatypeDescriptor<double> t => Typed(t, values, shared: true),
            IDatatypeDescriptor<XsdDuration> t => Typed(t, values, shared: true),
            IDatatypeDescriptor<XsdDateTime> t => Typed(t, values, shared: false),
            IDatatypeDescriptor<bool> t => Typed(t, values, shared: true),
            _ => new LexicalSlot(ModeOf(member), values),
        };

    private static ValueSlot<TValue> Typed<TValue>(IDatatypeDescriptor<TValue> type, List<string> values, bool shared)
    {
        var parsed = new List<TValue>(values.Count);
        foreach (var value in values)
        {
            // Every listed value was accepted by TryGetMemberIndex through Validate, which parses first, so Parse succeeds.
            var result = type.Parse(value.AsSpan());
            Debug.Assert(result.Success, "A value accepted by its member must parse.");
            parsed.Add(result.Value);
        }

        return new ValueSlot<TValue>(new EnumerationFacet<TValue>(type, parsed), shared);
    }

    private static WhitespaceMode ModeOf(IDatatypeDescriptor member) =>
        member switch
        {
            AtomicDescriptor<XsdString> t => t.Whitespace,
            AtomicDescriptor<TextRange> t => t.Whitespace,
            _ => WhitespaceMode.Collapse,
        };

    // The listed values of one member. Contains takes the member that accepts the instance, which parses it.
    private abstract class Slot
    {
        // Whether another member can match its instance against the values of this slot.
        internal abstract bool SharesValueSpace { get; }

        internal abstract bool Contains(IDatatypeDescriptor member, ReadOnlySpan<char> lexical);
    }

    private sealed class ValueSlot<TValue>(EnumerationFacet<TValue> facet, bool shared) : Slot
    {
        internal override bool SharesValueSpace => shared;

        internal override bool Contains(IDatatypeDescriptor member, ReadOnlySpan<char> lexical)
        {
            if (member is not IDatatypeDescriptor<TValue> type)
            {
                return false;
            }

            var parsed = type.Parse(lexical);
            return parsed.Success && facet.IsSatisfiedBy(parsed.Value);
        }
    }

    // The listed values of the integer and decimal members, which share the decimal value space.
    private sealed class DecimalSlot : Slot
    {
        private readonly List<XsdDecimal> _values;

        private DecimalSlot(List<XsdDecimal> values) => _values = values;

        internal override bool SharesValueSpace => true;

        internal static DecimalSlot Create(IDatatypeDescriptor member, List<string> values)
        {
            var parsed = new List<XsdDecimal>(values.Count);
            foreach (var value in values)
            {
                // Every listed value was accepted by TryGetMemberIndex through Validate, which parses first, so TryParse succeeds.
                var success = TryParse(member, value.AsSpan(), out var number);
                Debug.Assert(success, "A value accepted by its member must parse.");
                parsed.Add(number);
            }

            return new DecimalSlot(parsed);
        }

        internal override bool Contains(IDatatypeDescriptor member, ReadOnlySpan<char> lexical) =>
            TryParse(member, lexical, out var number) && _values.Contains(number);

        private static bool TryParse(IDatatypeDescriptor member, ReadOnlySpan<char> lexical, out XsdDecimal number)
        {
            number = default;
            switch (member)
            {
                case IDatatypeDescriptor<XsdDecimal> decimalType:
                    var asDecimal = decimalType.Parse(lexical);
                    number = asDecimal.Value;
                    return asDecimal.Success;
                case IDatatypeDescriptor<XsdInteger> integerType:
                    var asInteger = integerType.Parse(lexical);
                    number = new XsdDecimal(asInteger.Value.Value, 0);
                    return asInteger.Success;
                default:
                    return false;
            }
        }
    }

    private sealed class LexicalSlot : Slot
    {
        private readonly WhitespaceMode _mode;
        private readonly string[] _values;

        internal LexicalSlot(WhitespaceMode mode, List<string> values)
        {
            _mode = mode;
            _values = new string[values.Count];
            for (var i = 0; i < _values.Length; i++)
            {
                _values[i] = Normalize(values[i].AsSpan(), mode);
            }
        }

        internal override bool SharesValueSpace => false;

        internal override bool Contains(IDatatypeDescriptor member, ReadOnlySpan<char> lexical)
        {
            var normalized = WhitespaceNormalizer.Apply(lexical, _mode, out var rented);
            try
            {
                for (var i = 0; i < _values.Length; i++)
                {
                    if (normalized.SequenceEqual(_values[i].AsSpan()))
                    {
                        return true;
                    }
                }

                return false;
            }
            finally
            {
                rented?.Dispose();
            }
        }

        private static string Normalize(ReadOnlySpan<char> lexical, WhitespaceMode mode)
        {
            var normalized = WhitespaceNormalizer.Apply(lexical, mode, out var rented);
            try
            {
                return normalized.ToString();
            }
            finally
            {
                rented?.Dispose();
            }
        }
    }
}
