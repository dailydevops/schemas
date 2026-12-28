namespace NetEvolve.Schemas.XPath.Compilation.StaticTyping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Types.StaticTypes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The inference environment (<c>statEnv</c> of the Formal Semantics) derived from the static context: the static types of the
/// declared variables and the resolution of the sequence types that an expression names. Internal; one per compilation.
/// </summary>
/// <remarks>
/// Pessimistic: a declared type that cannot be read, or a sequence type that names an unknown type, widens to <c>item()*</c>; the
/// lowering reports the error of the unknown name with its own position.
/// </remarks>
internal sealed class StaticTypeEnvironment
{
    private readonly List<(XPathQName Name, StaticType Type)> _bound = [];
    private Dictionary<XPathQName, StaticType>? _variables;

    private StaticTypeEnvironment(XPathStaticContext context) => Context = context;

    /// <summary>Gets the static context.</summary>
    public XPathStaticContext Context { get; }

    /// <summary>Creates the environment of a static context.</summary>
    /// <param name="context">The static context.</param>
    /// <returns>The environment.</returns>
    public static StaticTypeEnvironment Create(XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        return new(context);
    }

    /// <summary>Gets the number of variables that are bound in the scopes that are open; pass it to <see cref="Release"/> to close them.</summary>
    public int BoundCount => _bound.Count;

    /// <summary>Binds a variable of a <see langword="for"/>, <see langword="let"/>, quantified, or inline function expression; it hides a declared variable of the same name.</summary>
    /// <param name="name">The name in the binding.</param>
    /// <param name="type">The static type of the variable.</param>
    public void Bind(QualifiedName name, StaticType type)
    {
        ArgumentNullException.ThrowIfNull(name);
        ArgumentNullException.ThrowIfNull(type);

        try
        {
            _bound.Add((Expand(name, string.Empty), type));
        }
        catch (XPathException)
        {
            // An unknown prefix: a reference with it widens to item()*, as the lowering reports the name.
        }
    }

    /// <summary>Closes the scopes that were opened after <see cref="BoundCount"/> had the given value.</summary>
    /// <param name="count">The value of <see cref="BoundCount"/> before the bindings.</param>
    public void Release(int count)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(count);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(count, _bound.Count);

        _bound.RemoveRange(count, _bound.Count - count);
    }

    /// <summary>Gets the static type of the nodes that an axis step selects, for a node test.</summary>
    /// <param name="axis">The axis.</param>
    /// <param name="test">The node test.</param>
    /// <returns>
    /// The item type: the principal node kind of the axis for a name test and for <c>node()</c> on the attribute and namespace axes, else the
    /// kind of the test; a name that cannot be resolved widens to any name.
    /// </returns>
    public StaticItemType NodeTestItem(Axis axis, NodeTest test)
    {
        ArgumentNullException.ThrowIfNull(test);

        var principal = axis switch
        {
            Axis.Attribute => StaticItemType.Attribute(),
            Axis.Namespace => StaticItemType.NamespaceNode,
            _ => StaticItemType.Element(),
        };
        try
        {
            switch (test)
            {
                case NameTest name
                    when name.Kind == NameTestKind.QualifiedName
                        && axis is not (Axis.Attribute or Axis.Namespace)
                        && name.Prefix is null
                        && name.NamespaceUri is null
                        && Context.AnyElementNamespace:
                    return principal;
                case NameTest name when name.Kind == NameTestKind.QualifiedName && axis != Axis.Namespace:
                    var expanded = Expand(
                        name.Prefix,
                        name.NamespaceUri,
                        name.LocalName!,
                        name.Location,
                        axis == Axis.Attribute ? string.Empty : Context.DefaultElementNamespace ?? string.Empty
                    );
                    return axis == Axis.Attribute
                        ? StaticItemType.Attribute(expanded)
                        : StaticItemType.Element(expanded);
                case NameTest:
                    return principal;
                case AnyKindTest or AnyXNodeTest:
                    return axis is Axis.Attribute or Axis.Namespace ? principal : StaticItemType.AnyNode;
                case KindTest kind:
                    return ConvertKind(kind);
                case UnionNodeTest union:
                    // Name tests select the principal node kind only; with a kind test among the operands any node can pass.
                    return AllNameTests(union) ? principal : StaticItemType.AnyNode;
            }
        }
        catch (XPathException)
        {
            // An unknown prefix: the principal node kind with any name; the lowering reports the error.
        }

        return principal;
    }

    private static bool AllNameTests(UnionNodeTest union)
    {
        for (var i = 0; i < union.Alternatives.Count; i++)
        {
            if (union.Alternatives[i] is not NameTest)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Gets the static type of a variable reference: the bound type, else the declared type, else <c>item()*</c>.</summary>
    /// <param name="name">The name in the reference.</param>
    /// <returns>The static type.</returns>
    public StaticType VariableType(QualifiedName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        try
        {
            var qname = Expand(name, string.Empty);
            for (var i = _bound.Count - 1; i >= 0; i--)
            {
                if (_bound[i].Name == qname)
                {
                    return _bound[i].Type;
                }
            }

            if (_variables is not null && _variables.TryGetValue(qname, out var known))
            {
                return known;
            }

            var type = StaticType.AnyItems;
            if (Context.TryGetVariableType(qname, out var declared) && declared is not null)
            {
                type = ParseDeclared(declared);
            }

            (_variables ??= [])[qname] = type;
            return type;
        }
        catch (XPathException)
        {
            return StaticType.AnyItems;
        }
    }

    /// <summary>Resolves a sequence type of the syntax tree.</summary>
    /// <param name="syntax">The sequence type.</param>
    /// <returns>The static type, <c>item()*</c> when it names an unknown type or prefix.</returns>
    public StaticType Convert(SequenceType syntax)
    {
        ArgumentNullException.ThrowIfNull(syntax);

        try
        {
            return ConvertCore(syntax);
        }
        catch (XPathException)
        {
            return StaticType.AnyItems;
        }
    }

    /// <summary>Resolves the atomic type of a single type (<c>cast as</c>, <c>castable as</c>).</summary>
    /// <param name="name">The type name.</param>
    /// <returns>The atomic type, <c>xs:anyAtomicType</c> when the name is unknown.</returns>
    public StaticItemType AtomicType(QualifiedName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        // The target of a cast to a labeled record type is a map, which the dynamic cast checks.
        if (LabeledRecordTypes.TryResolve(name, Context, out _))
        {
            return StaticItemType.Item;
        }

        try
        {
            return ResolveAtomic(name);
        }
        catch (XPathException)
        {
            return StaticItemType.Atomic(XdmTypes.Get("anyAtomicType"));
        }
    }

    /// <summary>Resolves a function name and arity against the host functions of the static context and the built-in catalog.</summary>
    /// <param name="name">The name; an unprefixed name is in the default function namespace.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <returns>The function, <see langword="null"/> when the prefix is unknown or no function matches; the lowering reports XPST0081 or XPST0017 with its own position.</returns>
    public XPathFunction? ResolveFunction(QualifiedName name, int arity)
    {
        ArgumentNullException.ThrowIfNull(name);

        var namespaceName = name.NamespaceUri
            ?? (
                name.Prefix is null
                    ? Context.UnprefixedFunctionNamespace(name.LocalName, arity)
                    : Context.DefaultFunctionNamespace
            );
        if (name.Prefix is not null && !Context.TryResolveNamespace(name.Prefix, out namespaceName))
        {
            return null;
        }

        // Every host slot counts as provided: a function that the real host hides is reported by the lowering.
        return FunctionCatalog.Default.Registry.TryResolve(
            Context,
            new XPathQName(namespaceName!, name.LocalName),
            arity,
            XPathEngine.AllSlots,
            out var function
        )
            ? function
            : null;
    }

    private StaticItemType ResolveAtomic(QualifiedName name) =>
        StaticItemType.Atomic(Expand(name, UnprefixedTypeNamespace), Context.SchemaProvider);

    // The declared type is the text of a sequence type, so it is read with the grammar of the parser: "() instance of <type>".
    private StaticType ParseDeclared(string declared) =>
        XPathParser.TryParse("() instance of " + declared, Context.Version, out var syntax, out _)
        && syntax is InstanceOfExpression instance
            ? ConvertCore(instance.Type)
            : StaticType.AnyItems;

    private StaticType ConvertCore(SequenceType syntax)
    {
        if (syntax.ItemType is null)
        {
            return StaticType.Empty;
        }

        var occurrence = syntax.Occurrence switch
        {
            Occurrence.ZeroOrOne => StaticOccurrence.ZeroOrOne,
            Occurrence.ZeroOrMore => StaticOccurrence.ZeroOrMore,
            Occurrence.OneOrMore => StaticOccurrence.OneOrMore,
            _ => StaticOccurrence.ExactlyOne,
        };
        return StaticType.Of(ConvertItem(syntax.ItemType), occurrence);
    }

    private StaticItemType ConvertItem(ItemType item)
    {
        switch (item)
        {
            case ParenthesizedItemType parenthesized:
                return ConvertItem(parenthesized.Inner);
            case Syntax.Tree.AtomicType atomic when NamedItemTypes.Expand(atomic, Context, out _) != atomic:
                // A named item type is checked by the dynamic match; its definition resolves its names in the context of its declaration.
                return StaticItemType.Item;
            case Syntax.Tree.AtomicType atomic when LabeledRecordTypes.TryResolve(atomic.Name, Context, out _):
                // A labeled record type is checked by the dynamic match, as a named item type is.
                return StaticItemType.Item;
            case Syntax.Tree.AtomicType atomic:
                return ResolveAtomic(atomic.Name);
            case KindItemType kind:
                return ConvertKind(kind.Test);
            case TypedFunctionTest function:
                var parameters = new StaticType[function.ParameterTypes.Count];
                for (var i = 0; i < parameters.Length; i++)
                {
                    parameters[i] = ConvertCore(function.ParameterTypes[i]);
                }

                return StaticItemType.Function(parameters, ConvertCore(function.ReturnType));
            case AnyFunctionTest:
                return StaticItemType.AnyFunction;
            case TypedMapTest map:
                // A key type that is not a single atomic type is widened to xs:anyAtomicType, the pessimistic answer of the static type.
                var key = ConvertItem(map.KeyType);
                return StaticItemType.Map(
                    key.Kind == StaticItemKind.Atomic ? key.AtomicType : XdmTypes.Get("anyAtomicType"),
                    ConvertCore(map.ValueType)
                );
            case AnyMapTest:
                return StaticItemType.AnyMap;
            case TypedArrayTest array:
                return StaticItemType.Array(ConvertCore(array.MemberType));
            case AnyArrayTest:
                return StaticItemType.AnyArray;
            default:
                return StaticItemType.Item;
        }
    }

    // The type annotation of an element or attribute test is dropped: a wider type is the pessimistic answer until typed content exists.
    private StaticItemType ConvertKind(KindTest test) =>
        test switch
        {
            TextTest => StaticItemType.Text,
            CommentTest => StaticItemType.Comment,
            NamespaceNodeTest => StaticItemType.NamespaceNode,
            ProcessingInstructionTest pi => StaticItemType.ProcessingInstruction(pi.Target),
            ElementTest element => StaticItemType.Element(
                element.Name is null || IsAnyNamespaceName(element.Name)
                    ? null
                    : Expand(element.Name, Context.DefaultElementNamespace ?? string.Empty)
            ),
            AttributeTest attribute => StaticItemType.Attribute(
                attribute.Name is null ? null : Expand(attribute.Name, string.Empty)
            ),
            DocumentTest { Element: ElementTest } document => StaticItemType.Document(
                (ConvertKind(document.Element) is { Kind: StaticItemKind.Element } element ? element : null)
            ),
            DocumentTest => StaticItemType.Document(),
            SchemaElementTest => StaticItemType.Element(),
            SchemaAttributeTest => StaticItemType.Attribute(),
            _ => StaticItemType.AnyNode,
        };

    private bool IsAnyNamespaceName(QualifiedName name) =>
        Context.AnyElementNamespace && name.Prefix is null && name.NamespaceUri is null;

    // The default element namespace names the unprefixed types of an expression; ##any puts them in the XML Schema namespace.
    private string UnprefixedTypeNamespace =>
        Context.AnyElementNamespace
            ? "http://www.w3.org/2001/XMLSchema"
            : Context.DefaultElementNamespace ?? string.Empty;

    private XPathQName Expand(QualifiedName name, string unprefixedNamespace) =>
        Expand(name.Prefix, name.NamespaceUri, name.LocalName, name.Location, unprefixedNamespace);

    private XPathQName Expand(
        string? prefix,
        string? namespaceUri,
        string localName,
        SourceSpan location,
        string unprefixedNamespace
    )
    {
        if (namespaceUri is not null)
        {
            return new XPathQName(namespaceUri, localName);
        }

        if (prefix is null)
        {
            return new XPathQName(unprefixedNamespace, localName);
        }

        return Context.TryResolveNamespace(prefix, out var resolved)
            ? new XPathQName(resolved!, localName)
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0081, location.Offset, location.Length);
    }
}
