namespace NetEvolve.Schemas.Xsd.Contracts;

using System;

/// <summary>Maps the internal enumerations of the compiled components to the public ones for the component views. The enumerations that share their values are cast; the others are mapped explicitly.</summary>
internal static class PsviMap
{
    internal static XsdDerivationKinds Derivation(XsdDerivationMethod method) => (XsdDerivationKinds)(int)method;

    internal static XsdWildcardProcessing Processing(XsdProcessContents processContents) =>
        processContents switch
        {
            XsdProcessContents.Strict => XsdWildcardProcessing.Strict,
            XsdProcessContents.Lax => XsdWildcardProcessing.Lax,
            _ => XsdWildcardProcessing.Skip,
        };

    internal static T Required<T>(T? value)
        where T : class =>
        value
        ?? throw new InvalidOperationException("The component model is incomplete: a required component is absent.");
}
