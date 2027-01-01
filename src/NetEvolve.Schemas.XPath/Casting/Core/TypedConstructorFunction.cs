namespace NetEvolve.Schemas.XPath.Casting.Core;

using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The constructor function of a declared item type that is a generalized atomic type (XQuery 4.0, Item Type Declarations): <c>p:name($arg as xs:anyAtomicType?) as p:name?</c>.
/// The empty sequence gives the empty sequence; a value is cast as <c>cast as p:name</c> does.
/// </summary>
internal sealed class TypedConstructorFunction : XPathFunction
{
    private static readonly XPathParameterType[] Parameters = [new(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne)];

    private readonly TypedCastPlan _plan;
    private readonly ItemType _type;
    private readonly XPathStaticContext _declaration;

    private TypedConstructorFunction(XPathQName name, TypedCastPlan plan, ItemType type, XPathStaticContext declaration)
        : base(name, 1, 1, Parameters)
    {
        _plan = plan;
        _type = type;
        _declaration = declaration;
    }

    /// <summary>
    /// Binds the function to the static context of its use: a lexical <c>xs:QName</c> or <c>xs:NOTATION</c> in the definition of the type resolves its prefix against the
    /// namespaces in scope where the function is called, as the constructor function of a built-in type does, and not against the namespaces of the declaration.
    /// </summary>
    /// <param name="statics">The static context of the call, of the named reference, or of <c>fn:function-lookup</c>.</param>
    /// <returns>A function bound to <paramref name="statics"/>, or this function when the declaration and the use share a context.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="statics"/> is <see langword="null"/>.</exception>
    public TypedConstructorFunction BindTo(XPathStaticContext statics)
    {
        ArgumentNullException.ThrowIfNull(statics);

        if (ReferenceEquals(statics, _declaration))
        {
            return this;
        }

        var table = CastingCatalog.Default.Table;
        try
        {
            var plan = TypedCastPlan.Create(
                _type,
                new StringLiteral(_type.Location, string.Empty),
                _declaration,
                _declaration.UnboundedTemporal ? table.Unbounded : table,
                statics
            );
            return new(Name, plan, _type, _declaration);
        }
        catch (XPathException)
        {
            return this;
        }
    }

    /// <summary>Tells whether an item type is a generalized atomic type: an atomic type, an enumeration, or a choice of those, and no record type.</summary>
    /// <param name="type">The item type, with its named item types expanded.</param>
    /// <param name="context">The static context of the declaration.</param>
    /// <returns><see langword="true"/> for a generalized atomic type.</returns>
    public static bool IsGeneralizedAtomic(ItemType type, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(context);

        return type switch
        {
            ParenthesizedItemType parenthesized => IsGeneralizedAtomic(parenthesized.Inner, context),
            ChoiceItemType choice => AllAtomic(choice, context),
            EnumerationType => true,
            AtomicType atomic => !LabeledRecordTypes.TryResolve(atomic.Name, context, out _),
            _ => false,
        };
    }

    /// <summary>Creates the constructor function of a declared type.</summary>
    /// <param name="name">The expanded name of the declared type.</param>
    /// <param name="type">The definition of the type.</param>
    /// <param name="context">The static context of the declaration.</param>
    /// <returns>The function, <see langword="null"/> when the definition is no generalized atomic type or does not bind as a cast target.</returns>
    public static TypedConstructorFunction? Create(XPathQName name, ItemType type, XPathStaticContext context)
    {
        ArgumentNullException.ThrowIfNull(type);
        ArgumentNullException.ThrowIfNull(context);

        if (!IsGeneralizedAtomic(type, context))
        {
            return null;
        }

        try
        {
            // The operand only decides how a lexical xs:QName resolves its prefix; a string literal is the value of an argument that is not a QName.
            var plan = TypedCastPlan.Create(
                type,
                new StringLiteral(type.Location, string.Empty),
                context,
                CastingCatalog.Default.Table.For(context)
            );
            return new(name, plan, type, context);
        }
        catch (XPathException)
        {
            return null;
        }
    }

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.Count == 0)
        {
            invocation.Result = XdmSequence.Empty;
            return XPathEvaluationStatus.Ok;
        }

        var status = _plan.TryCast(in argument, invocation.Context, out var result);
        if (status == CastStatus.Ok)
        {
            invocation.Result = result;
            return XPathEvaluationStatus.Ok;
        }

        invocation.Diagnostic = XPathDiagnostic.Create(status.ToErrorCode());
        return XPathEvaluationStatus.Error;
    }

    private static bool AllAtomic(ChoiceItemType choice, XPathStaticContext context)
    {
        foreach (var alternative in choice.Alternatives)
        {
            if (!IsGeneralizedAtomic(alternative, context))
            {
                return false;
            }
        }

        return true;
    }
}
