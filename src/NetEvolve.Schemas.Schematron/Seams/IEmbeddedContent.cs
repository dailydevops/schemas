namespace NetEvolve.Schemas.Schematron.Seams;

using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Model;

/// <summary>
/// The places where Schematron embeds content that the XSLT construction builds (SCH-84, #289): the element content of a
/// <see langword="let"/>, which becomes a temporary tree bound to the slot of the variable, and the content of a <c>property</c> that holds
/// <c>xsl:copy-of</c>, which becomes a snapshot that the report writer puts into the finding. The stages that need it (the slot binder
/// and the message builder) know only this seam, so they stay free of the XSLT folders.
/// </summary>
internal interface IEmbeddedContent
{
    /// <summary>Builds the value of a <see langword="let"/> with element content and binds it to its slot.</summary>
    /// <param name="run">The run that holds the value.</param>
    /// <param name="slot">The slot of the variable.</param>
    /// <param name="declaredType">The canonical <see langword="as"/> type, or <see langword="null"/> for a temporary tree.</param>
    /// <param name="content">The element content of the <see langword="let"/>, as the parser kept it.</param>
    /// <param name="problem">The problem when the result is <see cref="QueryStatus.Problem"/>.</param>
    /// <param name="baseUri">The base URI that an <c>xml:base</c> sets for the <see langword="let"/>, <see langword="null"/> for none (#1499).</param>
    /// <param name="typeSource">For a declared type beyond the four atomic ones (#392): an expression compiled with that type, <see langword="null"/> otherwise.</param>
    /// <returns><see cref="QueryStatus.Ok"/> when the slot is bound.</returns>
    QueryStatus TryBindLetContent(
        IQueryRun run,
        int slot,
        string? declaredType,
        IReadOnlyList<SchematronNode> content,
        out SchematronProblem problem,
        string? baseUri = null,
        QueryExpression? typeSource = null
    );

    /// <summary>
    /// Evaluates the sequence constructor of a global <c>xsl:variable</c> or <c>xsl:param</c> and binds the value to its slot (#1160).
    /// The slots that the body reads are bound first, through <paramref name="binder"/>.
    /// </summary>
    /// <param name="run">The run that holds the value.</param>
    /// <param name="binder">The binder of the run, for the slots that the body reads.</param>
    /// <param name="slot">The slot of the global.</param>
    /// <param name="problem">The problem when the result is <see cref="QueryStatus.Problem"/>.</param>
    /// <returns><see cref="QueryStatus.Ok"/> when the slot is bound.</returns>
    QueryStatus TryBindGlobalContent(IQueryRun run, ISlotBinder binder, int slot, out SchematronProblem problem);

    /// <summary>
    /// Runs the compiled XSLT content of a part of a property with the focus of the rule context node, into the sink that builds the text
    /// and the content of the property (#855). The slots that the content reads are bound first, through <paramref name="binder"/>.
    /// </summary>
    /// <param name="run">The run that evaluates the expressions.</param>
    /// <param name="binder">The binder of the run, for the slots that the content reads.</param>
    /// <param name="content">The compiled content, as <see cref="IPropertyContentCompiler"/> returned it.</param>
    /// <param name="focus">The focus of the rule context node.</param>
    /// <param name="sink">Receives the items and the text of the content.</param>
    /// <param name="problem">The problem when the result is <see cref="QueryStatus.Problem"/>.</param>
    /// <returns><see cref="QueryStatus.Ok"/> when the content ran.</returns>
    QueryStatus TryRunPropertyContent(
        IQueryRun run,
        ISlotBinder binder,
        IPropertyContent content,
        in QueryFocus focus,
        ISequenceSink sink,
        out SchematronProblem problem
    );

    /// <summary>Begins the content of one referenced property.</summary>
    /// <returns>The builder, which receives the items and the text of the property in order.</returns>
    IFindingContentBuilder BeginFindingContent();
}
