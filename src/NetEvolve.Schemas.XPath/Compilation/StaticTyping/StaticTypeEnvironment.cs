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

    /// <summary>Gets the static type of a variable reference: the declared type, else <c>item()*</c>.</summary>
    /// <param name="name">The name in the reference.</param>
    /// <returns>The static type.</returns>
    public StaticType VariableType(QualifiedName name)
    {
        ArgumentNullException.ThrowIfNull(name);

        try
        {
            var qname = Expand(name, string.Empty);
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

        var namespaceName = name.NamespaceUri ?? Context.DefaultFunctionNamespace;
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
        StaticItemType.Atomic(Expand(name, Context.DefaultElementNamespace ?? string.Empty), Context.SchemaProvider);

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
                return StaticItemType.Map(ResolveAtomic(map.KeyType.Name).AtomicType, ConvertCore(map.ValueType));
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
                element.Name is null ? null : Expand(element.Name, Context.DefaultElementNamespace ?? string.Empty)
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

    private XPathQName Expand(QualifiedName name, string unprefixedNamespace)
    {
        if (name.NamespaceUri is not null)
        {
            return new XPathQName(name.NamespaceUri, name.LocalName);
        }

        if (name.Prefix is null)
        {
            return new XPathQName(unprefixedNamespace, name.LocalName);
        }

        return Context.TryResolveNamespace(name.Prefix, out var namespaceUri)
            ? new XPathQName(namespaceUri!, name.LocalName)
            : throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
    }
}
