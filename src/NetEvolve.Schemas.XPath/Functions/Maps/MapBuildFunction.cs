namespace NetEvolve.Schemas.XPath.Functions.Maps;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Functions.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Arrays;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>map:build</c> (Functions and Operators 4.0, baseline f0c99407): a map with an entry for each key that <c>$key($item, $pos)</c> gives for the
/// items of the input, in order, whose value is <c>$value($item, $pos)</c>. An item whose key function gives the empty sequence adds no
/// entry. The default of both functions is the identity. The <c>duplicates</c> option of <c>$options</c> says what happens to a key that
/// occurs again: <c>combine</c> (the default; the values are concatenated and the entry keeps its first position), <c>reject</c>
/// (FOJS0003), <c>use-first</c>, <c>use-last</c>, <c>use-any</c> (which behaves like <c>use-first</c>), or a function item that gets the existing value and the new value and gives the value to keep.
/// </summary>
/// <remarks>
/// An option other than <c>duplicates</c> is XPTY0004, as the option parameter conventions say, unless its name is an <c>xs:QName</c> in a
/// namespace, which is ignored. The <c>duplicates</c> function may declare fewer than two parameters.
/// </remarks>
internal sealed class MapBuildFunction : Xpath4MapFunction
{
    /// <summary>Initializes a new instance of the <see cref="MapBuildFunction"/> class.</summary>
    public MapBuildFunction()
        : base("build", 1, AnyItems, OptionalItem, OptionalItem, OptionalItem) { }

    /// <inheritdoc />
    /// <exception cref="XPathException">A callback is no function item of the declared arity or lower, an option has the wrong type (XPTY0004), a key is a function item without a typed value (FOTY0013), the option value is not permitted (FOJS0005), or the policy is <c>reject</c> and a key occurs twice (FOJS0003).</exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        var arguments = invocation.Arguments;
        var input = arguments[0];
        var keyFunction = Optional(arguments, 1, 2);
        var valueFunction = Optional(arguments, 2, 2);
        var duplicates = ReadDuplicates(arguments.Length > 3 ? arguments[3] : default);

        var call = new XdmSequence[2];
        var map = XdmMap.Empty;
        for (var i = 0; i < input.Count; i++)
        {
            invocation.Context.Charge(1);
            call[0] = XdmSequence.Create(input[i]);
            call[1] = XdmSequence.Create(XdmItem.FromInteger(i + 1));

            var keys = XPathAtomization.Atomize(
                keyFunction is null ? call[0] : Callbacks.Call(keyFunction, invocation.Context, call),
                invocation.Context.Annotations
            );
            if (keys.IsEmpty)
            {
                continue;
            }

            var value = valueFunction is null ? call[0] : Callbacks.Call(valueFunction, invocation.Context, call);
            for (var k = 0; k < keys.Count; k++)
            {
                map = Add(map, keys[k], value, duplicates, invocation.Context);
            }
        }

        invocation.Result = map.ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    private static XdmMap Add(
        XdmMap map,
        in XdmItem key,
        in XdmSequence value,
        Duplicates duplicates,
        XPathEvaluationContext context
    )
    {
        if (!map.TryGetEntry(key, out var existing))
        {
            return map.Put(key, value);
        }

        switch (duplicates.Policy)
        {
            case Policy.Reject:
                throw XPathErrors.Exception(XPathErrorCodes.FOJS0003);
            case Policy.UseLast:
                return map.Put(existing.Key, value);
            case Policy.Combine:
                return map.Put(existing.Key, XdmSequence.Concat(existing.Value, value));
            case Policy.Function:
                var pair = new[] { existing.Value, value };
                return map.Put(existing.Key, Callbacks.Call(duplicates.Function!, context, pair));
            default:
                return map;
        }
    }

    // The callback argument, or null when the argument is absent or empty and the identity takes its place.
    private static XdmFunction? Optional(ReadOnlySpan<XdmSequence> arguments, int index, int maxArity) =>
        index < arguments.Length && !arguments[index].IsEmpty ? Callbacks.Require(arguments[index], maxArity) : null;

    // The option parameter conventions of the draft: the options are a map; the option name is any value that is the same key as the
    // string; an option whose name the function does not define is XPTY0004, unless the name is an xs:QName in a namespace.
    private static Duplicates ReadDuplicates(in XdmSequence options)
    {
        if (options.IsEmpty)
        {
            return new Duplicates(Policy.Combine, null);
        }

        if (!XdmMap.TryRead(options, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var duplicates = default(XdmSequence);
        foreach (var entry in map!.Entries())
        {
            if (TextOf(entry.Key) == "duplicates")
            {
                duplicates = entry.Value;
            }
            else if (!IsQualifiedName(entry.Key))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        if (duplicates.IsEmpty)
        {
            return new Duplicates(Policy.Combine, null);
        }

        if (duplicates.Count != 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        // The type is enum(...) | fn(item()*, item()*) as item()*: a function item with fewer parameters is coerced like any callback.
        if (duplicates[0].TryGetFunction(out var function))
        {
            return function!.Arity <= 2
                ? new Duplicates(Policy.Function, function)
                : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        return TextOf(duplicates[0]) switch
        {
            "combine" => new Duplicates(Policy.Combine, null),
            "reject" => new Duplicates(Policy.Reject, null),
            "use-first" or "use-any" => new Duplicates(Policy.UseFirst, null),
            "use-last" => new Duplicates(Policy.UseLast, null),
            null => throw XPathErrors.Exception(XPathErrorCodes.XPTY0004),
            _ => throw XPathErrors.Exception(XPathErrorCodes.FOJS0005),
        };
    }

    // The string of an xs:string, xs:untypedAtomic, or xs:anyURI item, which coerces to the xs:string of the option; null for any other item.
    private static string? TextOf(in XdmItem item) =>
        item.TryGetString(out var text) || item.TryGetUntypedAtomic(out text) || item.TryGetAnyUri(out text)
            ? text
            : null;

    private static bool IsQualifiedName(in XdmItem item) =>
        item.TryGetQName(out var name) && !string.IsNullOrEmpty(name!.Name.NamespaceName);

    private enum Policy
    {
        Combine,
        Reject,
        UseFirst,
        UseLast,
        Function,
    }

    private readonly struct Duplicates(Policy policy, XdmFunction? function)
    {
        public Policy Policy { get; } = policy;

        public XdmFunction? Function { get; } = function;
    }
}
