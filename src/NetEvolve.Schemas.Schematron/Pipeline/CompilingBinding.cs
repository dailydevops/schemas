namespace NetEvolve.Schemas.Schematron.Pipeline;

using System;
using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Bindings.Stx;
using NetEvolve.Schemas.Schematron.Bindings.Xslt1;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Syntax.Parser;

/// <summary>
/// The binding of a compiled schema as the build sees it: it forwards to the binding of the registry and records what the build
/// compiles (SCH-71, #340), so a test can show that every expression is compiled once at build and never in a validation, and the
/// build can read the element names of the expressions to intern them in the name table of the validation contexts.
/// </summary>
/// <remarks>
/// Not thread-safe: it is used by one build on one thread. After the build, a run only calls <see cref="BeginRun"/>, which keeps no state
/// here, so the compiled schema stays free of shared mutable state.
/// </remarks>
internal sealed class CompilingBinding : IQueryBinding, ICollationBinding
{
    // The names of the expressions are a hint to pre-intern; the cap keeps a hostile schema from filling the table.
    private const int MaxNames = 4096;

    private readonly IQueryBinding _inner;
    private readonly List<string> _texts;
    private readonly HashSet<string> _names;
    private readonly List<string> _orderedNames;

    internal CompilingBinding(IQueryBinding inner)
    {
        ArgumentNullException.ThrowIfNull(inner);

        _inner = inner;
        _texts = [];
        _names = new HashSet<string>(StringComparer.Ordinal);
        _orderedNames = [];
    }

    private CompilingBinding(IQueryBinding inner, CompilingBinding parent)
    {
        _inner = inner;
        _texts = parent._texts;
        _names = parent._names;
        _orderedNames = parent._orderedNames;
    }

    /// <summary>
    /// Wraps a binding derived from the one of the registry, for the functions a used package sees (DEF-13); the expressions it compiles
    /// are recorded with those of this binding.
    /// </summary>
    /// <param name="inner">The derived binding.</param>
    /// <returns>The binding that shares the records of this one.</returns>
    internal CompilingBinding Derive(IQueryBinding inner)
    {
        ArgumentNullException.ThrowIfNull(inner);

        return new CompilingBinding(inner, this);
    }

    public string Name => _inner.Name;

    public bool AllowsXsltInstructions => _inner.AllowsXsltInstructions;

    /// <summary>Gets a value indicating whether the binding runs with XPath 1.0 compatibility (the XSLT 1.0 bindings).</summary>
    internal bool IsXPath10Compatible => _inner is XPath10QueryBinding;

    /// <summary>Gets a value indicating whether the binding is <c>stx</c>: the instance is streamed, not read into a tree.</summary>
    internal bool IsStreaming => _inner is StxQueryBinding;

    /// <summary>Gets the text of every expression that was compiled, in the order of compilation.</summary>
    internal IReadOnlyList<string> Texts => _texts;

    /// <summary>Gets the names (local names and namespace URIs) that the expressions mention, in the order of first use.</summary>
    internal IReadOnlyList<string> Names => _orderedNames;

    public bool TryCompile(
        ReadOnlySpan<char> text,
        QueryExpressionKind kind,
        QueryStaticScope scope,
        out QueryExpression expression,
        out SchematronProblem problem
    )
    {
        Record(text, scope);
        return _inner.TryCompile(text, kind, scope, out expression, out problem);
    }

    /// <summary>Records an expression that is compiled by the build.</summary>
    /// <param name="text">The text of the expression.</param>
    /// <param name="scope">The scope that the expression compiles in.</param>
    internal void Record(ReadOnlySpan<char> text, QueryStaticScope scope)
    {
        _texts.Add(text.ToString());
        Collect(text, scope);
    }

    public XPathCollation? DefaultCollationOf(QueryStaticScope scope) => QueryCollations.DefaultOf(_inner, scope);

    public IQueryRun BeginRun(QueryResources resources, CancellationToken cancellationToken) =>
        _inner.BeginRun(resources, cancellationToken);

    // ponytail: a lexical scan, not the parse tree of the expression; it skips string literals and comments, but it also picks
    // up function and axis names, which only costs a few extra names in the table. Upgrade to the name tests of the compiled expression when the XPath package exposes them.
    private void Collect(ReadOnlySpan<char> text, QueryStaticScope scope)
    {
        var i = 0;
        while (i < text.Length)
        {
            var current = text[i];
            if (current is '\'' or '"')
            {
                i = SkipLiteral(text, i);
                continue;
            }

            if (current == '(' && i + 1 < text.Length && text[i + 1] == ':')
            {
                i = SkipComment(text, i);
                continue;
            }

            if (!IsStart(current))
            {
                i++;
                continue;
            }

            var start = i;
            while (i < text.Length && IsPart(text[i]))
            {
                i++;
            }

            var first = text.Slice(start, i - start);
            if (i + 1 < text.Length && text[i] == ':' && IsStart(text[i + 1]))
            {
                var localStart = ++i;
                while (i < text.Length && IsPart(text[i]))
                {
                    i++;
                }

                Add(text.Slice(localStart, i - localStart));
                foreach (var declaration in scope.Namespaces)
                {
                    if (first.SequenceEqual(declaration.Prefix.AsSpan()))
                    {
                        Add(declaration.NamespaceName);
                    }
                }

                continue;
            }

            Add(first);
        }
    }

    // Returns the index after the literal that opens at start; a doubled quote inside the literal continues it, and an
    // unterminated literal runs to the end of the text.
    private static int SkipLiteral(ReadOnlySpan<char> text, int start)
    {
        var quote = text[start];
        var i = start + 1;
        while (i < text.Length)
        {
            if (text[i] == quote)
            {
                if (i + 1 < text.Length && text[i + 1] == quote)
                {
                    i += 2;
                    continue;
                }

                return i + 1;
            }

            i++;
        }

        return text.Length;
    }

    // Returns the index after the (possibly nested) comment that opens at start; an unterminated comment runs to the end.
    private static int SkipComment(ReadOnlySpan<char> text, int start)
    {
        var depth = 1;
        var i = start + 2;
        while (i + 1 < text.Length)
        {
            if (text[i] == ':' && text[i + 1] == ')')
            {
                i += 2;
                if (--depth == 0)
                {
                    return i;
                }
            }
            else if (text[i] == '(' && text[i + 1] == ':')
            {
                depth++;
                i += 2;
            }
            else
            {
                i++;
            }
        }

        return text.Length;
    }

    private void Add(ReadOnlySpan<char> name)
    {
        if (name.IsEmpty || _orderedNames.Count >= MaxNames)
        {
            return;
        }

#if NET10_0_OR_GREATER
        // A name that is already known allocates nothing; the set uses StringComparer.Ordinal, which supports span lookups.
        if (_names.GetAlternateLookup<ReadOnlySpan<char>>().Contains(name))
        {
            return;
        }
#endif

        Add(name.ToString());
    }

    // For names that already are strings (the namespace names of the scope).
    private void Add(string name)
    {
        if (name.Length == 0 || _orderedNames.Count >= MaxNames)
        {
            return;
        }

        if (_names.Add(name))
        {
            _orderedNames.Add(name);
        }
    }

    private static bool IsStart(char c) => XmlNames.IsNCNameStart(c);

    private static bool IsPart(char c) => XmlNames.IsNCNameChar(c);
}
