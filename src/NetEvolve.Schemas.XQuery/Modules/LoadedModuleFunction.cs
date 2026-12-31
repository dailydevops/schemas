namespace NetEvolve.Schemas.XQuery.Modules;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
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
    private readonly XQueryModuleLoader _loader;
    private readonly GlobalVariableRun _run;
    private readonly UserFunction _function;

    /// <inheritdoc />
    internal override IReadOnlyList<FunctionAnnotation> Annotations => _function.Annotations;

    /// <summary>Initializes a new instance of the <see cref="LoadedModuleFunction"/> class.</summary>
    /// <param name="loader">The loader of the evaluation that loaded the module.</param>
    /// <param name="run">The values of the variables of the module.</param>
    /// <param name="function">The declared function.</param>
    public LoadedModuleFunction(XQueryModuleLoader loader, GlobalVariableRun run, UserFunction function)
        : base(function.Name, NamedFunction.SignatureOf(function, function.MinArity))
    {
        _loader = loader;
        _run = run;
        _function = function;
    }

    /// <inheritdoc/>
    public override XdmSequence Invoke(XPathEvaluationContext context, ReadOnlySpan<XdmSequence> arguments)
    {
        ArgumentNullException.ThrowIfNull(context);

        var provider = context.ModuleProvider;
        var resolver = context.Variables.SlotResolver;
        context.ModuleProvider = _loader;
        context.Variables.SlotResolver = new RunSlotResolver(_run, resolver);
        try
        {
            return _function.Call(context, arguments);
        }
        finally
        {
            context.Variables.SlotResolver = resolver;
            context.ModuleProvider = provider;
        }
    }
}
