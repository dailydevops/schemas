namespace NetEvolve.Schemas.XQuery.Modules;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Delta3;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Prolog.Variables;

/// <summary>
/// The function item of a function of a loaded library module. The values of the module live in the run that loaded it, not in the context of the caller, so a
/// call puts the run in front of the slots of the context and the provider of the module in place for the span of the call, and puts both back afterwards. The
/// item therefore keeps working after the load returned, from a caller with variables of its own.
/// </summary>
internal sealed class LoadedModuleFunction : XdmFunction
{
    private readonly IXQueryModuleProvider _provider;
    private readonly bool _trusted;
    private readonly GlobalVariableRun _run;
    private readonly UserFunction _function;

    /// <inheritdoc />
    internal override IReadOnlyList<FunctionAnnotation> Annotations => _function.Annotations;

    /// <summary>Initializes a new instance of the <see cref="LoadedModuleFunction"/> class.</summary>
    /// <param name="provider">The provider of the calls that the function makes: the loader of the evaluation, or the refusal of an untrusted module.</param>
    /// <param name="run">The values of the variables of the module.</param>
    /// <param name="function">The declared function.</param>
    /// <param name="trusted"><see langword="false"/> when the function may not reach external resources.</param>
    public LoadedModuleFunction(
        IXQueryModuleProvider provider,
        GlobalVariableRun run,
        UserFunction function,
        bool trusted = true
    )
        : base(function.Name, NamedFunction.SignatureOf(function, function.MinArity))
    {
        _provider = provider;
        _trusted = trusted;
        _run = run;
        _function = function;
    }

    /// <inheritdoc/>
    public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        var provider = context.ModuleProvider;
        var resolver = context.Variables.SlotResolver;
        var resources = context.ResourceResolver;
        var entities = context.AllowExternalEntities;
        context.ModuleProvider = _provider;
        if (!_trusted)
        {
            // An untrusted function reads no external resource, whatever the caller may read.
            context.ResourceResolver = null;
            context.AllowExternalEntities = false;
        }

        context.Variables.SlotResolver = new RunSlotResolver(_run, resolver);
        try
        {
            return _function.Call(context, arguments);
        }
        finally
        {
            context.ResourceResolver = resources;
            context.AllowExternalEntities = entities;
            context.Variables.SlotResolver = resolver;
            context.ModuleProvider = provider;
        }
    }
}
