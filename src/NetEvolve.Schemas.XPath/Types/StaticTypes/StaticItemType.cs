namespace NetEvolve.Schemas.XPath.Types.StaticTypes;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// An item type of the static type algebra (XPath 3.1, 2.5.4; Formal Semantics, 3.3): an atomic type, a node kind with its names, an
/// <c>item()</c>, or a function, map, or array type. Immutable; two item types with the same shape are equal.
/// </summary>
/// <remarks>
/// <para>
/// An element or attribute test has an annotation slot: the type that the node is annotated with. It is unconstrained (<see langword="default"/>)
/// until typed content exists (schema-aware processing, #52); an unconstrained test is a supertype of every annotation and a subtype
/// of <c>xs:anyType</c> only, which is the rule of the Formal Semantics for annotated types.
/// </para>
/// <para>
/// <c>map(*)</c> is <c>map(xs:anyAtomicType, item()*)</c> and <c>array(*)</c> is <c>array(item()*)</c>; they are not equal as values but
/// each is a subtype of the other. A map is a function from an atomic key and an array a function from an integer.
/// </para>
/// </remarks>
internal sealed class StaticItemType : IEquatable<StaticItemType>
{
    private static readonly XdmTypeId AnyAtomicType = XdmTypes.Get("anyAtomicType");
    private static readonly XdmTypeId AnyType = XdmTypes.Get("anyType");

    private readonly StaticType[]? _parameters;

    private StaticItemType(
        StaticItemKind kind,
        XdmTypeId atomic = default,
        XPathQName? name = null,
        XdmTypeId annotation = default,
        string? target = null,
        StaticItemType? element = null,
        StaticType[]? parameters = null,
        StaticType? result = null
    )
    {
        Kind = kind;
        AtomicType = atomic;
        Name = name;
        Annotation = annotation;
        Target = target;
        DocumentElement = element;
        _parameters = parameters;
        Result = result;
    }

    /// <summary>Gets <c>item()</c>.</summary>
    public static StaticItemType Item { get; } = new(StaticItemKind.Item);

    /// <summary>Gets <c>node()</c>.</summary>
    public static StaticItemType AnyNode { get; } = new(StaticItemKind.AnyNode);

    /// <summary>Gets <c>text()</c>.</summary>
    public static StaticItemType Text { get; } = new(StaticItemKind.Text);

    /// <summary>Gets <c>comment()</c>.</summary>
    public static StaticItemType Comment { get; } = new(StaticItemKind.Comment);

    /// <summary>Gets <c>namespace-node()</c>.</summary>
    public static StaticItemType NamespaceNode { get; } = new(StaticItemKind.NamespaceNode);

    /// <summary>Gets <c>function(*)</c>.</summary>
    public static StaticItemType AnyFunction { get; } = new(StaticItemKind.Function);

    /// <summary>Gets <c>map(*)</c>.</summary>
    public static StaticItemType AnyMap { get; } = new(StaticItemKind.Map);

    /// <summary>Gets <c>array(*)</c>.</summary>
    public static StaticItemType AnyArray { get; } = new(StaticItemKind.Array);

    /// <summary>Gets the kind.</summary>
    public StaticItemKind Kind { get; }

    /// <summary>Gets the handle of an atomic type; <see langword="default"/> for any other kind. For a map, the handle of the key type.</summary>
    public XdmTypeId AtomicType { get; }

    /// <summary>Gets the name that an element or attribute test names, <see langword="null"/> for the wildcard.</summary>
    public XPathQName? Name { get; }

    /// <summary>Gets the type annotation that an element or attribute test requires, <see langword="default"/> when it requires none.</summary>
    public XdmTypeId Annotation { get; }

    /// <summary>Gets the target of a processing instruction test, <see langword="null"/> for any target.</summary>
    public string? Target { get; }

    /// <summary>Gets the element test of a document test, <see langword="null"/> for <c>document-node()</c>.</summary>
    public StaticItemType? DocumentElement { get; }

    /// <summary>
    /// Gets the result type of a typed function test, the value type of a typed map test, or the member type of a typed array test;
    /// <see langword="null"/> for the untyped forms and for every other kind.
    /// </summary>
    public StaticType? Result { get; }

    /// <summary>Gets the parameter types of a typed function test, <see langword="null"/> for every other kind.</summary>
    public IReadOnlyList<StaticType>? Parameters => _parameters;

    /// <summary>Creates an atomic type from its handle.</summary>
    /// <param name="type">The handle of a built-in or user-defined atomic type.</param>
    /// <returns>The item type.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="type"/> does not name an atomic type.</exception>
    public static StaticItemType Atomic(XdmTypeId type)
    {
        ArgumentOutOfRangeException.ThrowIfEqual(XdmTypes.IsAtomic(type), false, nameof(type));

        return new(StaticItemKind.Atomic, atomic: type);
    }

    /// <summary>Resolves an atomic type by its expanded name.</summary>
    /// <param name="name">The expanded name of the type.</param>
    /// <param name="provider">The schema provider that defines user-defined atomic types, <see langword="null"/> when none is set.</param>
    /// <returns>The item type.</returns>
    /// <exception cref="XPathException">The name is not an atomic built-in type and the provider, if any, does not define an atomic type of that name (XPST0051).</exception>
    public static StaticItemType Atomic(XPathQName name, IXPathSchemaProvider? provider)
    {
        if (XdmTypes.TryGet(name.NamespaceName, name.LocalName, out var builtIn))
        {
            return XdmTypes.IsAtomic(builtIn) ? new(StaticItemKind.Atomic, atomic: builtIn) : throw UnknownType();
        }

        return provider is not null && XdmUserTypes.TryResolve(provider, name, out var user, out _)
            ? new(StaticItemKind.Atomic, atomic: user)
            : throw UnknownType();
    }

    /// <summary>Creates <c>element(name, type)</c>.</summary>
    /// <param name="name">The name, <see langword="null"/> for the wildcard.</param>
    /// <param name="annotation">The required annotation, <see langword="default"/> for none.</param>
    /// <returns>The item type.</returns>
    public static StaticItemType Element(XPathQName? name = null, XdmTypeId annotation = default) =>
        new(StaticItemKind.Element, name: name, annotation: annotation);

    /// <summary>Creates <c>attribute(name, type)</c>.</summary>
    /// <param name="name">The name, <see langword="null"/> for the wildcard.</param>
    /// <param name="annotation">The required annotation, <see langword="default"/> for none.</param>
    /// <returns>The item type.</returns>
    public static StaticItemType Attribute(XPathQName? name = null, XdmTypeId annotation = default) =>
        new(StaticItemKind.Attribute, name: name, annotation: annotation);

    /// <summary>Creates <c>processing-instruction(target)</c>.</summary>
    /// <param name="target">The target, <see langword="null"/> for any target.</param>
    /// <returns>The item type.</returns>
    public static StaticItemType ProcessingInstruction(string? target = null) =>
        new(StaticItemKind.ProcessingInstruction, target: target);

    /// <summary>Creates <c>document-node(element-test)</c>.</summary>
    /// <param name="element">The element test, <see langword="null"/> for <c>document-node()</c>.</param>
    /// <returns>The item type.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="element"/> is not an element test.</exception>
    public static StaticItemType Document(StaticItemType? element = null)
    {
        if (element is not null)
        {
            ArgumentOutOfRangeException.ThrowIfNotEqual(
                (int)element.Kind,
                (int)StaticItemKind.Element,
                nameof(element)
            );
        }

        return new(StaticItemKind.Document, element: element);
    }

    /// <summary>Creates a typed function test.</summary>
    /// <param name="parameters">The parameter types.</param>
    /// <param name="result">The result type.</param>
    /// <returns>The item type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> or <paramref name="result"/> is <see langword="null"/>.</exception>
    public static StaticItemType Function(IReadOnlyList<StaticType> parameters, StaticType result)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        ArgumentNullException.ThrowIfNull(result);

        var copy = new StaticType[parameters.Count];
        for (var i = 0; i < copy.Length; i++)
        {
            ArgumentNullException.ThrowIfNull(parameters[i], nameof(parameters));
            copy[i] = parameters[i];
        }

        return new(StaticItemKind.Function, parameters: copy, result: result);
    }

    /// <summary>Creates a typed map test.</summary>
    /// <param name="key">The handle of the key type, an atomic type.</param>
    /// <param name="value">The value type.</param>
    /// <returns>The item type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="value"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="key"/> does not name an atomic type.</exception>
    public static StaticItemType Map(XdmTypeId key, StaticType value)
    {
        ArgumentNullException.ThrowIfNull(value);

        ArgumentOutOfRangeException.ThrowIfEqual(XdmTypes.IsAtomic(key), false, nameof(key));

        return new(StaticItemKind.Map, atomic: key, result: value);
    }

    /// <summary>Creates a typed array test.</summary>
    /// <param name="member">The member type.</param>
    /// <returns>The item type.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="member"/> is <see langword="null"/>.</exception>
    public static StaticItemType Array(StaticType member)
    {
        ArgumentNullException.ThrowIfNull(member);

        return new(StaticItemKind.Array, result: member);
    }

    /// <summary>Determines whether every item of this type is also an item of another type (the subtype relation <c>&lt;:</c> on item types).</summary>
    /// <param name="other">The other item type.</param>
    /// <returns><see langword="true"/> when this type is a subtype of <paramref name="other"/>.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public bool IsSubtypeOf(StaticItemType other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (other.Kind == StaticItemKind.Item || ReferenceEquals(this, other))
        {
            return true;
        }

        return Kind switch
        {
            StaticItemKind.Atomic => other.Kind == StaticItemKind.Atomic
                && XdmTypes.IsDerivedFrom(AtomicType, other.AtomicType),
            StaticItemKind.Element or StaticItemKind.Attribute => other.Kind == StaticItemKind.AnyNode
                || (other.Kind == Kind && NameAndAnnotationAreCoveredBy(other)),
            StaticItemKind.ProcessingInstruction => other.Kind == StaticItemKind.AnyNode
                || (
                    other.Kind == Kind
                    && (other.Target is null || string.Equals(Target, other.Target, StringComparison.Ordinal))
                ),
            StaticItemKind.Document => other.Kind == StaticItemKind.AnyNode
                || (
                    other.Kind == Kind
                    && (
                        other.DocumentElement is null
                        || (DocumentElement is not null && DocumentElement.IsSubtypeOf(other.DocumentElement))
                    )
                ),
            StaticItemKind.Text or StaticItemKind.Comment or StaticItemKind.NamespaceNode or StaticItemKind.AnyNode =>
                other.Kind == Kind || (other.Kind == StaticItemKind.AnyNode && Kind != StaticItemKind.AnyNode),
            StaticItemKind.Function => other.Kind == Kind
                && (other._parameters is null || (_parameters is not null && FunctionIsSubtypeOf(other))),
            StaticItemKind.Map or StaticItemKind.Array => MemberIsSubtypeOf(other),
            _ => false,
        };
    }

    /// <summary>Determines whether a value of this type converts to another type by subtype substitution or by promotion (XPath 3.1, 3.1.5.2).</summary>
    /// <param name="other">The target item type.</param>
    /// <returns>
    /// <see langword="true"/> when this type is a subtype of <paramref name="other"/>, or an atomic type of the target <c>xs:float</c> or <c>xs:double</c>
    /// that derives from a numeric type that promotes to it, or <c>xs:anyURI</c> (or a type derived from it) with the target <c>xs:string</c>.
    /// <c>xs:untypedAtomic</c> does not promote; it is cast, which the function conversion rules treat apart.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="other"/> is <see langword="null"/>.</exception>
    public bool IsSubtypeOrPromotable(StaticItemType other)
    {
        ArgumentNullException.ThrowIfNull(other);

        if (IsSubtypeOf(other))
        {
            return true;
        }

        if (Kind != StaticItemKind.Atomic || other.Kind != StaticItemKind.Atomic)
        {
            return false;
        }

        var target = other.AtomicType;
        if (target == XdmTypeId.XsFloat)
        {
            return XdmTypes.IsDerivedFrom(AtomicType, XdmTypeId.XsDecimal);
        }

        if (target == XdmTypeId.XsDouble)
        {
            return XdmTypes.IsDerivedFrom(AtomicType, XdmTypeId.XsDecimal)
                || XdmTypes.IsDerivedFrom(AtomicType, XdmTypeId.XsFloat);
        }

        return target == XdmTypeId.XsString && XdmTypes.IsDerivedFrom(AtomicType, XdmTypeId.AnyUri);
    }

    /// <summary>Gets the item type that is common to this type and another, as far as it can be decided.</summary>
    /// <param name="other">The other item type.</param>
    /// <returns>
    /// The more specific type when one is a subtype of the other; <see langword="null"/> when the two are provably disjoint (different kinds,
    /// different names, atomic types without a common derivation); otherwise this type, because the intersection is never larger than it
    /// (pessimistic: the exact overlap of two incomparable function, map, or array types is not decided).
    /// </returns>
    internal StaticItemType? IntersectWith(StaticItemType other)
    {
        if (IsSubtypeOf(other))
        {
            return this;
        }

        if (other.IsSubtypeOf(this))
        {
            return other;
        }

        return IsDisjointFrom(other) ? null : this;
    }

    /// <inheritdoc />
    public bool Equals(StaticItemType? other)
    {
        if (ReferenceEquals(this, other))
        {
            return true;
        }

        if (other is null || Kind != other.Kind)
        {
            return false;
        }

        return AtomicType == other.AtomicType
            && Name == other.Name
            && Annotation == other.Annotation
            && string.Equals(Target, other.Target, StringComparison.Ordinal)
            && Equals(DocumentElement, other.DocumentElement)
            && Equals(Result, other.Result)
            && ParametersAreEqual(other);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is StaticItemType other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = (int)Kind;
            hash = (hash * 397) ^ AtomicType.Value;
            hash = (hash * 397) ^ Name.GetHashCode();
            hash = (hash * 397) ^ Annotation.Value;
            hash = (hash * 397) ^ (Target is null ? 0 : StringComparer.Ordinal.GetHashCode(Target));
            hash = (hash * 397) ^ (DocumentElement?.GetHashCode() ?? 0);
            hash = (hash * 397) ^ (Result?.GetHashCode() ?? 0);
            return (hash * 397) ^ (_parameters?.Length ?? -1);
        }
    }

    /// <summary>Writes the type in the syntax of an XPath item type; a name in a namespace is written as an EQName.</summary>
    /// <returns>The text.</returns>
    public override string ToString() =>
        Kind switch
        {
            StaticItemKind.Item => "item()",
            StaticItemKind.Atomic => AtomicName(AtomicType),
            StaticItemKind.AnyNode => "node()",
            StaticItemKind.Element => $"element({NameAndAnnotation()})",
            StaticItemKind.Attribute => $"attribute({NameAndAnnotation()})",
            StaticItemKind.Text => "text()",
            StaticItemKind.Comment => "comment()",
            StaticItemKind.NamespaceNode => "namespace-node()",
            StaticItemKind.ProcessingInstruction => $"processing-instruction({Target})",
            StaticItemKind.Document => $"document-node({DocumentElement})",
            StaticItemKind.Function => FunctionText(),
            StaticItemKind.Map => Result is null ? "map(*)" : $"map({AtomicName(AtomicType)}, {Result})",
            _ => Result is null ? "array(*)" : $"array({Result})",
        };

    private static XPathException UnknownType() => XPathErrors.Exception(XPathErrorCodes.XPST0051);

    private static string AtomicName(XdmTypeId type) =>
        XdmTypes.NameOf(type) is { } name ? $"xs:{name}" : "type#" + type.Value.ToString(CultureInfo.InvariantCulture);

    private string NameAndAnnotation()
    {
        var name = Name is { } qualified
            ? (qualified.NamespaceName.Length == 0 ? qualified.LocalName : qualified.ToString())
            : "*";
        return Annotation.Value == 0 ? name : $"{name},{AtomicName(Annotation)}";
    }

    private string FunctionText()
    {
        if (_parameters is null)
        {
            return "function(*)";
        }

        var text = new StringBuilder("function(");
        for (var i = 0; i < _parameters.Length; i++)
        {
            _ = text.Append(i == 0 ? string.Empty : ", ").Append(_parameters[i]);
        }

        return text.Append(") as ").Append(Result).ToString();
    }

    private bool ParametersAreEqual(StaticItemType other)
    {
        if (_parameters is null || other._parameters is null)
        {
            return _parameters is null && other._parameters is null;
        }

        if (_parameters.Length != other._parameters.Length)
        {
            return false;
        }

        for (var i = 0; i < _parameters.Length; i++)
        {
            if (!_parameters[i].Equals(other._parameters[i]))
            {
                return false;
            }
        }

        return true;
    }

    // The wildcard covers every name; an unconstrained annotation of the subtype is xs:anyType, which no other annotation covers.
    private bool NameAndAnnotationAreCoveredBy(StaticItemType other) =>
        (other.Name is null || Name == other.Name)
        && (
            other.Annotation.Value == 0
            || XdmTypes.IsDerivedFrom(Annotation.Value == 0 ? AnyType : Annotation, other.Annotation)
        );

    // function(A1..An) as R is a subtype of function(B1..Bn) as S when every Bi is a subtype of Ai (contravariance) and R is a subtype of S.
    private bool FunctionIsSubtypeOf(StaticItemType other) =>
        _parameters!.Length == other._parameters!.Length
        && ParametersAcceptAnyOf(other)
        && Result!.IsSubtypeOf(other.Result!);

    private bool ParametersAcceptAnyOf(StaticItemType other)
    {
        for (var i = 0; i < _parameters!.Length; i++)
        {
            if (!other._parameters![i].IsSubtypeOf(_parameters[i]))
            {
                return false;
            }
        }

        return true;
    }

    // map(K, V) is a subtype of map(K2, V2) when K derives from K2 and V is a subtype of V2, array(X) of array(Y) when X is a subtype of Y,
    // and either is a subtype of function(*) or of a typed function test that its signature as a function satisfies (XPath 3.1, 2.5.6.2).
    private bool MemberIsSubtypeOf(StaticItemType other)
    {
        if (other.Kind == StaticItemKind.Function)
        {
            return other._parameters is null || AsFunction().FunctionIsSubtypeOf(other);
        }

        if (other.Kind != Kind)
        {
            return false;
        }

        if (Kind == StaticItemKind.Array)
        {
            return other.Result is null || (Result ?? StaticType.AnyItems).IsSubtypeOf(other.Result);
        }

        return other.Result is null
            || (
                XdmTypes.IsDerivedFrom(Result is null ? AnyAtomicType : AtomicType, other.AtomicType)
                && (Result ?? StaticType.AnyItems).IsSubtypeOf(other.Result)
            );
    }

    // A map is function(xs:anyAtomicType) as V? (the value type made optional), an array is function(xs:integer) as M.
    private StaticItemType AsFunction()
    {
        var member = Result ?? StaticType.AnyItems;
        if (Kind == StaticItemKind.Array)
        {
            return Function([StaticType.Of(Atomic(XdmTypeId.XsInteger), StaticOccurrence.ExactlyOne)], member);
        }

        var optional = StaticOccurrences.Union(member.Quantifier, StaticOccurrence.ZeroOrOne);
        return Function([StaticType.Of(Atomic(AnyAtomicType), StaticOccurrence.ExactlyOne)], member.Quantify(optional));
    }

    private bool IsDisjointFrom(StaticItemType other)
    {
        if (Kind != other.Kind)
        {
            // A map and an array are functions, so they overlap with a function test; every other pair of kinds is disjoint.
            return !(Kind == StaticItemKind.Function && other.Kind is StaticItemKind.Map or StaticItemKind.Array)
                && !(other.Kind == StaticItemKind.Function && Kind is StaticItemKind.Map or StaticItemKind.Array);
        }

        return Kind switch
        {
            StaticItemKind.Atomic => true,
            StaticItemKind.Element or StaticItemKind.Attribute => (
                Name is not null && other.Name is not null && Name != other.Name
            )
                || (
                    Annotation.Value != 0
                    && other.Annotation.Value != 0
                    && !XdmTypes.IsDerivedFrom(Annotation, other.Annotation)
                    && !XdmTypes.IsDerivedFrom(other.Annotation, Annotation)
                ),
            StaticItemKind.ProcessingInstruction => Target is not null
                && other.Target is not null
                && !string.Equals(Target, other.Target, StringComparison.Ordinal),
            StaticItemKind.Document => DocumentElement is not null
                && other.DocumentElement is not null
                && DocumentElement.IsDisjointFrom(other.DocumentElement),
            _ => false,
        };
    }
}
