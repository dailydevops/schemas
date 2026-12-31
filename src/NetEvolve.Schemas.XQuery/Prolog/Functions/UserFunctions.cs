namespace NetEvolve.Schemas.XQuery.Prolog.Functions;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Evaluation.FunctionItems;
using NetEvolve.Schemas.XPath.Functions.Binding;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Prolog.Variables;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The functions that a main module declares (XQuery 1.0, section 4.15), and the resolver through which the calls of the module find them. <see cref="Declare"/>
/// expands the names and finds the static errors of the declarations; <see cref="CompileBodies"/> compiles the bodies once the variables are known. Every
/// function is declared before any body is compiled, so a call may name a function that is declared later and the functions may call each other.
/// </summary>
internal sealed class UserFunctions : IXPathFunctionResolver
{
    private const string XmlNamespace = "http://www.w3.org/XML/1998/namespace";
    private const string SchemaNamespace = "http://www.w3.org/2001/XMLSchema";
    private const string SchemaInstanceNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const string FunctionNamespace = "http://www.w3.org/2005/xpath-functions";

    private readonly Dictionary<XPathQName, List<UserFunction>> _byName;
    private XPathQName[] _hostVariables = [];

    private UserFunctions(IReadOnlyList<UserFunction> functions, Dictionary<XPathQName, List<UserFunction>> byName)
    {
        Functions = functions;
        _byName = byName;
    }

    /// <summary>Gets the functions in declaration order, the external ones included.</summary>
    public IReadOnlyList<UserFunction> Functions { get; }

    /// <summary>Starts an evaluation: reads the variables that the host declared in the static context, which the function bodies see.</summary>
    /// <param name="context">The evaluation context.</param>
    /// <returns>The scope; dispose it when the evaluation ends.</returns>
    public HostVariableSnapshot.Scope EnterHostVariables(XPathEvaluationContext context) =>
        _hostVariables.Length == 0 ? default : new HostVariableSnapshot(_hostVariables, context).Enter();

    /// <inheritdoc/>
    public bool TryResolve(XPathQName name, int arity, out XPathHostFunction? function) =>
        TryResolve(name, arity, publicOnly: false, out function);

    /// <summary>Finds a function the way a module that imports this one sees it: a <c>%private</c> function is not there.</summary>
    /// <param name="name">The expanded name.</param>
    /// <param name="arity">The number of arguments.</param>
    /// <param name="function">The function when there is one.</param>
    /// <returns><see langword="true"/> when the module declares a public function with the name and arity.</returns>
    public bool TryResolveImported(XPathQName name, int arity, out XPathHostFunction? function) =>
        TryResolve(name, arity, publicOnly: true, out function);

    private bool TryResolve(XPathQName name, int arity, bool publicOnly, out XPathHostFunction? function)
    {
        if (_byName.TryGetValue(name, out var candidates))
        {
            foreach (var candidate in candidates)
            {
                // An external function has no implementation here, so a call of it is a call of an unknown function (XPST0017).
                if (
                    candidate.MinArity == arity
                    && !candidate.Declaration.IsExternal
                    && !(publicOnly && candidate.IsPrivate)
                )
                {
                    function = candidate;
                    return true;
                }
            }
        }

        function = null;
        return false;
    }

    /// <summary>Declares the functions of a prolog.</summary>
    /// <param name="prolog">The declarations in source order.</param>
    /// <param name="context">The static context of the module with the namespaces of the prolog.</param>
    /// <param name="targetNamespace">The target namespace of a library module, <see langword="null"/> for a main module.</param>
    /// <param name="bindTypes">
    /// <see langword="false"/> to leave the types of the signatures unbound: a module that imports another cannot bind a name of the imported module until the
    /// link, which declares its functions again with the types bound.
    /// </param>
    /// <returns>The functions, <see langword="null"/> when the module declares none.</returns>
    /// <exception cref="XPathException">
    /// A declaration is not valid: a prefix is not bound (XPST0081), a type is not known (XPST0051), the namespace is not the target namespace of a library module
    /// (XQST0048), empty (XQST0060) or reserved (XQST0045), a parameter name is declared twice (XQST0039), or a name and arity are declared twice (XQST0034).
    /// </exception>
    public static UserFunctions? Declare(
        IReadOnlyList<PrologDeclaration> prolog,
        XPathStaticContext context,
        string? targetNamespace = null,
        bool bindTypes = true
    )
    {
        List<UserFunction>? functions = null;
        Dictionary<XPathQName, List<UserFunction>>? byName = null;
        var variablesBefore = 0;
        foreach (var declaration in prolog)
        {
            if (declaration is VariableDeclaration)
            {
                variablesBefore++;
                continue;
            }

            if (declaration is not FunctionDeclaration function)
            {
                continue;
            }

            var isPrivate = AnnotationRules.Check(function.Annotations, context, AnnotationSite.Function);
            var annotations = FunctionAnnotationResolver.Resolve(function.Annotations, context);
            foreach (var parameter in function.Parameters)
            {
                AnnotationWalker.Check(parameter.Type, context);
            }

            AnnotationWalker.Check(function.ReturnType, context);
            AnnotationWalker.Check(function.Body, context);
            var name = ExpandName(function, context, targetNamespace, isPrivate);
            var parameterNames = new XPathQName[function.Parameters.Count];
            var seen = new HashSet<XPathQName>();
            for (var i = 0; i < parameterNames.Length; i++)
            {
                var written = function.Parameters[i].Name;
                parameterNames[i] = TryExpand(written, context)
                    ?? throw XPathErrors.Exception(
                        XPathErrorCodes.XPST0081,
                        written.Location.Offset,
                        written.Location.Length
                    );
                if (!seen.Add(parameterNames[i]))
                {
                    throw XQueryErrors.CreateException(
                        "XQST0039",
                        $"The parameter '{written.LocalName}' of the function '{function.LocalName}' is declared twice.",
                        written.Location.Offset,
                        written.Location.Length
                    );
                }
            }

            var parameterTypes = new XPathParameterType[parameterNames.Length];
            for (var i = 0; i < parameterTypes.Length; i++)
            {
                parameterTypes[i] =
                    bindTypes && function.Parameters[i].Type is { } type
                        ? XPathParameterType.FromSequenceType(type, context)
                        : new XPathParameterType(XPathItemType.Item, Occurrence.ZeroOrMore);
            }

            XPathParameterType? result =
                bindTypes && function.ReturnType is { } returnType
                    ? XPathParameterType.FromSequenceType(returnType, context)
                    : null;

            // The optional parameters follow the required ones; the draft allows an optional parameter before a required one, which a call can
            // reach only by keywords, and the issue asks for a static error, which is the syntax error here because the draft names no code for it.
            var required = parameterNames.Length;
            for (var i = 0; i < parameterNames.Length; i++)
            {
                if (function.Parameters[i].IsRequired)
                {
                    if (required < i)
                    {
                        throw XPathErrors.Exception(
                            XPathErrorCodes.XPST0003,
                            function.Parameters[i].Name.Location.Offset,
                            function.Parameters[i].Name.Location.Length
                        );
                    }
                }
                else if (required == parameterNames.Length)
                {
                    required = i;
                }
            }

            byName ??= [];
            if (!byName.TryGetValue(name, out var same))
            {
                same = [];
                byName.Add(name, same);
            }

            // The arity ranges of the functions of one name must not overlap (XQuery 4.0 draft, "Function Declaration"); the declaration registers
            // one function for each arity of its range, so the overlap is a declared arity.
            var shared = new UserFunctionBody();
            for (var arity = required; arity <= parameterNames.Length; arity++)
            {
                foreach (var other in same)
                {
                    if (other.MinArity == arity)
                    {
                        throw XQueryErrors.CreateException(
                            "XQST0034",
                            $"The function '{function.LocalName}' with {arity} parameters is declared twice.",
                            function.NameSpan.Offset,
                            function.NameSpan.Length
                        );
                    }
                }
            }

            for (var arity = required; arity <= parameterNames.Length; arity++)
            {
                var declared = new UserFunction(
                    function,
                    name,
                    parameterNames,
                    parameterTypes,
                    result,
                    variablesBefore,
                    arity,
                    shared
                )
                {
                    IsPrivate = isPrivate,
                    DeclaredAnnotations = annotations,
                };

                // The signature of a function item of this function (XQuery 3.0, section 3.1.7) is the declared one, so that a function test matches it.
                for (var i = 0; i < arity && bindTypes; i++)
                {
                    if (function.Parameters[i].Type is { } parameterType)
                    {
                        declared.DeclareParameter(i, SequenceTypeInfo.Bind(parameterType, context));
                    }
                }

                if (bindTypes && function.ReturnType is { } resultType)
                {
                    declared.DeclareResult(arity, arity, SequenceTypeInfo.Bind(resultType, context));
                }

                same.Add(declared);
                (functions ??= []).Add(declared);
            }
        }

        return functions is null ? null : new UserFunctions(functions, byName!);
    }

    /// <summary>Declares the functions of a prolog again with the types of the signatures bound, once the type tables of the imported modules are linked.</summary>
    /// <param name="previous">The functions that were declared while the module was parsed, <see langword="null"/> for none.</param>
    /// <param name="prolog">The declarations in source order.</param>
    /// <param name="context">The static context of the module, whose type table is linked.</param>
    /// <param name="targetNamespace">The target namespace of a library module, <see langword="null"/> for a main module.</param>
    /// <returns>The functions, <see langword="null"/> when the module declares none.</returns>
    /// <exception cref="XPathException">A signature names a type that is not known (XPST0051).</exception>
    public static UserFunctions? Redeclare(
        UserFunctions? previous,
        IReadOnlyList<PrologDeclaration> prolog,
        XPathStaticContext context,
        string? targetNamespace
    )
    {
        var declared = Declare(prolog, context, targetNamespace);
        if (declared is not null && previous is not null && previous.Functions.Count == declared.Functions.Count)
        {
            // The decimal formats were assigned to the first declaration; the functions are the same ones in the same order.
            for (var i = 0; i < declared.Functions.Count; i++)
            {
                declared.Functions[i].Body.Formats = previous.Functions[i].Body.Formats;
            }
        }

        return declared;
    }

    /// <summary>Compiles the bodies of the declared functions.</summary>
    /// <param name="variables">The global variables of the module in declaration order.</param>
    /// <param name="source">The query text.</param>
    /// <param name="context">The static context of the module, which resolves the functions; it declares no variable.</param>
    /// <param name="registry">The lowerings.</param>
    /// <param name="imported">The variables of the modules that this module imports, which every body sees.</param>
    /// <param name="hostVariables">
    /// The variables of the host by name, in slot order, when the program holds several modules: they share one table, so the snapshot of the evaluation
    /// answers the slots of every module. <see langword="null"/> reads them from <paramref name="context"/>.
    /// </param>
    /// <exception cref="XPathException">A body does not compile (XPST0008, XPST0017, and the errors of the expression).</exception>
    public void CompileBodies(
        IReadOnlyList<GlobalVariable> variables,
        string source,
        XPathStaticContext context,
        LoweringRegistry registry,
        IReadOnlyList<GlobalVariable>? imported = null,
        XPathQName[]? hostVariables = null
    )
    {
        // A variable that the host declares by name is read by name at run time, so a body that read it so would see the variable of whoever calls the
        // function. The bodies read it from a host slot instead, and HostVariableSnapshot answers the slot with the value of the start of the evaluation. A
        // variable that the host keeps in a host slot of its own already is stable and stays as it is.
        var declared = context.ToBuilder();
        _hostVariables = hostVariables ?? HostVariableNames(context);
        foreach (var function in Functions)
        {
            // The functions of one declaration share the body and the defaults, which are compiled once.
            if (function.Declaration.Body is not { } body || function.Body.Expression is not null)
            {
                continue;
            }

            // The body sees the variables of the host, the global variables declared in front of the function, and its own parameters, which hide a
            // variable of the same name. A default value sees the same, without the parameters: its static context is the one of the declaration.
            var builder = context.ToBuilder();
            for (var i = 0; i < _hostVariables.Length; i++)
            {
                _ = builder.WithVariable(
                    _hostVariables[i],
                    HostVariableSnapshot.SlotBase + i,
                    declared.Variables[_hostVariables[i]]
                );
            }
            if (imported is not null)
            {
                foreach (var variable in imported)
                {
                    _ = builder.WithVariable(variable.Name, variable.Slot);
                }
            }

            // XQuery 3.0 lets a body read every global variable of its module, a later one included (section 4.15); the variables are computed on first
            // read, so a later one is ready when the call runs. XQuery 1.0 limits the body to the variables in front of the function.
            var visible = context.Version >= XPathVersion.V30 ? variables.Count : function.VariablesBefore;
            for (var i = 0; i < visible && i < variables.Count; i++)
            {
                _ = builder.WithVariable(variables[i].Name, variables[i].Slot);
            }

            var defaultContext = function.Declaration.HasDefaults ? builder.Build() : null;
            if (defaultContext is not null)
            {
                DirectConstructorSettings.Copy(context, defaultContext);
                var parameters = function.Declaration.Parameters;
                var defaults = new XPathExpression?[parameters.Count];
                for (var i = 0; i < defaults.Length; i++)
                {
                    if (parameters[i].Default is not { } value)
                    {
                        continue;
                    }

                    // A default is not in tail position of the function: a pending call would escape into the binding of the parameter.
                    var compiledDefault = HostCompilation.TryCompile(value, source, defaultContext, registry);
                    if (!compiledDefault.Success)
                    {
                        throw new XPathException(compiledDefault.Diagnostic);
                    }

                    defaults[i] = compiledDefault.Expression;
                }

                function.Body.Defaults = defaults;
            }

            foreach (var parameter in function.ParameterNames)
            {
                _ = builder.WithVariable(parameter);
            }

            var bodyContext = builder.Build();
            DirectConstructorSettings.Copy(context, bodyContext);
            var compiled = HostCompilation.TryCompile(
                body,
                source,
                bodyContext,
                registry,
                references: function.Body.References
            );
            if (!compiled.Success)
            {
                throw new XPathException(compiled.Diagnostic);
            }

            compiled.Expression!.Compiled.Root.MarkTailCalls(function.CanDefer);
            function.Body.Expression = compiled.Expression;
        }
    }

    /// <summary>Lists the variables that a host declares by name and does not keep in a host slot of its own, in the order of their snapshot slots.</summary>
    /// <param name="context">The static context of the host.</param>
    /// <returns>The expanded names.</returns>
    public static XPathQName[] HostVariableNames(XPathStaticContext context)
    {
        var names = new List<XPathQName>();
        var declared = context.ToBuilder();
        foreach (var name in declared.Variables.Keys)
        {
            if (!declared.HostSlots.ContainsKey(name))
            {
                names.Add(name);
            }
        }

        return names.ToArray();
    }

    // An unprefixed name is in the default function namespace (XQuery 1.0, section 4.15); the namespace must be set and must not belong to the language.
    // Under XQuery 4.0 a function can be in no namespace: an unprefixed name is in no namespace while the default function namespace is the initial one,
    // and the namespace of a library module is the only one that its public functions can have, so only a private function of a module is in no namespace.
    private static XPathQName ExpandName(
        FunctionDeclaration function,
        XPathStaticContext context,
        string? targetNamespace,
        bool isPrivate
    )
    {
        var noNamespaceAllowed = context.Version >= XPathVersion.V40;
        string namespaceName;
        if (function.NamespaceUri is not null)
        {
            namespaceName = function.NamespaceUri;
        }
        else if (function.Prefix is null)
        {
            namespaceName =
                noNamespaceAllowed && context.HasInitialDefaultFunctionNamespace
                    ? string.Empty
                    : context.DefaultFunctionNamespace;
        }
        else if (!context.TryResolveNamespace(function.Prefix, out var bound) || bound is null)
        {
            throw XPathErrors.Exception(XPathErrorCodes.XPST0081, function.NameSpan.Offset, function.NameSpan.Length);
        }
        else
        {
            namespaceName = bound;
        }

        // XQuery 4.0 requires only the public names of a library module to be in its target namespace.
        if (
            targetNamespace is not null
            && !(noNamespaceAllowed && isPrivate)
            && !string.Equals(namespaceName, targetNamespace, StringComparison.Ordinal)
        )
        {
            throw XQueryErrors.CreateException(
                ModuleErrorCodes.OutsideTargetNamespace,
                $"The function '{function.LocalName}' is not in the target namespace '{targetNamespace}' of its library module.",
                function.NameSpan.Offset,
                function.NameSpan.Length
            );
        }

        if (namespaceName.Length == 0 && !noNamespaceAllowed)
        {
            throw XQueryErrors.CreateException(
                "XQST0060",
                $"The function '{function.LocalName}' is not in a namespace.",
                function.NameSpan.Offset,
                function.NameSpan.Length
            );
        }

        if (namespaceName is XmlNamespace or SchemaNamespace or SchemaInstanceNamespace or FunctionNamespace)
        {
            throw XQueryErrors.CreateException(
                "XQST0045",
                $"The function '{function.LocalName}' is in the namespace '{namespaceName}', which the language reserves.",
                function.NameSpan.Offset,
                function.NameSpan.Length
            );
        }

        return new XPathQName(namespaceName, function.LocalName);
    }

    // An unprefixed parameter name is in no namespace; the default element namespace does not apply (XQuery 1.0, section 3.1.2).
    private static XPathQName? TryExpand(QualifiedName name, XPathStaticContext context)
    {
        if (name.NamespaceUri is not null)
        {
            return new XPathQName(name.NamespaceUri, name.LocalName);
        }

        if (name.Prefix is null)
        {
            return new XPathQName(string.Empty, name.LocalName);
        }

        return context.TryResolveNamespace(name.Prefix, out var namespaceName) && namespaceName is not null
            ? new XPathQName(namespaceName, name.LocalName)
            : null;
    }
}
