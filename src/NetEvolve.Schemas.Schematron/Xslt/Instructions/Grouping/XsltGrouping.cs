namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Grouping;

using System;
using System.Collections.Generic;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Keys;
using NetEvolve.Schemas.XPath.Xdm.Nodes;
using NetEvolve.Schemas.XPath.Xdm.Values;

/// <summary>
/// How <c>xsl:for-each-group</c> assigns the items of the population to groups (XSLT 2.0 section 14.3): by the grouping keys of the
/// items, by the keys of adjacent items, or by a pattern that starts or ends a group. A grouping appends the groups to a list in the
/// order of first appearance.
/// </summary>
/// <remarks>
/// Limitation: grouping keys are compared as <c>xsl:key</c> values are (<see cref="XsltKeyValue"/>): the codepoint collation for strings,
/// the value of <c>eq</c> for numbers, booleans, dates and times, durations, and QNames with NaN equal to itself, and a string never
/// equals a number. Under the <c>xslt4</c> binding keys compare as <c>fn:atomic-equal</c> does (XSLT 4.0 draft): numbers by their exact
/// value, NaN equal to itself, and a date or time value with a time zone never equal to one without. A key of another type (NOTATION, binary, function item) is reported as not supported. Only the codepoint collation is available (DEF-43, #55).
/// </remarks>
internal abstract class XsltGrouping
{
    // The key text of NaN, which grouping treats as equal to itself; the texts of XsltKeyValue start with S, N, B, T, D, or Q.
    private const string NaNKey = "X";

    private readonly bool _atomicEqual;

    /// <summary>Initializes a new instance of the <see cref="XsltGrouping"/> class.</summary>
    /// <param name="location">The location of the instruction, for a problem.</param>
    /// <param name="atomicEqual"><see langword="true"/> under the <c>xslt4</c> binding: keys compare as <c>fn:atomic-equal</c> does.</param>
    protected XsltGrouping(DocumentLocation location, bool atomicEqual = false)
    {
        Location = location;
        _atomicEqual = atomicEqual;
    }

    /// <summary>Gets the location of the instruction, for a problem.</summary>
    protected DocumentLocation Location { get; }

    /// <summary>Gets the variable slots that the grouping reads.</summary>
    internal abstract ReadOnlySpan<int> ReferencedSlots { get; }

    /// <summary>Gets the end of the variable slots that the grouping binds itself, or 0 when it binds none.</summary>
    internal virtual int SlotEnd => 0;

    /// <summary>Appends the groups of the population in the order of first appearance.</summary>
    /// <param name="frame">The frame; it evaluates with its run and records the problem the grouping found.</param>
    /// <param name="items">The population; it answers <c>last()</c> for the key expressions.</param>
    /// <param name="groups">The list that receives the groups.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when an evaluation failed or the population breaks a rule of the instruction.</returns>
    /// <exception cref="OperationCanceledException">The token of the frame is canceled.</exception>
    internal abstract QueryStatus TryGroup(XsltFrame frame, ItemBuffer items, List<XsltGroup> groups);

    /// <summary>
    /// Gets a value indicating whether the grouping decides per item whether the item starts a group, from the item and the items
    /// before it, so that a population can be read item by item (<see cref="TryBegin"/>).
    /// </summary>
    internal virtual bool IsIncremental => false;

    /// <summary>Gets the number of key values that the cursor of this grouping has to hold for one item.</summary>
    /// <param name="frame">The frame.</param>
    internal virtual int KeyCapacity(XsltFrame frame) => 2;

    /// <summary>Decides whether an item starts a group.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="cursor">What the grouping remembers of the items before.</param>
    /// <param name="item">The item.</param>
    /// <param name="position">The position of the item in the population, one-based.</param>
    /// <param name="focus">The source of the size of the population, for the focus of the key.</param>
    /// <param name="group">The new group, with its key, when the item starts one; otherwise <see langword="null"/>.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when an evaluation failed or the item breaks a rule of the instruction.</returns>
    internal virtual QueryStatus TryBegin(
        XsltFrame frame,
        XsltGroupCursor cursor,
        in XdmItem item,
        int position,
        IFocusSizeSource? focus,
        out XsltGroup? group
    ) => throw new InvalidOperationException("The grouping is not incremental.");

    /// <summary>Records a problem of the grouping on the frame.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="code">The code.</param>
    /// <param name="message">The message.</param>
    /// <param name="constraint">The code of the XSLT rule, or <see langword="null"/>.</param>
    /// <returns><see cref="QueryStatus.Problem"/>.</returns>
    protected QueryStatus Fail(XsltFrame frame, DiagnosticCode code, string message, string? constraint = null) =>
        frame.Fail(new SchematronProblem(code, message, Location, constraint));

    /// <summary>
    /// Atomizes a key value, casts an untyped value to a string (XSLT 2.0 section 14.3), and turns it into the text under which keys are
    /// equal when they are equal by <c>eq</c>.
    /// </summary>
    /// <param name="frame">The frame, which receives the problem.</param>
    /// <param name="item">The value that the key expression gave.</param>
    /// <param name="atom">The atomic key.</param>
    /// <param name="text">The key text.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the type of the key is not supported.</returns>
    protected QueryStatus TryKey(XsltFrame frame, in XdmItem item, out XdmItem atom, out string text)
    {
        atom = item.TryGetNode(out var node) ? node.TypedValue() : item;
        if (atom.TryGetUntypedAtomic(out var untyped))
        {
            atom = XdmItem.FromString(untyped!);
        }

        var status = XsltKeyValue.TryGetKey(in atom, false, out text, _atomicEqual);
        if (status == XsltKeyValueStatus.Unsupported)
        {
            return Fail(
                frame,
                SchematronDiagnosticCodes.EvaluationFailed,
                "The type of a grouping key is not supported as a key value."
            );
        }

        if (status == XsltKeyValueStatus.NeverEqual)
        {
            text = NaNKey;
        }

        return QueryStatus.Ok;
    }

    /// <summary>
    /// Turns the keys of one item of a composite grouping (XSLT 3.0 section 14.3) into the text under which two key sequences are equal
    /// when they are equal item by item, and into the key sequence for <c>current-grouping-key()</c>. Every key text is prefixed with its
    /// length, so no two different sequences share a text.
    /// </summary>
    /// <param name="frame">The frame, which receives the problem.</param>
    /// <param name="keys">The values that the key expression gave.</param>
    /// <param name="key">The sequence of the atomic keys.</param>
    /// <param name="text">The text of the whole key.</param>
    /// <returns><see cref="QueryStatus.Problem"/> when the type of a key is not supported.</returns>
    protected QueryStatus TryCompositeKey(XsltFrame frame, ItemBuffer keys, out XdmSequence key, out string text)
    {
        var atoms = new XdmItem[keys.Count];
        var builder = new System.Text.StringBuilder();
        key = XdmSequence.Empty;
        text = string.Empty;
        for (var i = 0; i < atoms.Length; i++)
        {
            if (TryKey(frame, keys.Get(i), out atoms[i], out var part) == QueryStatus.Problem)
            {
                return QueryStatus.Problem;
            }

            _ = builder.Append(part.Length).Append(':').Append(part);
        }

        key = XdmSequence.Create(atoms);
        text = builder.ToString();
        return QueryStatus.Ok;
    }
}
