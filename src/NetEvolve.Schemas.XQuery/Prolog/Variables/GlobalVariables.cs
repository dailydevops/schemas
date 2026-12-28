namespace NetEvolve.Schemas.XQuery.Prolog.Variables;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XQuery.Construction.Direct;
using NetEvolve.Schemas.XQuery.Errors;
using NetEvolve.Schemas.XQuery.Modules;
using NetEvolve.Schemas.XQuery.Prolog.Annotations;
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

    private GlobalVariables(IReadOnlyList<GlobalVariable> variables, XPathStaticContext bodyContext)
    {
        Variables = variables;
        BodyContext = bodyContext;
    }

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
    /// A prefix is not bound (XPST0081), a variable of a library module is outside its target namespace (XQST0048), or a name is declared twice (XQST0049).
    /// </exception>
    public static IReadOnlyList<GlobalVariable> Declare(
        IReadOnlyList<PrologDeclaration> prolog,
        XPathStaticContext context,
        string? targetNamespace = null
    )
    {
        List<GlobalVariable>? variables = null;
        var seen = new HashSet<XPathQName>();
        foreach (var declaration in prolog)
        {
            if (declaration is not VariableDeclaration variable)
            {
                continue;
            }

            var isPrivate = AnnotationRules.Check(variable.Annotations, context, AnnotationSite.Variable);
            AnnotationWalker.Check(variable.Type, context);
            AnnotationWalker.Check(variable.Initializer, context);
            var name = Expand(variable, context);
            if (
                targetNamespace is not null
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

        foreach (var variable in variables)
        {
            var declaration = variable.Declaration;

            // A variable sees the variables declared before it, so the context of its initializer holds those and not itself.
            if (declaration.Type is { } type)
            {
                variable.Type = SequenceTypeMatcher.Create(type, current);
            }

            if (declaration.Initializer is { } initializer)
            {
                var compiled = HostCompilation.TryCompile(initializer, source, current, registry);
                if (!compiled.Success)
                {
                    throw new XPathException(Classify(compiled.Diagnostic, variable, variables, context));
                }

                variable.Initializer = compiled.Expression;
            }

            // The type is known to the matcher; the static context takes none, because the engine does no static typing of variables.
            _ = builder.WithVariable(variable.Name, variable.Slot);
            current = builder.Build();
            DirectConstructorSettings.Copy(context, current);
        }

        return new GlobalVariables(variables, current);
    }

    // A variable that is not in scope is XPST0008, unless the declaration it names is the variable itself or depends on it: that is a cycle (XQST0054).
    /// <summary>Joins the variables of the modules of a program: the run of an evaluation computes them all from one table.</summary>
    /// <param name="parts">The variables of each module in slot order, the main module first.</param>
    /// <param name="bodyContext">The static context of the body of the main module.</param>
    /// <returns>The variables of the whole program.</returns>
    public static GlobalVariables Combine(IReadOnlyList<GlobalVariables> parts, XPathStaticContext bodyContext)
    {
        var all = new List<GlobalVariable>();
        foreach (var part in parts)
        {
            all.AddRange(part.Variables);
        }

        return new GlobalVariables(all, bodyContext);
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
            if (other.Index < variable.Index || other.Name != expanded)
            {
                continue;
            }

            if (other.Index == variable.Index || DependsOn(other, variable, variables, context, []))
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
