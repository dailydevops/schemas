namespace NetEvolve.Schemas.Xsd.Tests.Unit.Compilation;

using System;
using System.Threading;
using NetEvolve.Schemas.Xml.Datatypes.Contracts;
using NetEvolve.Schemas.Xsd.Compilation;
using NetEvolve.Schemas.Xsd.Diagnostics;
using NetEvolve.Schemas.Xsd.Tests.Unit.Composition;
using static NetEvolve.Schemas.Xsd.Tests.Unit.Compilation.CompilationFixture;

/// <summary>The components of an included document are visible only to the documents that include it (src-resolve).</summary>
public class IncludeVisibilityTests
{
    private const string Include = "<xs:include schemaLocation=\"inc.xsd\"/>";
    private const string UseType = "<xs:element name=\"x\" type=\"t:inc\"/>";
    private const string UseElement =
        "<xs:element name=\"y\"><xs:complexType><xs:sequence><xs:element ref=\"t:incEl\"/></xs:sequence></xs:complexType></xs:element>";

    private static MapResolver Resolver(string? includeNamespace = Tns) =>
        new MapResolver().Add(
            "file:///inc.xsd",
            CompositionFixture.Schema(
                "<xs:complexType name=\"inc\"/><xs:element name=\"incEl\" type=\"xs:string\"/>",
                includeNamespace
            )
        );

    private static SchemaCompilation CompileRoots(MapResolver resolver, params string[] roots)
    {
        var inputs = new SchemaInput[roots.Length];
        for (var i = 0; i < roots.Length; i++)
        {
            inputs[i] = SchemaInput.FromChars(roots[i].AsMemory(), "file:///r" + (i + 1) + ".xsd");
        }

        return Compiler(XsdVersion.V10, resolver).Compile(inputs, CancellationToken.None);
    }

    [Test]
    [Arguments(UseType)]
    [Arguments(UseElement)]
    public async Task Compile_RootThatDoesNotIncludeTheDocument_CannotResolveItsComponents(string use)
    {
        ArgumentNullException.ThrowIfNull(use);

        var compilation = CompileRoots(Resolver(), Schema(Include), Schema(use));

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.SrcResolve]);
    }

    [Test]
    [Arguments(UseType)]
    [Arguments(UseElement)]
    public async Task Compile_RootThatIncludesTheDocument_ResolvesItsComponents(string use)
    {
        ArgumentNullException.ThrowIfNull(use);

        var compilation = CompileRoots(Resolver(), Schema(Include + use));

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task Compile_IncludeChain_ResolvesComponentsOfTheDeepestDocumentInTheRoot()
    {
        var resolver = Resolver().Add("file:///mid.xsd", CompositionFixture.Schema(Include, Tns));

        var compilation = CompileRoots(resolver, Schema("<xs:include schemaLocation=\"mid.xsd\"/>" + UseType));

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task Compile_ChameleonInclude_ResolvesComponentsInTheIncludersNamespace()
    {
        var compilation = CompileRoots(Resolver(null), Schema(Include + UseType));

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task Compile_ChameleonIncludeOfOneRoot_IsHiddenFromAnotherRootOfTheSameNamespace()
    {
        var compilation = CompileRoots(Resolver(null), Schema(Include), Schema(UseType));

        await Assert.That(Codes(compilation)).IsEquivalentTo([XsdRuleCodes.SrcResolve]);
    }

    [Test]
    public async Task Compile_ComponentsOfTheRootDocumentsThemselves_StayVisibleToEachOther()
    {
        var compilation = CompileRoots(Resolver(), Schema("<xs:complexType name=\"inc\"/>"), Schema(UseType));

        await Assert.That(compilation.IsValid).IsTrue();
    }

    [Test]
    public async Task Compile_CircleOfIncludes_ResolvesComponentsOfEveryDocumentOfTheCircle()
    {
        var resolver = new MapResolver().Add(
            "file:///inc.xsd",
            CompositionFixture.Schema("<xs:include schemaLocation=\"r1.xsd\"/><xs:complexType name=\"inc\"/>", Tns)
        );

        var compilation = CompileRoots(resolver, Schema(Include + UseType));

        await Assert.That(compilation.IsValid).IsTrue();
    }
}
