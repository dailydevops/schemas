namespace NetEvolve.Schemas.Schematron.Xslt.Instructions.Inline;

using System.Runtime.CompilerServices;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Flow;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>
/// The registration file of the Schematron inline elements <c>name</c>, <c>value-of</c>, <c>emph</c>, <c>dir</c>, and <c>span</c>
/// (#1594): they are registered under the Schematron namespace, so they are members of the sequence constructor of an XSLT instruction
/// in the content of a property and interleave with its instructions.
/// </summary>
internal static class Registration
{
    // Decision (#150, maintainer approval of 2026-11-17, point 2): module initializer as in the other instruction folders.
#pragma warning disable CA2255
    [ModuleInitializer]
    internal static void Stage() => XsltRegistryCatalog.Shared.Stage(Register);
#pragma warning restore CA2255

    /// <summary>Adds the instructions of the folder.</summary>
    /// <param name="builder">The registry builder.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="builder"/> is <see langword="null"/>.</exception>
    /// <exception cref="System.InvalidOperationException">A name is already registered.</exception>
    internal static void Register(XsltRegistryBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);

        builder.Add(new XsltValueOfInstruction(Qualified("value-of")));
        builder.Add(new InlineNameInstruction());
        builder.Add(new InlineContentInstruction("emph"));
        builder.Add(new InlineContentInstruction("dir"));
        builder.Add(new InlineContentInstruction("span"));
    }

    internal static XPathQName Qualified(string local) => new(XsltInstructionRegistry.SchematronNamespace, local);
}
