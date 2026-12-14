namespace NetEvolve.Schemas.Schematron.Tests.Unit.Xslt.ImportSchema;

using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using NetEvolve.Schemas.Schematron.Seams;
using NetEvolve.Schemas.Schematron.Tests.Unit.Fakes;
using NetEvolve.Schemas.Schematron.Xslt.ImportSchema;
using NetEvolve.Schemas.Schematron.Xslt.Registry;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;

/// <summary>The registry, the declaration, and the combined provider of <c>xsl:import-schema</c> (#23), each on its own.</summary>
public class ImportSchemaPartsTests
{
    private const string Xsl = "http://www.w3.org/1999/XSL/Transform";

    private static readonly XPathQName ImportName = new(Xsl, "import-schema");
    private static readonly XPathQName OtherName = new(Xsl, "other");
    private static readonly XPathQName Known = new("urn:t", "known");

    private sealed class Declaration(XPathQName name) : IXPathElementDeclaration, IXPathAttributeDeclaration
    {
        public XPathQName Name { get; } = name;

        public XPathQName TypeName => default;

        public bool IsNillable => false;

        public XPathQName? SubstitutionGroupHead => null;

        public bool BlocksSubstitution => false;
    }

    private sealed class Provider(bool knows) : IXPathSchemaProvider
    {
        internal Declaration Answer { get; } = new(Known);

        public bool TryGetSimpleType(in XPathQName name, out IXPathSchemaType? type)
        {
            type = null;
            return false;
        }

        public bool TryGetElementDeclaration(in XPathQName name, out IXPathElementDeclaration? declaration)
        {
            declaration = knows ? Answer : null;
            return knows;
        }

        public bool TryGetAttributeDeclaration(in XPathQName name, out IXPathAttributeDeclaration? declaration)
        {
            declaration = knows ? Answer : null;
            return knows;
        }
    }

    private sealed class Other : IXsltInstruction
    {
        public XPathQName Name => OtherName;

        public XsltPosition Position => XsltPosition.Instruction;

        public bool TryCompile(XsltCompileContext context, out XsltExecutable executable, out SchematronProblem problem)
        {
            executable = null!;
            problem = default;
            return false;
        }
    }

    private static (XsltImportSchemaRegistry Registry, Other Inner) Create()
    {
        var inner = new FakeXsltInstructionRegistry();
        var other = new Other();
        inner.Register(other);
        inner.RegisterSynthetic(XsltSyntheticElement.LiteralResultElement, other);
        return (new XsltImportSchemaRegistry(inner), other);
    }

    private static IXPathSchemaProvider Composite(params IXPathSchemaProvider[] providers)
    {
        var type = typeof(XsltSchemaImports).GetNestedType("CompositeSchemaProvider", BindingFlags.NonPublic)!;
        return (IXPathSchemaProvider)Activator.CreateInstance(type, new List<IXPathSchemaProvider>(providers))!;
    }

    [Test]
    public async Task Registry_ClassifiesImportSchema_AsADeclaration()
    {
        var (registry, _) = Create();

        var declared = registry.Classify(in ImportName, XsltPosition.Declaration, out var instruction);
        var misplaced = registry.Classify(in ImportName, XsltPosition.Instruction, out _);

        await Assert.That(declared).IsEqualTo(XsltElementClass.Registered);
        await Assert.That(misplaced).IsEqualTo(XsltElementClass.Misplaced);
        await Assert.That(instruction).IsTypeOf<XsltImportSchemaInstruction>();
    }

    [Test]
    public async Task Registry_ForwardsEveryOtherName_ToTheInnerRegistry()
    {
        var (registry, other) = Create();

        var classified = registry.Classify(in OtherName, XsltPosition.Instruction, out var found);
        var hasOther = registry.TryGet(in OtherName, out var got);
        var hasSynthetic = registry.TryGetSynthetic(XsltSyntheticElement.LiteralResultElement, out var synthetic);

        await Assert.That(classified).IsEqualTo(XsltElementClass.Registered);
        await Assert.That(found).IsSameReferenceAs(other);
        await Assert.That(hasOther && ReferenceEquals(got, other)).IsTrue();
        await Assert.That(hasSynthetic && ReferenceEquals(synthetic, other)).IsTrue();
        await Assert.That(registry.IsAvailable(in OtherName)).IsTrue();
    }

    [Test]
    public async Task Registry_FindsImportSchema_ByNameButNotAsAnInstruction()
    {
        var (registry, _) = Create();

        var found = registry.TryGet(in ImportName, out var instruction);

        await Assert.That(found).IsTrue();
        await Assert.That(instruction.Name).IsEqualTo(ImportName);
        await Assert.That(registry.IsAvailable(in ImportName)).IsTrue();
        await Assert.That(registry.IsAvailable(new XPathQName("urn:x", "import-schema"))).IsFalse();
    }

    [Test]
    public async Task Declaration_DoesNothingWhenExecuted()
    {
        var declaration = new XsltImportSchemaDeclaration();
        using var run = new FakeQueryRun();
        var frame = new XsltFrame(run);

        var status = declaration.TryExecute(frame, new FakeSequenceSink());

        await Assert.That(status).IsEqualTo(QueryStatus.Ok);
        await Assert.That(() => declaration.TryExecute(null!, new FakeSequenceSink())).Throws<ArgumentNullException>();
        await Assert.That(() => declaration.TryExecute(frame, null!)).Throws<ArgumentNullException>();
    }

    [Test]
    public async Task CompositeProvider_AnswersWithTheFirstProviderThatKnowsTheName()
    {
        var second = new Provider(true);
        var provider = Composite(new Provider(false), second);

        var element = provider.TryGetElementDeclaration(in Known, out var elementDeclaration);
        var attribute = provider.TryGetAttributeDeclaration(in Known, out var attributeDeclaration);

        await Assert.That(element).IsTrue();
        await Assert.That(elementDeclaration).IsSameReferenceAs(second.Answer);
        await Assert.That(attribute).IsTrue();
        await Assert.That(attributeDeclaration).IsSameReferenceAs(second.Answer);
    }

    [Test]
    public async Task CompositeProvider_ReportsAnUnknownName()
    {
        var provider = Composite(new Provider(false), new Provider(false));

        await Assert.That(provider.TryGetSimpleType(in Known, out var type)).IsFalse();
        await Assert.That(type).IsNull();
        await Assert.That(provider.TryGetElementDeclaration(in Known, out var element)).IsFalse();
        await Assert.That(element).IsNull();
        await Assert.That(provider.TryGetAttributeDeclaration(in Known, out var attribute)).IsFalse();
        await Assert.That(attribute).IsNull();
    }
}
