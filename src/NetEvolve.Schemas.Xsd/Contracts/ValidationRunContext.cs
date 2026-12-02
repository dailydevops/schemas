namespace NetEvolve.Schemas.Xsd.Contracts;

using System.Runtime.InteropServices;
using System.Threading;
using NetEvolve.Schemas.Xml.Contracts;
using NetEvolve.Schemas.XPath.Limits;
using NetEvolve.Schemas.Xsd.Diagnostics;

/// <summary>The input of <see cref="ValidationListener.BeginRun"/>.</summary>
[StructLayout(LayoutKind.Auto)]
internal readonly struct ValidationRunContext
{
    /// <summary>The number of work units the XPath evaluations of one run may spend together: one unit per node an axis step visits, per function call, and per iteration.</summary>
    internal const long XPathWorkLimit = 20_000_000;

    internal ValidationRunContext(
        ValidationLimits limits,
        XmlNameTable names,
        XsdIssueReporter reporter,
        XPathWorkBudget? workBudget = null,
        CancellationToken cancellationToken = default
    )
    {
        Limits = limits;
        Names = names;
        Reporter = reporter;
        CancellationToken = cancellationToken;
        WorkBudget = workBudget ?? new XPathWorkBudget(XPathWorkLimit);
    }

    /// <summary>Gets the limits of the run.</summary>
    public ValidationLimits Limits { get; }

    /// <summary>Gets the name table that resolves the handles of the hook inputs.</summary>
    public XmlNameTable Names { get; }

    /// <summary>Gets the reporter for the violations a listener finds.</summary>
    public XsdIssueReporter Reporter { get; }

    /// <summary>Gets the token of the run, which the XPath evaluations of a listener observe.</summary>
    public CancellationToken CancellationToken { get; }

    /// <summary>Gets the work budget that all XPath evaluations of the run share.</summary>
    public XPathWorkBudget WorkBudget { get; }
}
