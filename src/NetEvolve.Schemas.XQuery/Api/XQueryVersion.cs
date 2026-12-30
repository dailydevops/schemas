namespace NetEvolve.Schemas.XQuery.Api;

/// <summary>The language version of a query.</summary>
public enum XQueryVersion
{
    /// <summary>XQuery 1.0 (Second Edition).</summary>
    V10 = 0,

    /// <summary>XQuery 3.0.</summary>
    V30 = 1,

    /// <summary>XQuery 3.1.</summary>
    V31 = 2,

    /// <summary>XQuery 4.0, a draft specification: the working draft of the W3C QT4 Community Group at <c>qt4cg/qtspecs</c> commit <c>f0c99407</c>. The language may still change.</summary>
    V40 = 3,
}
