namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;

using System;
using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Schematron.Xslt.Registry;

/// <summary>
/// The registration file of the evaluate folder. The shared catalog holds the disabled <c>xsl:evaluate</c> (issue #22); the
/// instruction depends on the options of the build, so <see cref="XsltEvaluateRegistry"/> puts the instruction of the build in
/// front of it, and the shared one is what a compile without a build (and <c>element-available</c>) sees.
/// </summary>
internal static class Registration
{
    // Decision (#150, maintainer approval of 2026-11-17, point 2): the registration file of a folder stages through a module initializer, so CA2255 is suppressed once.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => XsltRegistryCatalog.Shared.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the disabled <c>xsl:evaluate</c>.</summary>
    /// <param name="builder">The registry builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    internal static void Register(XsltRegistryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new XsltEvaluateInstruction(null));
    }
}
