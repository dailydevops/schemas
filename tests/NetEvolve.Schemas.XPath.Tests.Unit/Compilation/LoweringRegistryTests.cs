namespace NetEvolve.Schemas.XPath.Tests.Unit.Compilation;

using System;
using NetEvolve.Schemas.XPath.Compilation;
using NetEvolve.Schemas.XPath.Evaluation.Paths;
using NetEvolve.Schemas.XPath.Syntax.Tree;

public sealed class LoweringRegistryTests
{
    [Test]
    public async Task Register_Twice_ThrowsWithTheNodeKindName()
    {
        var registry = new LoweringRegistry();
        registry.Register<ContextItemExpression>(static (_, _) => new ContextItemNode());

        var exception = Assert.Throws<InvalidOperationException>(() =>
            registry.Register<ContextItemExpression>(static (_, _) => new ContextItemNode())
        );

        await Assert.That(exception.Message).IsEqualTo("A lowering for 'ContextItemExpression' is already registered.");
        await Assert.That(registry.IsRegistered(typeof(ContextItemExpression))).IsTrue();
        await Assert.That(registry.IsRegistered(typeof(IntegerLiteral))).IsFalse();
    }

    [Test]
    public async Task Register_NullLowering_Throws() =>
        await Assert
            .That(() => new LoweringRegistry().Register<ContextItemExpression>(null!))
            .Throws<ArgumentNullException>();

    [Test]
    public async Task Register_NodeKindWithoutALoweringSlot_ThrowsAndStaysUnregistered()
    {
        var registry = new LoweringRegistry();

        await Assert
            .That(() => registry.Register<QualifiedName>(static (_, _) => new ContextItemNode()))
            .Throws<InvalidOperationException>();
        await Assert.That(registry.IsRegistered(typeof(QualifiedName))).IsFalse();
    }
}
