namespace NetEvolve.Schemas.XPath.Functions.Delta3;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Xml.Datatypes.Decimals;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Maps;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// <c>fn:load-xquery-module($module-uri as xs:string, $options as map(*)) as map(*)</c> (Functions and Operators 3.1, 16.3.1): loads an XQuery library module.
/// The package has no XQuery processor of its own. The function checks its arguments and the types of the options, and then asks the
/// <see cref="IXQueryModuleProvider"/> of the evaluation context; a context without a provider raises FOQM0006, which is how the function is denied by default.
/// </summary>
/// <remarks>
/// The XQuery package sets the provider for the span of an evaluation, so the function registry stays as it is: this stub is the only registration of the function.
/// Without a provider the option values are not type-checked, because nothing is ever loaded (a malformed value gives FOQM0006 and not XPTY0004).
/// </remarks>
internal sealed class LoadXQueryModuleFunction : Delta3Function
{
    private static readonly XPathErrorCode FOQM0001 = new("FOQM0001");
    private static readonly XPathErrorCode FOQM0006 = new("FOQM0006");

    private static readonly string[] OptionNames =
    [
        "xquery-version",
        "trusted",
        "location-hints",
        "content",
        "context-value",
        "context-item",
        "variables",
        "vendor-options",
    ];

    private static readonly XPathParameterType OneDecimal = new(XPathItemType.Decimal, Occurrence.ExactlyOne);
    private static readonly XPathParameterType OneBoolean = new(XPathItemType.Boolean, Occurrence.ExactlyOne);
    private static readonly XPathParameterType OptionalItemType = new(XPathItemType.Item, Occurrence.ZeroOrOne);

    /// <summary>Initializes a new instance of the <see cref="LoadXQueryModuleFunction"/> class.</summary>
    /// <param name="withOptions"><see langword="true"/> for the two-argument form.</param>
    /// <param name="version40"><see langword="true"/> for the form of XPath 4.0, whose result is labeled with its record type.</param>
    public LoadXQueryModuleFunction(bool withOptions, bool version40 = false)
        : base("load-xquery-module", withOptions ? 2 : 1, withOptions ? 2 : 1, ParametersOf(withOptions, version40)) =>
        IsVersion40 = version40;

    /// <summary>Gets a value indicating whether the instance serves XPath 4.0.</summary>
    internal bool IsVersion40 { get; }

    /// <inheritdoc />
    public override XPathVersionMask Versions => IsVersion40 ? XPathVersionMask.V40 : XPathVersionMask.V31;

    /// <inheritdoc />
    /// <exception cref="XPathException">
    /// The options are no map or an option has the wrong type (XPTY0004), the module URI is empty (FOQM0001), no provider is available (FOQM0006), or the
    /// provider fails.
    /// </exception>
    public override XPathEvaluationStatus Invoke(ref XPathFunctionCall invocation)
    {
        XdmMap? options = null;
        // Under XPath 4.0 the options are optional: the empty sequence stands for no options.
        if (
            invocation.Arguments.Length > 1
            && !(IsVersion40 && invocation.Arguments[1].Count == 0)
            && !XdmMap.TryRead(in invocation.Arguments[1], out options)
        )
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        if (invocation.Arguments[0].Count != 1 || !invocation.Arguments[0][0].TryGetString(out var uri) || uri is null)
        {
            throw Failure(FOQM0006, "No XQuery processor is available.");
        }

        if (uri.Length == 0)
        {
            throw Failure(FOQM0001, "The module URI is a zero-length string.");
        }

        if (invocation.Context.ModuleProvider is not { } provider)
        {
            throw Failure(FOQM0006, "No XQuery processor is available.");
        }

        var request = Read(invocation.Context, uri, options, IsVersion40);
        var module = provider.Load(invocation.Context, in request);
        invocation.Result = (
            IsVersion40 ? module.WithLabel(BuiltInRecordTypes.Get("load-xquery-module-record")) : module
        ).ToSequence();
        return XPathEvaluationStatus.Ok;
    }

    // The option parameter conventions (Functions and Operators 3.1, 1.5): a key is any value that equals the name as a string, an entry with another name is
    // ignored, and a value is converted to the required type by the function conversion rules.
    private static XQueryModuleLoad Read(XPathEvaluationContext context, string uri, XdmMap? options, bool version40)
    {
        if (options is null || options.Count == 0)
        {
            // An untrusted load is the default under XPath 4.0.
            return version40
                ? new XQueryModuleLoad(uri, null, [], null, XdmMap.Empty, null, false)
                : XQueryModuleLoad.Of(uri);
        }

        if (version40)
        {
            CheckNames(options);
        }

        XsdDecimal? version = null;
        if (TryGet(options, "xquery-version", out var versionValue))
        {
            version = ReadDecimal(Convert(context, versionValue, OneDecimal));
        }

        var hints = Array.Empty<string>();
        if (TryGet(options, "location-hints", out var hintValues))
        {
            var converted = Convert(context, hintValues, StringItems);
            var list = new List<string>(converted.Count);
            for (var i = 0; i < converted.Count; i++)
            {
                if (!converted[i].TryGetString(out var hint) || hint is null)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }

                list.Add(hint);
            }

            hints = list.ToArray();
        }

        XdmItem? contextItem = null;
        var hasContextItem = TryGet(options, "context-item", out var itemValue);
        if (hasContextItem)
        {
            var converted = Convert(context, itemValue, OptionalItemType);
            if (converted.Count == 1)
            {
                contextItem = converted[0];
            }
        }

        // XPath 4.0: context-value is the context value of the globals; the provider takes one item, and giving both options is an error.
        if (version40 && TryGet(options, "context-value", out var contextValue))
        {
            if (hasContextItem)
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }

            if (contextValue.Count > 1)
            {
                throw Failure(FOQM0006, "A context value of more than one item is not supported.");
            }

            if (contextValue.Count == 1)
            {
                contextItem = contextValue[0];
            }
        }

        string? content = null;
        var trusted = !version40;
        if (version40)
        {
            if (TryGet(options, "content", out var contentValue))
            {
                var converted = Convert(context, contentValue, OneString);
                if (converted[0].TryGetString(out var text) && text is { Length: > 0 })
                {
                    content = text;
                }
            }

            if (TryGet(options, "trusted", out var trustedValue))
            {
                var converted = Convert(context, trustedValue, OneBoolean);
                if (!converted[0].TryGetBoolean(out trusted))
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }
            }
        }

        var variables = XdmMap.Empty;
        if (TryGet(options, "variables", out var variableValue))
        {
            variables = ReadQNameMap(variableValue);
        }

        // The vendor options have no meaning here, but a value of the wrong type is an error all the same.
        if (TryGet(options, "vendor-options", out var vendorValue))
        {
            _ = ReadQNameMap(vendorValue);
        }

        return new XQueryModuleLoad(uri, version, hints, contextItem, variables, content, trusted);
    }

    // The option parameter conventions of XPath 4.0: a key that names no option is an error, unless it is a QName in a namespace (a vendor option), which is ignored.
    private static void CheckNames(XdmMap options)
    {
        foreach (var entry in options.Entries())
        {
            if (entry.Key.TryGetString(out var name) && name is not null)
            {
                if (Array.IndexOf(OptionNames, name) < 0)
                {
                    throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
                }
            }
            else if (!entry.Key.TryGetQName(out var qname) || string.IsNullOrEmpty(qname!.Name.NamespaceName))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }
    }

    private static bool TryGet(XdmMap options, string name, out XdmSequence value) =>
        options.TryGet(XdmItem.FromString(name), out value);

    private static XdmSequence Convert(XPathEvaluationContext context, in XdmSequence value, XPathParameterType type) =>
        FunctionConversion.Convert(in value, type, context.Annotations, context.Limits, context);

    private static XsdDecimal ReadDecimal(in XdmSequence value)
    {
        if (value.Count == 1)
        {
            if (value[0].TryGetDecimal(out var number))
            {
                return number;
            }

            if (value[0].TryGetInteger(out var integer))
            {
                return new XsdDecimal(integer, 0);
            }
        }

        throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
    }

    // map(xs:QName, item()*): the value is one map, and every key is an xs:QName.
    private static XdmMap ReadQNameMap(in XdmSequence value)
    {
        if (!XdmMap.TryRead(in value, out var map))
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
        }

        foreach (var entry in map!.Entries())
        {
            if (!entry.Key.TryGetQName(out _))
            {
                throw XPathErrors.Exception(XPathErrorCodes.XPTY0004);
            }
        }

        return map;
    }

    private static XPathException Failure(XPathErrorCode code, string message) =>
        new(new XPathDiagnostic(code, XPathErrorKind.Function, message, -1, 0));

    private static XPathParameterType[] ParametersOf(bool withOptions, bool version40) =>
        withOptions
            ? [OneString, new(XPathItemType.Item, version40 ? Occurrence.ZeroOrOne : Occurrence.ExactlyOne)]
            : [OneString];
}
