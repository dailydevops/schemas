namespace NetEvolve.Schemas.Schematron.Xslt.Embedding;

using System.Collections.Generic;
using System.Threading;
using NetEvolve.Schemas.Schematron.Model;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Construction;
using NetEvolve.Schemas.Schematron.Xslt.Functions;
using NetEvolve.Schemas.Schematron.Xslt.Globals;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.Xml.Text.NameTable;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// The embedding of XSLT construction into Schematron elements (SCH-84, #289): the element content of a <see langword="let"/> is built
/// into a temporary tree and bound to the slot of the variable, and the content of a <c>property</c> with <c>xsl:copy-of</c> is built into
/// a snapshot for the report writer. One instance serves one run; every temporary tree of the run uses its one name table, which is
/// the run-owned, caller-supplied table of design #150 EP-8 and is never frozen by the library.
/// </summary>
/// <remarks>
/// <para>
/// The content of a <see langword="let"/> is data, not a stylesheet: elements of the XSLT namespace are copied as elements and never run,
/// so <c>xsl:message terminate="yes"</c> in a <see langword="let"/> terminates nothing. White space alone between nodes is
/// stripped, as in a stylesheet (XSLT 2.0 section 4.3).
/// </para>
/// <para>
/// Limitations: the parser keeps the namespace of an element and not its prefix or the namespace declarations of its source, so a
/// copied element declares its namespace as the default namespace and a namespaced attribute gets a generated prefix; names and
/// values are what a path addresses. The slot is held by the run through <see cref="IXsltFunctionRun"/>, the value hooks that
/// stylesheet functions use; a run without them cannot bind a tree.
/// </para>
/// </remarks>
internal sealed class EmbeddedContent : IEmbeddedContent
{
    private const int MaxDistinctNames = 4096;

    private readonly XmlNameTable _names;

    /// <summary>Initializes a new instance of the <see cref="EmbeddedContent"/> class over a new name table.</summary>
    internal EmbeddedContent()
        : this(new SpanInterningNameTable(MaxDistinctNames)) { }

    /// <summary>Initializes a new instance of the <see cref="EmbeddedContent"/> class.</summary>
    /// <param name="names">The name table of every temporary tree of the run; the library never freezes it.</param>
    internal EmbeddedContent(XmlNameTable names)
    {
        ArgumentNullException.ThrowIfNull(names);

        _names = names;
    }

    /// <inheritdoc />
    public QueryStatus TryBindLetContent(
        IQueryRun run,
        int slot,
        string? declaredType,
        IReadOnlyList<SchematronNode> content,
        out SchematronProblem problem,
        string? baseUri = null,
        QueryExpression? typeSource = null
    )
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(content);

        if (run is not IXsltFunctionRun values)
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.XsltUnsupported,
                "The run cannot hold a temporary tree as the value of a variable.",
                default
            );
            return QueryStatus.Problem;
        }

        if (!LetContentTree.TryBuild(_names, content, out var document, out problem, baseUri))
        {
            return QueryStatus.Problem;
        }

        return declaredType is null ? Bind(values, slot, document, out problem)
            : typeSource is not null ? TryBindConverted(run, slot, typeSource, document, out problem)
            : TryBindTyped(run, slot, declaredType, document, out problem);
    }

    // Without a type the value is the sequence of the child nodes of the content, not a document node (maintainer decision of #877).
    private static QueryStatus Bind(IXsltFunctionRun values, int slot, XdmItem document, out SchematronProblem problem)
    {
        _ = document.TryGetNode(out var root);
        values.SetValue(slot, XdmSequence.Create(ChildNodes(root)));
        problem = default;
        return QueryStatus.Ok;
    }

    private static XdmItem[] ChildNodes(XPathNode root)
    {
        var children = new List<XdmItem>();
        for (var child = root.Node.FirstChild; !child.IsEmpty; child = child.NextSibling)
        {
            children.Add(XdmItem.FromNode(new XPathNode(child)));
        }

        return children.ToArray();
    }

    // A type beyond the four atomic ones (#392): the value is the sequence of the children of the built document, and the function
    // conversion rules of the type apply (atomization for an atomic type, a kind test matches the nodes as they are).
    private static QueryStatus TryBindConverted(
        IQueryRun run,
        int slot,
        QueryExpression typeSource,
        XdmItem document,
        out SchematronProblem problem
    )
    {
        if (run is not IParameterRun typed || !document.TryGetNode(out var root))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.XsltUnsupported,
                "The run cannot convert the content of a variable to a declared type.",
                default
            );
            return QueryStatus.Problem;
        }

        var sequence = XdmSequence.Create(ChildNodes(root));
        if (typed.TryBindConverted(slot, in sequence, typeSource, "XPTY0004", default) == QueryStatus.Ok)
        {
            problem = default;
            return QueryStatus.Ok;
        }

        problem = typed.GetProblem();
        return QueryStatus.Problem;
    }

    // With an as type the value is the item sequence of the content (XSLT 2.0 section 9.3): the children of the built document, with
    // adjacent text already one node. The types of the scopes are atomic, so a single element or text node converts through its
    // string value (atomization gives untyped atomic) and any other count is a cardinality error.
    private static QueryStatus TryBindTyped(
        IQueryRun run,
        int slot,
        string declaredType,
        XdmItem document,
        out SchematronProblem problem
    )
    {
        if (run is not IParameterRun typed || !document.TryGetNode(out var root))
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.XsltUnsupported,
                "The run cannot convert the content of a variable to a declared type.",
                default
            );
            return QueryStatus.Problem;
        }

        var child = root.Node.FirstChild;
        if (
            !child.IsEmpty
            && child.NextSibling.IsEmpty
            && typed.TryBindParameter(slot, child.StringValue, declaredType, default) == QueryStatus.Ok
        )
        {
            problem = default;
            return QueryStatus.Ok;
        }

        problem = new SchematronProblem(
            SchematronDiagnosticCodes.LetType,
            $"The content of the variable is not a single item that converts to the declared type '{declaredType}'.",
            default,
            "XPTY0004"
        );
        return QueryStatus.Problem;
    }

    /// <summary>Gets or sets the compiled sequence constructors of the globals, by slot (#1160); <see langword="null"/> when there are none.</summary>
    internal IReadOnlyDictionary<int, XsltGlobalContent>? GlobalContents { get; set; }

    /// <summary>Gets or sets the token that the body of a global checks; the default is not cancelable.</summary>
    internal CancellationToken CancellationToken { get; set; }

    /// <summary>Gets or sets the sink of <c>xsl:message</c> of the property content and the globals; <see langword="null"/> drops the messages.</summary>
    internal IXsltMessageSink? Messages { get; set; }

    /// <summary>Gets or sets the channel of <c>xsl:result-document</c> of the property content, or <see langword="null"/> without a writer.</summary>
    internal IXsltResultDocuments? ResultDocuments { get; set; }

    /// <inheritdoc />
    public QueryStatus TryBindGlobalContent(IQueryRun run, ISlotBinder binder, int slot, out SchematronProblem problem)
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(binder);

        if (
            run is not IXsltFunctionRun values
            || GlobalContents is null
            || !GlobalContents.TryGetValue(slot, out var content)
        )
        {
            problem = new SchematronProblem(
                SchematronDiagnosticCodes.XsltUnsupported,
                "The run cannot build the value of a variable with a sequence constructor.",
                default
            );
            return QueryStatus.Problem;
        }

        // The slots the body reads are bound first, from inside the evaluation of this slot, so that a read of the slot itself is a cycle.
        var frame = new XsltFrame(run, CancellationToken) { Focus = XsltFunctionFocus.None, Messages = Messages };
        if (binder.EnsureBound(content.SchemaSlots) == QueryStatus.Problem)
        {
            problem = run.GetProblem();
            return QueryStatus.Problem;
        }

        // Like the body of a function, the body has no focus (XSLT 2.0 section 10.3 for the function, section 9.5 leaves the global its own).
        values.EnterFunction();
        try
        {
            if (content.Executable.TryExecute(frame, new ItemSequenceSink(_names)) == QueryStatus.Problem)
            {
                problem = frame.TakeProblem();
                return QueryStatus.Problem;
            }
        }
        finally
        {
            values.ExitFunction();
        }

        problem = default;
        return QueryStatus.Ok;
    }

    /// <inheritdoc />
    public QueryStatus TryRunPropertyContent(
        IQueryRun run,
        ISlotBinder binder,
        IPropertyContent content,
        in QueryFocus focus,
        ISequenceSink sink,
        out SchematronProblem problem
    )
    {
        ArgumentNullException.ThrowIfNull(run);
        ArgumentNullException.ThrowIfNull(binder);
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(sink);

        // The slots of the rule that the instruction reads are bound first; the instruction runs with the focus of the rule context node.
        var compiled = (XsltPropertyContent)content;
        var frame = new XsltFrame(run, CancellationToken)
        {
            Focus = focus,
            Messages = Messages,
            ResultDocuments = ResultDocuments,
        };
        if (binder.EnsureBound(compiled.ReferencedSlots) == QueryStatus.Problem)
        {
            problem = run.GetProblem();
            return QueryStatus.Problem;
        }

        if (compiled.Executable.TryExecute(frame, sink) == QueryStatus.Problem)
        {
            problem = frame.TakeProblem();
            return QueryStatus.Problem;
        }

        problem = default;
        return QueryStatus.Ok;
    }

    /// <inheritdoc />
    public IFindingContentBuilder BeginFindingContent() => new FindingContentBuilder(_names);
}
