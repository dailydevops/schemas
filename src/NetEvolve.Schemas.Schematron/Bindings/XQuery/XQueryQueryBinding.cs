namespace NetEvolve.Schemas.Schematron.Bindings.XQuery;

using System;
using System.Threading;
using NetEvolve.Schemas.Schematron.Bindings.Registry;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Compilation;

/// <summary>
/// The binding of the names <c>xquery</c> (XQuery 1.0; design #2292, decision D9), <c>xquery3</c> (XQuery 3.0, #3251),
/// <c>xquery31</c> (XQuery 3.1, #3252), and <c>xquery4</c> (XQuery 4.0, #3327). Every expression of the schema (<c>test</c>,
/// <see langword="select"/>, <c>path</c>, <c>subject</c>, the <see langword="value"/> of a <see langword="let"/>, and the dynamic attributes) is the body of an XQuery
/// main module without a prolog. The <c>ns</c> declarations of the schema are the namespaces of the static context, and the
/// <see langword="let"/> variables are external variables of it, bound by slot as the XPath bindings bind them.
/// </summary>
/// <remarks>
/// <para>
/// <c>xquery4</c> is a draft: XQuery 4.0 is not a W3C Recommendation, and the binding follows the draft of the W3C QT4 Community
/// Group at <c>qt4cg/qtspecs</c> commit <c>f0c99407</c>. Its behavior can change when the specification does.
/// </para>
/// <para>
/// The static context and the run are those of <see cref="XPathQueryBinding"/>; only the compilation differs: the text goes through
/// the XQuery compiler, so FLWOR expressions and node constructors compile. A version declaration, a prolog declaration, and an
/// <c>import module</c> are static errors (decision D9, option A); functions in rules are a later extension.
/// </para>
/// <para>
/// Limitation: a problem is located by the base URI of the scope and by the line and column within the expression text, as for the
/// XPath bindings. The host functions of a caller are not registered under this binding.
/// </para>
/// </remarks>
internal sealed class XQueryQueryBinding : IQueryBinding, ICollationBinding
{
    private const string PrologNotAllowed =
        "A prolog, a version declaration, and an import module are not allowed in an expression of the xquery binding; "
        + "an expression is the body of a main module.";

    private static readonly XPathErrorCode SyntaxError = new("XPST0003");
    private static readonly XPathErrorCode UndeclaredVariable = new("XPST0008");

    private readonly XPathQueryBinding _inner;
    private readonly XQueryVersion _level;

    /// <summary>Initializes a new instance of the <see cref="XQueryQueryBinding"/> class for XQuery 1.0 under the name <c>xquery</c>.</summary>
    public XQueryQueryBinding()
        : this("xquery", XQueryVersion.V10) { }

    /// <summary>Initializes a new instance of the <see cref="XQueryQueryBinding"/> class.</summary>
    /// <param name="name">The canonical lower-case name.</param>
    /// <param name="level">The language level of every expression.</param>
    public XQueryQueryBinding(string name, XQueryVersion level)
    {
        ArgumentNullException.ThrowIfNull(name);

        _level = level;
        _inner = new XPathQueryBinding(
            name,
            allowsXsltInstructions: false,
            version: level == XQueryVersion.V10 ? null : level.ToXPath()
        );
    }

    public string Name => _inner.Name;

    public bool AllowsXsltInstructions => false;

    /// <inheritdoc />
    public XPathCollation? DefaultCollationOf(QueryStaticScope scope) => _inner.DefaultCollationOf(scope);

    public bool TryCompile(
        string text,
        QueryExpressionKind kind,
        QueryStaticScope scope,
        out QueryExpression expression,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(scope);

        var statics = _inner.StaticContextOf(scope, out _);

        // As for the XPath bindings: the four atomic types keep their dedicated check, any other sequence type is bound here.
        SequenceTypeCheck? typeCheck = null;
        if (
            scope.DeclaredType is { } declared
            && !SequenceTypeCheck.IsCanonicalAtomic(declared)
            && !SequenceTypeCheck.TryCreate(declared, statics, out typeCheck, out var typeDiagnostic)
        )
        {
            expression = null!;
            problem = StaticProblem(declared, scope, false, typeDiagnostic);
            return false;
        }

        var result = XQueryCompiler.TryCompile(text, statics, version: _level);
        if (!result.Success)
        {
            expression = null!;
            problem = StaticProblem(text, scope, result.Diagnostic.QName == UndeclaredVariable, result.Diagnostic);
            return false;
        }

        var program = result.Program!;
        if (program.Module.VersionDeclaration is not null || program.Module.Prolog.Count > 0)
        {
            expression = null!;
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.ExpressionInvalid,
                PrologNotAllowed,
                new DocumentLocation(scope.BaseUri, 1, 1),
                SyntaxError.LocalName
            );
            return false;
        }

        SlotReferences.Collect(program.Module.Body, scope, out var slots, out var names);
        expression = new XPathQueryExpression(
            program,
            new DocumentLocation(scope.BaseUri, 0, 0),
            slots,
            names,
            scope.DeclaredType,
            typeCheck
        );
        problem = default;
        return true;
    }

    public IQueryRun BeginRun(QueryResources resources, CancellationToken cancellationToken) =>
        _inner.BeginRun(resources, cancellationToken);

    private static SchematronProblem StaticProblem(
        string source,
        QueryStaticScope scope,
        bool undeclaredVariable,
        in XPathDiagnostic diagnostic
    )
    {
        var line = 1;
        var column = 1;
        for (var i = 0; i < diagnostic.Offset && i < source.Length; i++)
        {
            if (source[i] == '\n')
            {
                line++;
                column = 1;
            }
            else
            {
                column++;
            }
        }

        return new SchematronProblem(
            undeclaredVariable
                ? SchematronDiagnosticCodes.VariableUndefined
                : SchematronDiagnosticCodes.ExpressionInvalid,
            diagnostic.Message,
            new DocumentLocation(scope.BaseUri, line, column),
            diagnostic.QName.LocalName
        );
    }
}
