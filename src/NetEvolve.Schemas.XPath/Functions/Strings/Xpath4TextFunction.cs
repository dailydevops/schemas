namespace NetEvolve.Schemas.XPath.Functions.Strings;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.Atomization;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Functions.Nodes;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The base of the string functions that Functions and Operators 4.0 adds to the <c>fn</c> namespace: each one is visible in XPath 4.0
/// only (#50, #2773). It also reads the options map under the option parameter conventions of Functions and Operators 4.0, 1.4.
/// </summary>
/// <remarks>
/// Limitation: an option value that has the wrong type is XPTY0004, and so is a value that is not one of the permitted values of an
/// enumeration option; the draft leaves the code of the second case to each function and names none for these functions.
/// </remarks>
internal abstract class Xpath4TextFunction : TextFunction
{
    /// <summary>Initializes a new instance of the <see cref="Xpath4TextFunction"/> class.</summary>
    /// <param name="localName">The local name.</param>
    /// <param name="minArity">The minimum number of arguments.</param>
    /// <param name="maxArity">The maximum number of arguments.</param>
    /// <param name="parameters">The declared parameter types.</param>
    protected Xpath4TextFunction(
        string localName,
        int minArity,
        int maxArity,
        IReadOnlyList<XPathParameterType> parameters
    )
        : base(localName, minArity, maxArity, parameters) { }

    /// <inheritdoc />
    public override XPathVersionMask Versions => XPathVersionMask.V40;

    /// <summary>Gets <c>map(*)?</c>, declared as an optional item and checked when it is read.</summary>
    protected static XPathParameterType OptionalMap => new(XPathItemType.Item, Occurrence.ZeroOrOne);

    /// <summary>Gets <c>xs:integer</c> exactly once.</summary>
    protected static XPathParameterType OneInteger => new(XPathItemType.Integer, Occurrence.ExactlyOne);

    /// <summary>Reads the options argument.</summary>
    /// <param name="invocation">The call.</param>
    /// <param name="index">The position of the options argument; a call with fewer arguments uses the defaults.</param>
    /// <param name="names">The names of the options that the function defines.</param>
    /// <returns>The value of each option in the order of <paramref name="names"/>; <see langword="null"/> for an option that is not supplied.</returns>
    /// <exception cref="XPathException">The argument is not a map, or a key is not a string or has no meaning here (XPTY0004).</exception>
    protected static XdmSequence?[] ReadOptions(ref XPathFunctionCall invocation, int index, string[] names)
    {
        var values = new XdmSequence?[names.Length];
        if (index >= invocation.Arguments.Length || invocation.Arguments[index].IsEmpty)
        {
            return values;
        }

        if (!XdmMap.TryRead(invocation.Arguments[index], out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        foreach (var entry in map!.Entries())
        {
            // A key of type xs:QName in a namespace is an option of the implementation: this one has none, and the conventions let it go.
            if (entry.Key.TryGetQName(out var qualified) && !string.IsNullOrEmpty(qualified!.Name.NamespaceName))
            {
                continue;
            }

            var key = OptionName(entry.Key);
            var position = Array.IndexOf(names, key);
            if (position < 0)
            {
                // An option that the draft does not define: a type error (the keys of the options of these functions are strings).
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            values[position] = entry.Value;
        }

        return values;
    }

    /// <summary>Reads the string of an option: the value is atomized, and must then be one <c>xs:string</c>, <c>xs:untypedAtomic</c>, or <c>xs:anyURI</c>.</summary>
    /// <param name="value">The option value.</param>
    /// <param name="context">The evaluation context, which supplies the typed values of nodes.</param>
    /// <returns>The string.</returns>
    /// <exception cref="XPathException">The value is not exactly one such item (XPTY0004), or it has no typed value (a function item).</exception>
    protected static string OptionString(XdmSequence value, XPathEvaluationContext context)
    {
        var atomic = XPathAtomization.Atomize(value, context.Annotations, context.Limits);
        if (atomic.Count != 1)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        var item = atomic[0];
        if (item.TryGetString(out var text))
        {
            return text!;
        }

        if (item.TypeId == XdmTypeId.UntypedAtomic || item.TypeId == XdmTypeId.AnyUri)
        {
            return StringFunction.OfAtomic(in item);
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    /// <summary>Reads an option name: a string, or an <c>xs:untypedAtomic</c> or <c>xs:anyURI</c> that is the same key as the string.</summary>
    /// <param name="key">The key of the map entry.</param>
    /// <returns>The name.</returns>
    /// <exception cref="XPathException">The key is of another type (XPTY0004).</exception>
    protected static string OptionName(in XdmItem key)
    {
        if (key.TryGetString(out var text))
        {
            return text!;
        }

        return key.TypeId == XdmTypeId.UntypedAtomic || key.TypeId == XdmTypeId.AnyUri
            ? StringFunction.OfAtomic(in key)
            : throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }
}
