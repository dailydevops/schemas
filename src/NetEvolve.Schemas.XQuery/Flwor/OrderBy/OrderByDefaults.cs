namespace NetEvolve.Schemas.XQuery.Flwor.OrderBy;

/// <summary>The defaults of the <c>order by</c> clause (XQuery 1.0, section 4.9).</summary>
internal static class OrderByDefaults
{
    /// <summary>
    /// Whether an empty key is the greatest value when a spec says neither <c>empty greatest</c> nor <c>empty least</c>: <see langword="false"/>, the
    /// default of an implementation (<c>empty least</c>). <c>declare default order</c> is not read yet (work package #2792); once the static
    /// context carries it, this is the one place that takes it.
    /// </summary>
    public const bool EmptyGreatest = false;
}
