namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Files;

using System;
using System.IO;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Compiles and runs expressions through the production registry with the prefixes for the file, binary, function, and schema namespaces bound.
/// The file access policy of the evaluation context is the argument of the call; <see langword="null"/> is the default of a host.
/// </summary>
internal static class FileHarness
{
    internal const string Namespace = "http://expath.org/ns/file";

    /// <summary>The text of the error code of a function of the module, as <see cref="XPathDiagnostic.Code"/> writes it.</summary>
    internal static string Err(string local) => "{" + Namespace + "}" + local;

    internal static string Denied { get; } = Err("access-denied");

    private static CompiledExpression Compile(string expression, XPathVersion version = XPathVersion.V40)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var diagnostic))
        {
            throw new XPathException(diagnostic);
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("file", Namespace)
            .WithNamespace("bin", "http://expath.org/ns/binary")
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .Build();
        _ = ExpressionCompiler.TryCompile(
            syntax!,
            expression,
            statics,
            XPathEngine.CreateRegistry(XPathEngine.AllSlots),
            out var compiled,
            out diagnostic
        );
        return compiled ?? throw new XPathException(diagnostic);
    }

    /// <summary>Evaluates an expression; every item is described, a binary item as the kind and its octets in hexadecimal.</summary>
    internal static string Run(string expression, XPathFileAccess? access)
    {
        using var context = new XPathEvaluationContext { FileAccess = access };
        return Run(expression, context);
    }

    /// <summary>Evaluates an expression in a context of the caller, so the budgets of several evaluations add up.</summary>
    internal static string Run(string expression, XPathEvaluationContext context)
    {
        var compiled = Compile(expression);

        var result = compiled.Evaluate(context);
        if (result.IsEmpty)
        {
            return "()";
        }

        var builder = new StringBuilder();
        for (var i = 0; i < result.Count; i++)
        {
            _ = builder.Append(i == 0 ? string.Empty : ", ");
            var item = result[i];
            if (item.TryGetBinary(out var binary))
            {
                _ = builder.Append("b64:").Append(binary.ToString(BinaryKind.HexBinary));
            }
            else
            {
                _ = builder.Append(ArithmeticFixture.Describe(item));
            }
        }

        return builder.ToString();
    }

    /// <summary>The code of the error that compiling or evaluating an expression raises, <c>none</c> when there is none.</summary>
    internal static string Code(string expression, XPathFileAccess? access)
    {
        try
        {
            _ = Run(expression, access);
            return "none";
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }
    }

    /// <summary>The code of the error of an evaluation in a context of the caller, <c>none</c> when there is none.</summary>
    internal static string Code(string expression, XPathEvaluationContext context)
    {
        try
        {
            _ = Run(expression, context);
            return "none";
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }
    }

    /// <summary>The code of the error of compiling or evaluating an expression under another language version, <c>none</c> when there is none.</summary>
    internal static string CodeAt(string expression, XPathFileAccess? access, XPathVersion version)
    {
        try
        {
            using var context = new XPathEvaluationContext { FileAccess = access };
            _ = Compile(expression, version).Evaluate(context);
            return "none";
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }
    }

    /// <summary>The message of the error that an expression raises.</summary>
    internal static string Message(string expression, XPathFileAccess? access)
    {
        try
        {
            _ = Run(expression, access);
            return string.Empty;
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Message;
        }
    }

    /// <summary>An XPath string literal of a path.</summary>
    internal static string Lit(string value) => "'" + value.Replace("'", "''", StringComparison.Ordinal) + "'";
}
