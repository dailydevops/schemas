namespace NetEvolve.Schemas.XQuery.Prolog.Setters;

using System.Collections.Generic;
using NetEvolve.Schemas.XQuery.Construction.Core;
using NetEvolve.Schemas.XQuery.Prolog.DecimalFormat;

/// <summary>
/// The components of the static context that a prolog sets and that the XPath static context has no place for (XQuery 1.0, section 4): the
/// language defaults when the prolog does not declare them. The namespaces, the base URI, and the default collation live in the XPath static
/// context of the module. Later work packages read these values: the constructors read boundary-space, construction, and copy-namespaces.
/// </summary>
internal sealed class PrologSettings
{
    /// <summary>Initializes a new instance of the <see cref="PrologSettings"/> class.</summary>
    /// <param name="boundarySpace">The boundary-space policy.</param>
    /// <param name="construction">The construction mode.</param>
    /// <param name="ordering">The ordering mode.</param>
    /// <param name="emptyOrder">The default for an empty ordering key.</param>
    /// <param name="copyNamespaces">The copy-namespaces mode.</param>
    /// <param name="options">The declared options that have a namespace.</param>
    /// <param name="warnings">The diagnostics of the declarations that have no effect.</param>
    /// <param name="decimalFormats">The decimal formats of the module, <see langword="null"/> when it declares none.</param>
    public PrologSettings(
        BoundarySpaceMode boundarySpace,
        ConstructionMode construction,
        OrderingMode ordering,
        EmptyOrderMode emptyOrder,
        XQueryConstructionOptions copyNamespaces,
        IReadOnlyList<XQueryOption> options,
        IReadOnlyList<PrologWarning> warnings,
        DecimalFormatTable? decimalFormats = null
    )
    {
        BoundarySpace = boundarySpace;
        Construction = construction;
        Ordering = ordering;
        EmptyOrder = emptyOrder;
        CopyNamespaces = copyNamespaces;
        Options = options;
        Warnings = warnings;
        DecimalFormats = decimalFormats;
    }

    /// <summary>Gets the settings of a prolog without declarations: <c>strip</c>, <c>strip</c>, <c>ordered</c>, <c>empty least</c>, <c>preserve, inherit</c>.</summary>
    public static PrologSettings Default { get; } =
        new(
            BoundarySpaceMode.Strip,
            ConstructionMode.Strip,
            OrderingMode.Ordered,
            EmptyOrderMode.Least,
            XQueryConstructionOptions.Default,
            [],
            []
        );

    /// <summary>Gets the boundary-space policy.</summary>
    public BoundarySpaceMode BoundarySpace { get; }

    /// <summary>Gets the construction mode.</summary>
    public ConstructionMode Construction { get; }

    /// <summary>Gets the ordering mode.</summary>
    public OrderingMode Ordering { get; }

    /// <summary>Gets the default for an empty ordering key.</summary>
    public EmptyOrderMode EmptyOrder { get; }

    /// <summary>Gets the copy-namespaces mode: preserve or no-preserve, inherit or no-inherit.</summary>
    public XQueryConstructionOptions CopyNamespaces { get; }

    /// <summary>Gets the declared options in source order. The engine has no option with an effect on the static context; the options are kept for the host.</summary>
    public IReadOnlyList<XQueryOption> Options { get; }

    /// <summary>Gets the decimal formats of the module, <see langword="null"/> when it declares none; <c>fn:format-number</c> reads them during an evaluation.</summary>
    public DecimalFormatTable? DecimalFormats { get; }

    /// <summary>Gets the diagnostics of the declarations that have no effect, such as an <c>output:*</c> option (the engine does not serialize).</summary>
    public IReadOnlyList<PrologWarning> Warnings { get; }
}
