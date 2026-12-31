namespace NetEvolve.Schemas.XPath.Functions.Html;

/// <summary>Collects the parse errors of one parse: the first one is what a failure reports.</summary>
internal sealed class HtmlParseErrors
{
    /// <summary>Gets the first parse error, <see langword="null"/> when there is none.</summary>
    internal string? First { get; private set; }

    /// <summary>Records a parse error.</summary>
    /// <param name="reason">The name of the error in the specification.</param>
    internal void Report(string reason) => First ??= reason;
}
