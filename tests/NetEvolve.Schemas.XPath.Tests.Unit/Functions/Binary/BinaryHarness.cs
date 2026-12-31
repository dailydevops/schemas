namespace NetEvolve.Schemas.XPath.Tests.Unit.Functions.Binary;

using System;
using System.Text;
using NetEvolve.Schemas.Xml.Datatypes.Binary;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Errors;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Tests.Unit.Evaluation.Arithmetic;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// Compiles and runs expressions through the production registry. The prefixes <c>bin</c>, <c>fn</c>, and <c>xs</c> are bound, so the
/// tests write the functions of the EXPath Binary Module the way the specification does.
/// </summary>
internal static class BinaryHarness
{
    internal const string Namespace = "http://expath.org/ns/binary";

    /// <summary>The text of the error code of a function of the module, as <see cref="XPathDiagnostic.Code"/> writes it.</summary>
    internal static string Err(string local) => "{" + Namespace + "}" + local;

    private static CompiledExpression Compile(string expression, XPathVersion version)
    {
        if (!XPathParser.TryParse(expression.AsSpan(), version, out var syntax, out var diagnostic))
        {
            throw new XPathException(diagnostic);
        }

        var statics = XPathStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("bin", Namespace)
            .WithNamespace("fn", "http://www.w3.org/2005/xpath-functions")
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithNamespace("map", "http://www.w3.org/2005/xpath-functions/map")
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
    internal static string Run(string expression, XPathVersion version = XPathVersion.V40, XPathLimits? limits = null)
    {
        var compiled = Compile(expression, version);
        using var context = new XPathEvaluationContext();
        if (limits is not null)
        {
            context.Limits = limits;
        }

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
                _ = builder
                    .Append(item.Kind == XdmItemKind.HexBinary ? "hex:" : "b64:")
                    .Append(binary.ToString(BinaryKind.HexBinary));
            }
            else
            {
                _ = builder.Append(ArithmeticFixture.Describe(item));
            }
        }

        return builder.ToString();
    }

    /// <summary>The code of the error that compiling or evaluating an expression raises, <c>none</c> when there is none.</summary>
    internal static string Code(string expression, XPathVersion version = XPathVersion.V40, XPathLimits? limits = null)
    {
        try
        {
            _ = Run(expression, version, limits);
            return "none";
        }
        catch (XPathException exception)
        {
            return exception.Diagnostic.Code;
        }
    }
}
