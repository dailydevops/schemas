namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation.HostSeams;

using System.Collections.Generic;
using System.Globalization;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Context;
using NetEvolve.Schemas.XPath.Syntax.Parser;
using NetEvolve.Schemas.XPath.Syntax.Tree;
using NetEvolve.Schemas.XPath.Tests.Unit.Syntax.Extension;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>What the host seam tests share: a registry extended with a test-only host node, and a compile and evaluate helper.</summary>
internal static class HostSeamFixture
{
    public static readonly SourceSpan Span = new(0, 1);

    /// <summary>The registry of the engine plus a lowering of <see cref="HostNode"/>, the way a host language package extends it.</summary>
    public static LoweringRegistry ExtendedRegistry(List<string>? lowered = null)
    {
        var registry = XPathEngine.CreateRegistry(XPathEngine.AllSlots);
        registry.Register<HostNode>(
            (node, context) =>
            {
                lowered?.Add("host");
                var children = new ExecutableNode[node.Children.Count];
                for (var i = 0; i < children.Length; i++)
                {
                    children[i] = context.Lower(node.Children[i]);
                }

                return new HostResultNode(children);
            }
        );
        return registry;
    }

    public static Expression Parse(string text)
    {
        var ok = XPathParser.TryParse(text, XPathVersion.V30, out var syntax, out var diagnostic);
        return ok ? syntax! : throw new System.InvalidOperationException(diagnostic.Code);
    }

    public static QualifiedName Name(string? prefix, string local) => new(Span, prefix, local);

    public static XPathCompileResult Compile(
        Expression syntax,
        XPathStaticContext? context = null,
        LoweringRegistry? registry = null
    ) =>
        HostCompilation.TryCompile(
            syntax,
            "host",
            context ?? XPathStaticContext.Default.ToBuilder().WithVersion(XPathVersion.V30).Build(),
            registry ?? ExtendedRegistry()
        );

    /// <summary>Evaluates a compiled expression to its items written as text.</summary>
    public static string Run(XPathCompileResult result)
    {
        using var context = new XPathEvaluationContext();
        var value = result.Expression!.Evaluate(context);
        var parts = new List<string>();
        for (var i = 0; i < value.Count; i++)
        {
            var item = value[i];
            parts.Add(
                item.TryGetString(out var text) ? text!
                : item.TryGetInteger(out var integer) ? integer.ToString(CultureInfo.InvariantCulture)
                : item.TryGetBoolean(out var boolean) ? (boolean ? "true" : "false")
                : item.ToString()!
            );
        }

        return string.Join(",", parts);
    }

    /// <summary>The executable node of a host node: evaluates its children and returns the value of the last one.</summary>
    internal sealed class HostResultNode(ExecutableNode[] children) : ExecutableNode
    {
        public ExecutableNode[] Children { get; } = children;

        public int Evaluations { get; private set; }

        public override XdmSequence Evaluate(XPathEvaluationContext context)
        {
            Evaluations++;
            var value = XdmSequence.Empty;
            foreach (var child in Children)
            {
                value = child.Evaluate(context);
            }

            return value;
        }
    }
}
