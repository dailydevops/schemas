namespace NetEvolve.Schemas.XQuery.Prolog.Namespaces;

/// <summary>The error codes of the prolog declarations that this package names in code (XQuery 1.0, appendix F).</summary>
internal static class PrologErrorCodes
{
    /// <summary>XPST0081: a QName uses a prefix that is not bound in the statically known namespaces.</summary>
    public const string UnboundPrefix = "XPST0081";

    /// <summary>XQST0032: a prolog holds more than one base URI declaration.</summary>
    public const string DuplicateBaseUri = "XQST0032";

    /// <summary>XQST0033: a prolog binds the same namespace prefix twice.</summary>
    public const string DuplicatePrefix = "XQST0033";

    /// <summary>XQST0038: a prolog holds more than one default collation declaration, or the collation is not known.</summary>
    public const string DefaultCollation = "XQST0038";

    /// <summary>XQST0046: the value of a URI literal is not in the lexical space of <c>xs:anyURI</c>.</summary>
    public const string InvalidUri = "XQST0046";

    /// <summary>XQST0055: a prolog holds more than one copy-namespaces declaration.</summary>
    public const string DuplicateCopyNamespaces = "XQST0055";

    /// <summary>XQST0065: a prolog holds more than one ordering mode declaration.</summary>
    public const string DuplicateOrderingMode = "XQST0065";

    /// <summary>XQST0066: a prolog holds more than one default element namespace or more than one default function namespace declaration.</summary>
    public const string DuplicateDefaultNamespace = "XQST0066";

    /// <summary>XQST0067: a prolog holds more than one construction declaration.</summary>
    public const string DuplicateConstruction = "XQST0067";

    /// <summary>XQST0068: a prolog holds more than one boundary-space declaration.</summary>
    public const string DuplicateBoundarySpace = "XQST0068";

    /// <summary>XQST0069: a prolog holds more than one empty order declaration.</summary>
    public const string DuplicateEmptyOrder = "XQST0069";

    /// <summary>XQST0070: a declaration binds the prefix <c>xml</c> or <c>xmlns</c>, or binds the namespace of one of them.</summary>
    public const string ReservedNamespace = "XQST0070";
}
