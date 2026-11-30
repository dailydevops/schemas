namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Inline;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Inline;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>The registration of the Schematron inline elements as members of the sequence constructor (#1594).</summary>
public class RegistrationTests
{
    private const string SchematronNamespace = "http://purl.oclc.org/dsdl/schematron";

    [Test]
    [Arguments("name")]
    [Arguments("value-of")]
    [Arguments("emph")]
    [Arguments("dir")]
    [Arguments("span")]
    public async Task Registration_RegistersTheInlineElementAsAnInstruction(string local)
    {
        ArgumentNullException.ThrowIfNull(local);

        var builder = new XsltRegistryBuilder();
        Registration.Register(builder);
        var registry = builder.Build();
        var name = new XPathQName(SchematronNamespace, local);

        await Assert
            .That(registry.Classify(in name, XsltPosition.Instruction, out _))
            .IsEqualTo(XsltElementClass.Registered);
        await Assert.That(registry.IsAvailable(in name)).IsTrue();
    }

    [Test]
    public async Task Registration_OtherSchematronElementsStayLiteralResultElements()
    {
        var builder = new XsltRegistryBuilder();
        Registration.Register(builder);
        var name = new XPathQName(SchematronNamespace, "rule");

        await Assert
            .That(builder.Build().Classify(in name, XsltPosition.Instruction, out _))
            .IsEqualTo(XsltElementClass.NotXslt);
    }

    [Test]
    public async Task SharedRegistry_HoldsTheInlineElementsApartFromTheXslNames()
    {
        var registry = XsltRegistryCatalog.Shared.Default;
        var inline = new XPathQName(SchematronNamespace, "value-of");
        var xsl = new XPathQName(XsltInstructionRegistry.Namespace, "value-of");

        await Assert.That(registry.TryGet(in inline, out var first)).IsTrue();
        await Assert.That(registry.TryGet(in xsl, out var second)).IsTrue();
        await Assert.That(ReferenceEquals(first, second)).IsFalse();
    }

    [Test]
    public async Task Builder_RejectsANameOutsideTheXsltAndSchematronNamespaces()
    {
        var builder = new XsltRegistryBuilder();

        await Assert.That(() => builder.Add(new OtherNamespaceInstruction())).Throws<InvalidOperationException>();
    }

    private sealed class OtherNamespaceInstruction : IXsltInstruction
    {
        public XPathQName Name { get; } = new("urn:other", "x");

        public XsltPosition Position => XsltPosition.Instruction;

        public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
        {
            executable = null!;
            problem = default;
            return false;
        }
    }
}
