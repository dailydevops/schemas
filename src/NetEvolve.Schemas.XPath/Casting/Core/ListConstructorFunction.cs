namespace NetEvolve.Schemas.XPath.Casting.Core;

using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The constructor function of a built-in list type, <c>xs:NMTOKENS</c>, <c>xs:IDREFS</c>, or <c>xs:ENTITIES</c> (XPath 3.1, 3.14.4; Functions and
/// Operators 3.1, 18): the string of the argument is split at white space, and every token is cast to the item type of the list.
/// </summary>
/// <remarks>A value that is neither <c>xs:string</c> nor <c>xs:untypedAtomic</c> is XPTY0004, and a string without a token is FORG0001, as the list types need at least one item.</remarks>
internal sealed class ListConstructorFunction : XPathFunction
{
    private static readonly XPathParameterType[] Parameters = [new(XPathItemType.AnyAtomic, Occurrence.ZeroOrOne)];
    private static readonly char[] Whitespace = [' ', '\t', '\n', '\r'];

    private readonly XdmTypeId _itemType;
    private readonly CastingTable _table;

    /// <summary>Initializes a new instance of the <see cref="ListConstructorFunction"/> class.</summary>
    /// <param name="name">The expanded name of the list type.</param>
    /// <param name="itemType">The item type of the list.</param>
    /// <param name="table">The casting table.</param>
    public ListConstructorFunction(XPathQName name, XdmTypeId itemType, CastingTable table)
        : base(name, 1, 1, Parameters)
    {
        _itemType = itemType;
        _table = table;
    }

    /// <summary>Creates the constructor functions of the three built-in list types.</summary>
    /// <param name="table">The casting table.</param>
    /// <returns>The functions.</returns>
    /// <exception cref="System.ArgumentNullException"><paramref name="table"/> is <see langword="null"/>.</exception>
    public static IReadOnlyList<ListConstructorFunction> Create(CastingTable table)
    {
        ArgumentNullException.ThrowIfNull(table);

        return [Of("NMTOKENS", "NMTOKEN", table), Of("IDREFS", "IDREF", table), Of("ENTITIES", "ENTITY", table)];
    }

    private static ListConstructorFunction Of(string list, string item, CastingTable table) =>
        new(new XPathQName(XdmTypes.SchemaNamespace, list), XdmTypes.Get(item), table);

    /// <inheritdoc />
    /// <remarks>XPath 2.0 defines constructor functions for atomic types only.</remarks>
    public override XPathVersionMask Versions => XPathVersionMask.V30 | XPathVersionMask.V31;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var argument = invocation.Arguments[0];
        if (argument.Count == 0)
        {
            invocation.Result = XdmSequence.Empty;
            return XPathEvaluationStatus.Ok;
        }

        var source = argument[0];
        if (!source.TryGetString(out var text) && !source.TryGetUntypedAtomic(out text))
        {
            invocation.Diagnostic = XPathDiagnostic.Create(XPathErrorCodes.XPTY0004);
            return XPathEvaluationStatus.Error;
        }

        var tokens = text!.Split(Whitespace, StringSplitOptions.RemoveEmptyEntries);
        if (tokens.Length == 0)
        {
            invocation.Diagnostic = XPathDiagnostic.Create(XPathErrorCodes.FORG0001);
            return XPathEvaluationStatus.Error;
        }

        var items = new XdmItem[tokens.Length];
        for (var i = 0; i < tokens.Length; i++)
        {
            var status = _table.TryCast(XdmItem.FromString(tokens[i]), _itemType, out items[i]);
            if (status != CastStatus.Ok)
            {
                invocation.Diagnostic = XPathDiagnostic.Create(status.ToErrorCode());
                return XPathEvaluationStatus.Error;
            }
        }

        invocation.Result = XdmSequence.FromOwnedArray(items);
        return XPathEvaluationStatus.Ok;
    }
}
