namespace NetEvolve.Schemas.XPath.Functions.Maps;

using System;
using NetEvolve.Schemas.Xml.Datatypes.QNames;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>map:merge</c> (Functions and Operators 3.1, 17.1.2): one map with the entries of all the maps of the first argument. The
/// <c>duplicates</c> option of the second argument says what happens to a key that two maps share: <c>use-first</c> (the default),
/// <c>use-last</c>, <c>use-any</c>, <c>combine</c> (the values are concatenated in order), or <c>reject</c> (FOJS0003).
/// </summary>
/// <remarks>
/// Limitation: <c>use-any</c> behaves like <c>use-first</c>; other options of the option map are ignored. Functions and Operators 4.0 (qt4cg/qtspecs
/// commit f0c99407) lets the options be the empty sequence and lets <c>duplicates</c> be a function item that gets the existing value and the new value of a
/// key and gives the value to keep (it may declare fewer than two parameters); that form is a function of its own, visible in XPath 4.0 only, and XPath 3.1 keeps the form above.
/// </remarks>
internal sealed class MapMergeFunction : XPathFunction
{
    private static readonly XdmItem DuplicatesKey = XdmItem.FromString("duplicates");

    private readonly bool _functions;

    /// <summary>Initializes a new instance of the <see cref="MapMergeFunction"/> class.</summary>
    /// <param name="functions"><see langword="true"/> for the XPath 4.0 form, whose options may be empty and whose <c>duplicates</c> option may be a function item.</param>
    public MapMergeFunction(bool functions = false)
        : base(
            new XPathQName(MapFunction.MapNamespace, "merge"),
            1,
            2,
            [
                new(XPathItemType.Item, Syntax.Tree.Occurrence.ZeroOrMore),
                new(
                    XPathItemType.Item,
                    functions ? Syntax.Tree.Occurrence.ZeroOrOne : Syntax.Tree.Occurrence.ExactlyOne
                ),
            ]
        ) => _functions = functions;

    /// <inheritdoc />
    public override XPathVersionMask Versions => _functions ? XPathVersionMask.V40 : XPathVersionMask.V31;

    /// <inheritdoc />
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var maps = invocation.Arguments[0];
        var duplicates =
            invocation.Arguments.Length > 1
                ? ReadDuplicates(invocation.Arguments[1], _functions)
                : new Duplicates(Policy.UseFirst, null);

        var merged = XdmMap.Empty;
        for (var i = 0; i < maps.Count; i++)
        {
            if (!maps[i].TryGetFunction(out var function) || function is not XdmMap map)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            // The merge of one record is a plain map with the same entries: the label does not survive.
            merged =
                i == 0
                    ? (map.Label is null ? map : Merge(XdmMap.Empty, map, duplicates, invocation.Context))
                    : Merge(merged, map, duplicates, invocation.Context);
        }

        invocation.Result = merged.ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    private static XdmMap Merge(XdmMap target, XdmMap source, Duplicates duplicates, XPathEvaluationContext context)
    {
        foreach (var entry in source.Entries())
        {
            if (!target.TryGetEntry(entry.Key, out var existing))
            {
                target = target.Put(entry.Key, entry.Value);
                continue;
            }

            switch (duplicates.Policy)
            {
                case Policy.Reject:
                    throw XPathErrors.Exception(XPathErrorCodes.FOJS0003);
                case Policy.UseLast:
                    target = target.Put(entry.Key, entry.Value);
                    break;
                case Policy.Combine:
                    target = target.Put(existing.Key, XdmSequence.Concat(existing.Value, entry.Value));
                    break;
                case Policy.Function:
                    context.Charge(1);
                    target = target.Put(
                        existing.Key,
                        Callbacks.Call(duplicates.Callback!, context, new[] { existing.Value, entry.Value })
                    );
                    break;
                default:
                    break;
            }
        }

        return target;
    }

    private static Duplicates ReadDuplicates(in XdmSequence options, bool functions)
    {
        if (options.Count == 0)
        {
            return new Duplicates(Policy.UseFirst, null);
        }

        if (!XdmMap.TryRead(options, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (!map!.TryGet(DuplicatesKey, out var value))
        {
            return new Duplicates(Policy.UseFirst, null);
        }

        // XPath 4.0: the option is enum(...) | fn(item()*, item()*) as item()*, so a function item with fewer parameters is coerced like any callback.
        if (functions && value.Count == 1 && value[0].TryGetFunction(out var callback))
        {
            return callback!.Arity <= 2
                ? new Duplicates(Policy.Function, callback)
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (value.Count != 1 || !(value[0].TryGetString(out var text) || value[0].TryGetUntypedAtomic(out text)))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return text switch
        {
            "use-first" or "use-any" => new Duplicates(Policy.UseFirst, null),
            "use-last" => new Duplicates(Policy.UseLast, null),
            "combine" => new Duplicates(Policy.Combine, null),
            "reject" => new Duplicates(Policy.Reject, null),
            _ => throw XPathErrors.Exception(XPathErrorCodes.FOJS0005),
        };
    }

    private enum Policy
    {
        UseFirst = 0,
        UseLast = 1,
        Combine = 2,
        Reject = 3,
        Function = 4,
    }

    private readonly struct Duplicates(Policy policy, XdmFunction? callback)
    {
        public Policy Policy { get; } = policy;

        public XdmFunction? Callback { get; } = callback;
    }
}
