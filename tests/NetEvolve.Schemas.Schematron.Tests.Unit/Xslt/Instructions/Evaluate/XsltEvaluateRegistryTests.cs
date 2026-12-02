namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.Instructions.Evaluate;

using System;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Xslt.Instructions.Evaluate;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Api;

/// <summary>The per-build registry that adds <c>xsl:evaluate</c> to the shared catalog (issue #22).</summary>
public class XsltEvaluateRegistryTests
{
    private static readonly XPathQName Evaluate = new(XsltInstructionRegistry.Namespace, "evaluate");
    private static readonly XPathQName ValueOf = new(XsltInstructionRegistry.Namespace, "value-of");

    private static XsltEvaluateRegistry Create(bool enabled) =>
        new(XsltRegistryCatalog.Shared.Default, new SchematronCompileOptions(allowDynamicEvaluation: enabled));

    [Test]
    public async Task Classify_Evaluate_IsRegisteredAsInstruction()
    {
        var registry = Create(true);

        var kind = registry.Classify(in Evaluate, XsltPosition.Instruction, out var instruction);

        await Assert.That(kind).IsEqualTo(XsltElementClass.Registered);
        await Assert.That(instruction.Name).IsEqualTo(Evaluate);
    }

    [Test]
    public async Task Classify_EvaluateAsDeclaration_IsMisplaced() =>
        await Assert
            .That(Create(true).Classify(in Evaluate, XsltPosition.Declaration, out _))
            .IsEqualTo(XsltElementClass.Misplaced);

    [Test]
    public async Task Classify_AnotherElement_FollowsTheInnerRegistry() =>
        await Assert
            .That(Create(false).Classify(in ValueOf, XsltPosition.Instruction, out _))
            .IsEqualTo(XsltElementClass.Registered);

    [Test]
    public async Task TryGet_EvaluateAndAnotherElement_AreFound()
    {
        var registry = Create(true);

        await Assert.That(registry.TryGet(in Evaluate, out _)).IsTrue();
        await Assert.That(registry.TryGet(in ValueOf, out _)).IsTrue();
    }

    [Test]
    public async Task IsAvailable_Evaluate_FollowsTheSwitch()
    {
        await Assert.That(Create(true).IsAvailable(in Evaluate)).IsTrue();
        await Assert.That(Create(false).IsAvailable(in Evaluate)).IsFalse();
        await Assert.That(Create(false).IsAvailable(in ValueOf)).IsTrue();
    }

    [Test]
    public async Task TryGetSynthetic_FollowsTheInnerRegistry() =>
        await Assert.That(Create(false).TryGetSynthetic(XsltSyntheticElement.LiteralResultElement, out _)).IsTrue();

    [Test]
    public async Task SharedCatalog_HoldsTheDisabledInstruction() =>
        await Assert.That(XsltRegistryCatalog.Shared.Default.TryGet(in Evaluate, out _)).IsTrue();

    [Test]
    public async Task Constructor_NullArguments_Throw()
    {
        await Assert
            .That(() => new XsltEvaluateRegistry(null!, SchematronCompileOptions.Default))
            .Throws<ArgumentNullException>();
        await Assert
            .That(() => new XsltEvaluateRegistry(XsltRegistryCatalog.Shared.Default, null!))
            .Throws<ArgumentNullException>();
    }
}
