namespace NetEvolve.Schemas.XQuery.Registration;

using System;
using NetEvolve.Schemas.XPath.Compilation;

/// <summary>
/// The registration points of the engine, one registry per extension kind. A feature stages its registration from a module initializer in
/// its own file, the pattern of the function groups of the XPath package, so a later work package adds a file and no line in a shared one.
/// </summary>
internal static class XQueryExtensions
{
    /// <summary>Gets the parsers of prolog declarations.</summary>
    public static StagedRegistry<IPrologDeclarationParser> PrologDeclarationParsers { get; } = new();

    /// <summary>Gets the handlers of keyword-led <c>ExprSingle</c> constructs, such as FLWOR.</summary>
    public static StagedRegistry<IExprSingleHandler> ExprSingleHandlers { get; } = new();

    /// <summary>Gets the parsers of the clauses of a FLWOR expression.</summary>
    public static StagedRegistry<IFlworClauseParser> FlworClauseParsers { get; } = new();

    /// <summary>Gets the handlers of primary expressions, such as constructors and string literals.</summary>
    public static StagedRegistry<IPrimaryExpressionHandler> PrimaryExpressionHandlers { get; } = new();

    /// <summary>Gets the lowerings; each item registers the lowerings of its node kinds on the registry that the compile entry builds.</summary>
    public static StagedRegistry<Action<LoweringRegistry>> Lowerings { get; } = new();
}
