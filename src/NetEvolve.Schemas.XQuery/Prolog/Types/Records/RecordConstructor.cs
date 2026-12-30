namespace NetEvolve.Schemas.XQuery.Prolog.Types.Records;

using System;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The constructor function of a labeled record type (XQuery 4.0 draft, "Constructor Functions for Labeled Record Types") for one number of arguments: the name of the
/// record type, one parameter for each non-fixed field in order, and the record type as the result. The body is the map of the arguments; the coercion of the XPath
/// package gives the map its label, applies the initial values of the fields that were left out, the values of the fixed fields, and the integrity constraints
/// (XPDY0157), as it does for any other map that is coerced to the type. A call with keyword arguments is rewritten by the XPath package to such a coercion, so it can
/// skip any field that has an initial value and does not reach these functions.
/// </summary>
internal sealed class RecordConstructor : XPathFunction
{
    private readonly LabeledRecordType _record;
    private readonly string[] _names;

    /// <summary>Initializes a new instance of the <see cref="RecordConstructor"/> class.</summary>
    /// <param name="record">The record type.</param>
    /// <param name="names">The names of the fields that the arguments supply, in order.</param>
    public RecordConstructor(LabeledRecordType record, string[] names)
        : base(record.Name, names.Length, names.Length, Parameters(names.Length))
    {
        _record = record;
        _names = names;

        // The keyword calls of the XPath package recognize a record type by its constructor.
        IsRecordConstructor = true;
    }

    /// <inheritdoc/>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var map = XdmMap.Empty;
        var arguments = invocation.Arguments;
        for (var i = 0; i < _names.Length; i++)
        {
            var key = XdmItem.FromString(_names[i]);
            map = map.Put(in key, arguments[i]);
        }

        var context = invocation.Context;
        invocation.Result = XdmSequence.Create(
            XdmItem.FromFunction(_record.Coerce(map, context.Annotations, context.Limits, context))
        );
        return XPathEvaluationStatus.Ok;
    }

    // The types of the fields are applied by the coercion to the record type, which reports a value of the wrong type as XPTY0004.
    private static XPathParameterType[] Parameters(int count)
    {
        var parameters = new XPathParameterType[count];
        for (var i = 0; i < count; i++)
        {
            parameters[i] = new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrMore);
        }

        return parameters;
    }
}
