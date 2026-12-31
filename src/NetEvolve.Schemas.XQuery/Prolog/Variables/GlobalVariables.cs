namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
using NetEvolve.Schemas.XQuery.Prolog.ContextItem;
using NetEvolve.Schemas.XQuery.Prolog.Functions;
using NetEvolve.Schemas.XQuery.Syntax;

/// <summary>
/// The global variables of a main module (XQuery 1.0, section 4.14), in declaration order. <see cref="Declare"/> expands the names and finds the
/// duplicates, and <see cref="Compile"/> compiles the initializing expressions, each against the variables declared before it.
/// </summary>
internal sealed class GlobalVariables
{
    /// <summary>
    /// The first host slot of a global variable. The slots of a host that hands its own variables to the compiler start at zero, so the two never meet, and
    /// a global variable that has no value in the slots of the host is computed by <see cref="GlobalVariableRun"/>.
    /// </summary>
    internal const int SlotBase = 0x4000_0000;

    private GlobalVariables(
        IReadOnlyList<GlobalVariable> variables,
        XPathStaticContext bodyContext,
        bool isForwardReferencing = false,
        bool isSelfReferencing = false
    )
    {
        Variables = variables;
        BodyContext = bodyContext;
        IsForwardReferencing = isForwardReferencing;
        IsSelfReferencing = isSelfReferencing;
    }

    /// <summary>
    /// Gets a value indicating whether the initializers see every variable of their module, the later ones too (XQuery 3.0, section 4.14). A cycle is then found when
    /// the run computes the variables, because a value of the host can break it, so it is the dynamic error XQDY0054; under XQuery 1.0 it is the static error XQST0054.
    /// </summary>
    public bool IsForwardReferencing { get; }

    /// <summary>
    /// Gets a value indicating whether a variable is in scope in its own initializer (XQuery 4.0): a function item created there reads the variable
    /// when it is called; a value that needs itself stays XQDY0054.
    /// </summary>
    public bool IsSelfReferencing { get; }

    /// <summary>Gets the variables in declaration order.</summary>
    public IReadOnlyList<GlobalVariable> Variables { get; }

    /// <summary>Gets the static context of the body: the static context of the module with every global variable declared.</summary>
    public XPathStaticContext BodyContext { get; }

    /// <summary>Gets a value indicating whether the module declares no variable.</summary>
    public bool IsEmpty => Variables.Count == 0;

    /// <summary>Expands the names of the variable declarations of a prolog.</summary>
    /// <param name="prolog">The declarations in source order.</param>
    /// <param name="context">The static context of the module with the namespaces of the prolog.</param>
    /// <param name="targetNamespace">The target namespace of a library module, <see langword="null"/> for a main module.</param>
    /// <returns>The variables in declaration order, empty when there is none.</returns>
    /// <exception cref="XPathException">
    /// A prefix is not bound (XPST0081), a variable of a library module is outside its target namespace (XQST0048), a name is declared twice (XQST0049), a module
    /// declares its context item twice (XQST0099), or a library module gives its context item a value (XQST0113).
    /// </exception>
    public static IReadOnlyList<GlobalVariable> Declare(
        IReadOnlyList<PrologDeclaration> prolog,
        XPathStaticContext context,
        string? targetNamespace = null
    )
    {
        List<GlobalVariable>? variables = null;
        var seen = new HashSet<XPathQName>();
        var hasContextItem = false;
        foreach (var declaration in prolog)
        {
            if (declaration is not VariableDeclaration variable)
            {
                continue;
            }

            if (variable is ContextItemDeclaration item)
            {
                CheckContextItem(item, targetNamespace, ref hasContextItem);
                AnnotationWalker.Check(item.Type, context);
                AnnotationWalker.Check(item.Initializer, context);
                (variables ??= []).Add(
                    new GlobalVariable(
                        item,
                        new XPathQName(
                            ContextItemDeclaration.ReservedNamespace + targetNamespace,
                            ContextItemDeclaration.LocalName
                        ),
                        variables.Count
                    )
                );
                continue;
            }

            var isPrivate = AnnotationRules.Check(variable.Annotations, context, AnnotationSite.Variable);
            AnnotationWalker.Check(variable.Type, context);
            AnnotationWalker.Check(variable.Initializer, context);
            var name = Expand(variable, context);
            // XQuery 4.0 requires only the public names of a library module to be in its target namespace.
            if (
                targetNamespace is not null
                && !(isPrivate && LanguageLevel.Of(context.Version) >= XQueryVersion.V40)
                && !string.Equals(name.NamespaceName, targetNamespace, StringComparison.Ordinal)
            )
            {
                throw XQueryErrors.CreateException(
                    ModuleErrorCodes.OutsideTargetNamespace,
                    $"The variable '{variable.Name.LocalName}' is not in the target namespace '{targetNamespace}' of its library module.",
                    variable.Name.Location.Offset,
                    variable.Name.Location.Length
                );
            }

            if (!seen.Add(name))
            {
                throw XQueryErrors.CreateException(
                    "XQST0049",
                    $"The variable '{variable.Name.LocalName}' is declared twice.",
                    variable.Location.Offset,
                    variable.Location.Length
                );
            }

            (variables ??= []).Add(new GlobalVariable(variable, name, variables.Count) { IsPrivate = isPrivate });
        }

        return variables ?? (IReadOnlyList<GlobalVariable>)[];
    }

    private static void CheckContextItem(ContextItemDeclaration item, string? targetNamespace, ref bool declared)
    {
        if (declared)
        {
            throw VariableErrors.Create(
                VariableErrors.DuplicateContextItem,
                "A module declares its context item only once.",
                item.Location.Offset,
                item.Location.Length
            );
        }

        declared = true;
        if (targetNamespace is not null && item.Initializer is not null)
        {
            throw VariableErrors.Create(
                VariableErrors.LibraryContextItemValue,
                "The context item declaration of a library module has no initial value.",
                item.Location.Offset,
                item.Location.Length
            );
        }
    }

    /// <summary>Compiles the initializing expressions and the declared types.</summary>
    /// <param name="variables">The variables that <see cref="Declare"/> returned.</param>
    /// <param name="source">The query text.</param>
    /// <param name="context">The static context of the module.</param>
    /// <param name="registry">The lowerings.</param>
    /// <param name="imported">The variables of the modules that this module imports, which every initializer and the body see.</param>
    /// <returns>The global variables with the static context of the body.</returns>
    /// <exception cref="XPathException">An initializing expression or a type does not compile (XPST0008, XQST0054, and the errors of the expression).</exception>
    public static GlobalVariables Compile(
        IReadOnlyList<GlobalVariable> variables,
        string source,
        XPathStaticContext context,
        LoweringRegistry registry,
        IReadOnlyList<GlobalVariable>? imported = null
    )
    {
        if (variables.Count == 0 && (imported is null || imported.Count == 0))
        {
            return new GlobalVariables(variables, context);
        }

        var builder = context.ToBuilder();
        var current = context;
        if (imported is not null && imported.Count > 0)
        {
            foreach (var variable in imported)
            {
                _ = builder.WithVariable(variable.Name, variable.Slot);
            }

            current = builder.Build();
            DirectConstructorSettings.Copy(context, current);
        }

        if (variables.Count == 0)
        {
            return new GlobalVariables(variables, current);
        }

        // Under XQuery 3.0 every variable of the module is in scope in every initializer, so the forward references are legal and the run finds the cycles.
        var forward = LanguageLevel.Of(context.Version) >= XQueryVersion.V30;
        var self = LanguageLevel.Of(context.Version) >= XQueryVersion.V40;
        if (forward)
        {
            foreach (var variable in variables)
            {
                _ = builder.WithVariable(variable.Name, variable.Slot);
            }

            current = builder.Build();
            DirectConstructorSettings.Copy(context, current);
        }

        foreach (var variable in variables)
        {
            var declaration = variable.Declaration;

            // A variable sees the variables declared before it, so the context of its initializer holds those and not itself.
            if (declaration.Type is { } type)
            {
                variable.Type = SequenceTypeMatcher.Create(type, current);

                // XQuery 4.0 coerces the context value to the type of the main module; the types of library modules only have to match. It coerces the value
                // of a declared variable as well, the way a let clause does, so a map is a record of a declared record type.
                if (
                    LanguageLevel.Of(context.Version) >= XQueryVersion.V40
                    && (
                        declaration is not ContextItemDeclaration
                        || variable.Name.NamespaceName == ContextItemDeclaration.ReservedNamespace
                    )
                )
                {
                    variable.Coercion = CoercionPlan.Create(type, current);
                }
            }

            if (declaration.Initializer is { } initializer)
            {
                var compiled = HostCompilation.TryCompile(
                    initializer,
                    source,
                    current,
                    registry,
                    references: variable.References
                );
                if (!compiled.Success)
                {
                    throw new XPathException(Classify(compiled.Diagnostic, variable, variables, context));
                }

                variable.Initializer = compiled.Expression;

                // Before XQuery 4.0 this is the one variable that the forward scope does not give to its own initializer.
                if (forward && !self && variable.References.Contains(variable.Slot))
                {
                    throw XPathErrors.Exception(
                        XPathErrorCodes.XPST0008,
                        declaration.Location.Offset,
                        declaration.Location.Length
                    );
                }
            }

            if (forward)
            {
                continue;
            }

            // The type is known to the matcher; the static context takes none, because the engine does no static typing of variables.
            _ = builder.WithVariable(variable.Name, variable.Slot);
            current = builder.Build();
            DirectConstructorSettings.Copy(context, current);
        }

        return new GlobalVariables(variables, current, forward, self);
    }

    /// <summary>
    /// Rejects a variable that depends on itself through the functions it calls (XQuery 1.0, section 4.14). It reads what the lowering of the
    /// initializers and of the function bodies recorded, so it follows the initializers and the bodies are compiled. XQuery 3.0 makes the cycle a
    /// dynamic error, so the later levels are not checked.
    /// </summary>
    /// <param name="variables">The variables of one module.</param>
    /// <param name="context">The static context of the module.</param>
    /// <exception cref="XPathException">A variable depends on itself (XQST0054).</exception>
    public static void CheckCycles(IReadOnlyList<GlobalVariable> variables, XPathStaticContext context)
    {
        if (context.Version != XPathVersion.V20 || variables.Count == 0)
        {
            return;
        }

        var bySlot = new Dictionary<int, GlobalVariable>(variables.Count);
        foreach (var variable in variables)
        {
            bySlot.Add(variable.Slot, variable);
        }

        // ponytail: one walk per variable, so quadratic in the declarations of a module; strongly connected components if that ever shows.
        var visited = new HashSet<object>();
        var pending = new Stack<object>();
        foreach (var variable in variables)
        {
            visited.Clear();
            pending.Clear();
            pending.Push(variable.Slot);
            while (pending.Count > 0)
            {
                var references = pending.Pop() switch
                {
                    int slot when bySlot.TryGetValue(slot, out var other) => other.References,
                    UserFunction function => function.Body.References,
                    _ => null,
                };
                if (references is null)
                {
                    continue;
                }

                foreach (var reference in references)
                {
                    if (reference is int slot && slot == variable.Slot)
                    {
                        throw XQueryErrors.CreateException(
                            "XQST0054",
                            $"The variable '{variable.Declaration.Name.LocalName}' depends on itself.",
                            variable.Declaration.Location.Offset,
                            variable.Declaration.Location.Length
                        );
                    }

                    if (visited.Add(reference))
                    {
                        pending.Push(reference);
                    }
                }
            }
        }
    }

    // A variable that is not in scope is XPST0008, the variable itself included (XQuery 1.0, section 4.14), unless the declaration it names depends on the
    // variable: that is a cycle (XQST0054).
    /// <summary>Joins the variables of the modules of a program: the run of an evaluation computes them all from one table.</summary>
    /// <param name="parts">The variables of each module in slot order, the main module first.</param>
    /// <param name="bodyContext">The static context of the body of the main module.</param>
    /// <returns>The variables of the whole program.</returns>
    public static GlobalVariables Combine(IReadOnlyList<GlobalVariables> parts, XPathStaticContext bodyContext)
    {
        var all = new List<GlobalVariable>();
        var forward = false;
        var self = false;
        foreach (var part in parts)
        {
            all.AddRange(part.Variables);
            forward |= part.IsForwardReferencing;
            self |= part.IsSelfReferencing;
        }

        return new GlobalVariables(all, bodyContext, forward, self);
    }

    private static XPathDiagnostic Classify(
        XPathDiagnostic diagnostic,
        GlobalVariable variable,
        IReadOnlyList<GlobalVariable> variables,
        XPathStaticContext context
    )
    {
        if (diagnostic.Code != "XPST0008")
        {
            return diagnostic;
        }

        var reference = FindReference(variable.Declaration.Initializer!, diagnostic.Offset);
        if (reference is null || TryExpand(reference, context) is not { } expanded)
        {
            return diagnostic;
        }

        foreach (var other in variables)
        {
            if (other.Index <= variable.Index || other.Name != expanded)
            {
                continue;
            }

            if (DependsOn(other, variable, variables, context, []))
            {
                return XQueryErrors.CreateDiagnostic(
                    "XQST0054",
                    $"The variable '{variable.Declaration.Name.LocalName}' depends on itself.",
                    diagnostic.Offset,
                    diagnostic.Length
                );
            }
        }

        return diagnostic;
    }

    // Whether the declaration of `from` reaches the declaration of `target` through references to variables; the walk ignores shadowing, which only
    // widens it, and it is asked only after a reference was found that is not in scope.
    private static bool DependsOn(
        GlobalVariable from,
        GlobalVariable target,
        IReadOnlyList<GlobalVariable> variables,
        XPathStaticContext context,
        HashSet<int> visited
    )
    {
        if (!visited.Add(from.Index) || from.Declaration.Initializer is not { } initializer)
        {
            return false;
        }

        var names = new List<QualifiedName>();
        Collect(initializer, names);
        foreach (var name in names)
        {
            if (TryExpand(name, context) is not { } expanded)
            {
                continue;
            }

            foreach (var other in variables)
            {
                if (other.Name != expanded)
                {
                    continue;
                }

                if (other.Index == target.Index || DependsOn(other, target, variables, context, visited))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static void Collect(SyntaxNode node, List<QualifiedName> names)
    {
        if (node is VariableReference reference)
        {
            names.Add(reference.Name);
        }

        foreach (var child in node.Children)
        {
            Collect(child, names);
        }
    }

    private static QualifiedName? FindReference(SyntaxNode node, int offset)
    {
        if (node is VariableReference reference && reference.Name.Location.Offset == offset)
        {
            return reference.Name;
        }

        foreach (var child in node.Children)
        {
            if (FindReference(child, offset) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static XPathQName Expand(VariableDeclaration declaration, XPathStaticContext context)
    {
        var name = declaration.Name;
        return TryExpand(name, context)
            ?? throw XPathErrors.Exception(XPathErrorCodes.XPST0081, name.Location.Offset, name.Location.Length);
    }

    // An unprefixed variable name is in no namespace; the default element namespace does not apply (XQuery 1.0, section 3.1.2).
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
