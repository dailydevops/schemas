namespace NetEvolve.Schemas.XQuery.Tests.Integration.Validate;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading;
using NetEvolve.Schemas.Resources;
using NetEvolve.Schemas.Xml.Model;
using NetEvolve.Schemas.XPath.Abstractions;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Types;
using NetEvolve.Schemas.XPath.Xdm.Values;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.Xsd;

/// <summary>
/// Sequence types and the context item type use the types of the imported schema documents (#3720, follow-up of #3521): the documents the host resolver
/// returned for the <c>import schema</c> declarations of a main module, compiled on their own by the validator that the host put on the static context, and
/// nothing else. Without that second opt-in, and for library modules, nothing changes.
/// </summary>
// The tests run one after the other because one of them reads the process-wide count of the type registry.
[NotInParallel]
public class ImportedSchemaTypesTests
{
    private const string ImportedSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:i" xmlns="urn:i" elementFormDefault="qualified">
          <xs:simpleType name="small"><xs:restriction base="xs:int"><xs:maxInclusive value="9"/></xs:restriction></xs:simpleType>
          <xs:complexType name="pt"><xs:sequence><xs:element name="n" type="xs:string"/></xs:sequence></xs:complexType>
          <xs:complexType name="emp"><xs:complexContent><xs:extension base="pt"><xs:sequence><xs:element name="id" type="small"/></xs:sequence></xs:extension></xs:complexContent></xs:complexType>
          <xs:complexType name="other"><xs:sequence><xs:element name="n" type="xs:string"/></xs:sequence></xs:complexType>
          <xs:element name="iroot" type="small"/>
          <xs:element name="p" type="pt"/>
          <xs:element name="e" type="emp"/>
          <xs:element name="o" type="other"/>
        </xs:schema>
        """;

    private const string SecondSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:j" xmlns="urn:j" elementFormDefault="qualified">
          <xs:simpleType name="word"><xs:restriction base="xs:string"><xs:maxLength value="3"/></xs:restriction></xs:simpleType>
          <xs:element name="jroot" type="word"/>
        </xs:schema>
        """;

    private const string IncludingSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:k" xmlns="urn:k" elementFormDefault="qualified">
          <xs:include schemaLocation="file:///included.xsd"/>
          <xs:import namespace="urn:m" schemaLocation="file:///imported-by-k.xsd"/>
          <xs:element name="kroot" type="xs:string"/>
        </xs:schema>
        """;

    private const string WrongNamespaceSchema = """
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" targetNamespace="urn:other" xmlns="urn:other">
          <xs:simpleType name="small"><xs:restriction base="xs:string"/></xs:simpleType>
        </xs:schema>
        """;

    private const string LibraryModule = """
        module namespace m = 'urn:lib';
        declare namespace i = 'urn:i';
        declare function m:f($x as item()) as xs:boolean { $x instance of i:small };
        """;

    private const string PlainLibrary = """
        module namespace m = 'urn:lib3';
        declare function m:g() as xs:boolean { true() };
        """;

    private const string LibraryWithImport = """
        module namespace m = 'urn:lib2';
        import schema namespace i = 'urn:i';
        declare function m:f() as xs:boolean { true() };
        """;

    // A validator that cannot assemble a schema.
    private sealed class PlainValidator : IXPathDocumentValidator
    {
        public XPathValidatedDocument? Validate(
            XmlDocumentTree document,
            XPathDocumentLoadOptions options,
            IResourceResolver? hintResolver,
            CancellationToken cancellationToken
        ) => null;
    }

    private sealed class Counter : IResourceResolver
    {
        public int Requests { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return ResourceResult.NotFound();
        }
    }

    private sealed class HostResolver : IXPathResourceResolver
    {
        public int Requests { get; private set; }

        public ResourceResult Resolve(in ResourceRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return ResourceResult.NotFound();
        }
    }

    private sealed class Schemas : IXQuerySchemaResolver
    {
        private readonly Dictionary<string, string> _documents = new()
        {
            ["urn:i"] = ImportedSchema,
            ["urn:j"] = SecondSchema,
            ["urn:k"] = IncludingSchema,
            ["urn:w"] = WrongNamespaceSchema,
            ["urn:bad"] =
                "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" targetNamespace=\"urn:bad\"><xs:element/></xs:schema>",
            ["urn:broken"] = "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\"><xs:element/></xs:schema>",
        };

        public int Requests { get; private set; }

        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? schemaSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests++;
            return _documents.TryGetValue(targetNamespace, out schemaSource);
        }
    }

    private sealed class Modules : IXQueryModuleResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? moduleSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            moduleSource = targetNamespace switch
            {
                "urn:lib" => LibraryModule,
                "urn:lib2" => LibraryWithImport,
                "urn:lib3" => PlainLibrary,
                _ => null,
            };
            return moduleSource is not null;
        }
    }

    private static IXsdValidator HostValidator(Counter? counter = null)
    {
        var builder = SchemaValidator.ForXsd().AddSchema(ImportedSchema.AsMemory(), "file:///host.xsd");
        if (counter is not null)
        {
            _ = builder.WithResolver(counter);
        }

        return builder.Build();
    }

    private static string Run(
        string query,
        XQueryVersion version = XQueryVersion.V30,
        bool typeOptIn = true,
        Schemas? schemas = null,
        Counter? counter = null,
        HostResolver? resolver = null,
        bool modules = false,
        IXPathDocumentValidator? typeValidator = null,
        bool otherRuntimeValidator = false
    )
    {
        var host = HostValidator(counter);

        // Two calls: the host hands a validator to the compilation and asks for it again for the evaluation.
        var validator = host.ToXPathDocumentValidator();
        var builder = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(version)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaResolver(schemas ?? new Schemas());
        if (typeOptIn)
        {
            _ = builder.WithSchemaTypeValidator(typeValidator ?? validator);
        }

        if (modules)
        {
            _ = builder.WithModuleResolver(new Modules());
        }

        var result = XQueryExpression.TryCompile(query, builder.Build());
        if (result.Expression is not { } compiled)
        {
            return result.Diagnostic.Code;
        }

        using var context = new XQueryEvaluationContext
        {
            ResourceResolver = resolver,
            SchemaValidator = (otherRuntimeValidator ? HostValidator() : host).ToXPathDocumentValidator(),
        };
        try
        {
            var value = compiled.Evaluate(context);
            var text = new StringBuilder();
            for (var i = 0; i < value.Count; i++)
            {
                _ = text.Append(i == 0 ? string.Empty : " ");
                _ =
                    value[i].TryGetBoolean(out var flag) ? text.Append(flag ? "true" : "false")
                    : value[i].TryGetInteger(out var number)
                        ? text.Append(number.ToString(CultureInfo.InvariantCulture))
                    : text.Append(value[i].ToString());
            }

            return text.ToString();
        }
        catch (XQueryException failure)
        {
            return failure.Code;
        }
    }

    private const string ImportI = "import schema namespace i = 'urn:i'; ";

    private const string Person = "<i:p><i:n>x</i:n></i:p>";

    [Test]
    public async Task InstanceOf_AnImportedAtomicType_IsKnownAndMatchesItsValues()
    {
        await Assert.That(Run(ImportI + "i:small(5) instance of i:small")).IsEqualTo("true");
        await Assert.That(Run(ImportI + "i:small(5) instance of xs:int")).IsEqualTo("true");
        await Assert.That(Run(ImportI + "5 instance of i:small")).IsEqualTo("false");
        await Assert.That(Run(ImportI + "i:small(5) instance of xs:string")).IsEqualTo("false");
    }

    [Test]
    public async Task InstanceOf_AnUnknownImportedType_IsXPST0051() =>
        await Assert.That(Run(ImportI + "5 instance of i:nope")).IsEqualTo("XPST0051");

    [Test]
    public async Task RepeatedCompilations_WithTheSameValidatorAndSchemas_DoNotGrowTheTypeRegistry(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = HostValidator().ToXPathDocumentValidator();
        var context = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V30)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaResolver(new Schemas())
            .WithSchemaTypeValidator(validator)
            .Build();
        const string query = ImportI + "i:small(5) instance of i:small";

        var first = XQueryExpression.TryCompile(query, context, cancellationToken);
        await Assert.That(first.Expression).IsNotNull();
        var before = XdmUserTypes.RegisteredCount;

        for (var i = 0; i < 25; i++)
        {
            await Assert.That(XQueryExpression.TryCompile(query, context, cancellationToken).Expression).IsNotNull();
        }

        await Assert.That(XdmUserTypes.RegisteredCount).IsEqualTo(before);
    }

    [Test]
    public async Task Compilations_WithDifferentSchemaText_DoNotShareTypes(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validator = HostValidator().ToXPathDocumentValidator();
        var wide = ImportedSchema.Replace(
            "maxInclusive value=\"9\"",
            "maxInclusive value=\"99\"",
            StringComparison.Ordinal
        );
        await Assert.That(wide).IsNotEqualTo(ImportedSchema);

        var narrowFirst = Castable(validator, ImportedSchema, cancellationToken);
        var wideResult = Castable(validator, wide, cancellationToken);
        var narrowAgain = Castable(validator, ImportedSchema, cancellationToken);

        await Assert.That(narrowFirst).IsEqualTo("false");
        await Assert.That(wideResult).IsEqualTo("true");
        await Assert.That(narrowAgain).IsEqualTo("false");
    }

    private static string Castable(
        IXPathDocumentValidator validator,
        string schema,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var context = XQueryStaticContext
            .Default.ToBuilder()
            .WithVersion(XQueryVersion.V30)
            .WithNamespace("xs", "http://www.w3.org/2001/XMLSchema")
            .WithSchemaResolver(new Single(schema))
            .WithSchemaTypeValidator(validator)
            .Build();
        var compiled = XQueryExpression.TryCompile(ImportI + "'50' castable as i:small", context, cancellationToken);
        if (compiled.Expression is not { } expression)
        {
            return compiled.Diagnostic.Code;
        }

        using var evaluation = new XQueryEvaluationContext();
        return expression.Evaluate(evaluation)[0].TryGetBoolean(out var flag) && flag ? "true" : "false";
    }

    private sealed class Single(string schema) : IXQuerySchemaResolver
    {
        public bool TryResolve(
            string targetNamespace,
            string? locationHint,
            CancellationToken cancellationToken,
            out string? schemaSource
        )
        {
            cancellationToken.ThrowIfCancellationRequested();
            schemaSource = schema;
            return true;
        }
    }

    private const string Small = "<i:iroot>5</i:iroot>";

    private const string Word = "<j:jroot>ab</j:jroot>";

    private const string ImportIJ = ImportI + "import schema namespace j = 'urn:j'; ";

    [Test]
    public async Task Validate_AResult_MatchesTheImportedSimpleTypeAndItsBaseTypesButNoOtherType()
    {
        await Assert
            .That(Run(ImportI + "data(validate strict { " + Small + " }) instance of i:small"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Small + " } instance of element(i:iroot, i:small)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Small + " } instance of element(*, i:small)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Small + " } instance of element(*, xs:int)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Small + " } instance of element(*, xs:string)"))
            .IsEqualTo("false");
        await Assert
            .That(Run(ImportIJ + "validate strict { " + Small + " } instance of element(*, j:word)"))
            .IsEqualTo("false");
        await Assert
            .That(Run(ImportIJ + "validate strict { " + Word + " } instance of element(*, j:word)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate type i:small { <v>5</v> } instance of element(*, i:small)"))
            .IsEqualTo("true");
        await Assert.That(Run(ImportI + "<v>5</v> instance of element(*, i:small)")).IsEqualTo("false");
    }

    private const string Employee = "<i:e><i:n>x</i:n><i:id>5</i:id></i:e>";

    [Test]
    public async Task ANamedComplexType_InAnElementTest_MatchesTheTypeAndItsBaseTypesButNoOtherType()
    {
        await Assert
            .That(Run(ImportI + "validate strict { " + Person + " } instance of element(*, i:pt)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Person + " } instance of element(i:p, i:pt)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Person + " } instance of element(*, i:emp)"))
            .IsEqualTo("false");
        await Assert
            .That(Run(ImportI + "validate strict { " + Person + " } instance of element(*, i:other)"))
            .IsEqualTo("false");
        await Assert
            .That(Run(ImportI + "validate strict { " + Employee + " } instance of element(*, i:emp)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Employee + " } instance of element(*, i:pt)"))
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Employee + " } instance of element(*, i:other)"))
            .IsEqualTo("false");
        await Assert
            .That(Run(ImportI + "validate strict { " + Employee + " } instance of element(i:p, i:pt)"))
            .IsEqualTo("false");
        await Assert
            .That(Run(ImportI + "validate strict { " + Employee + " } instance of element(*, xs:anyType)"))
            .IsEqualTo("true");
    }

    [Test]
    public async Task ANamedComplexType_IsNotMatchedByAnElementThatWasNotValidatedOrHasASimpleType()
    {
        await Assert.That(Run(ImportI + Person + " instance of element(*, i:pt)")).IsEqualTo("false");
        await Assert
            .That(Run(ImportI + "validate strict { " + Small + " } instance of element(*, i:pt)"))
            .IsEqualTo("false");
        await Assert
            .That(Run(ImportI + "validate type i:pt { " + Person + " } instance of element(*, i:pt)"))
            .IsEqualTo("true");
    }

    [Test]
    public async Task ANamedComplexType_InTreatAsTypeswitchFunctionAndDocumentTests_Works()
    {
        await Assert
            .That(
                Run(ImportI + "(validate strict { " + Employee + " } treat as element(*, i:pt)) instance of element()")
            )
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Person + " } treat as element(*, i:emp)"))
            .IsEqualTo("XPDY0050");
        await Assert
            .That(
                Run(
                    ImportI
                        + "typeswitch (validate strict { "
                        + Employee
                        + " }) case element(*, i:other) return 1 case element(*, i:emp) return 2 default return 3"
                )
            )
            .IsEqualTo("2");
        await Assert
            .That(
                Run(
                    ImportI
                        + "declare function local:f($x as element(*, i:pt)) as element(*, i:pt) { $x }; "
                        + "local:f(validate strict { "
                        + Employee
                        + " }) instance of element(*, i:emp)"
                )
            )
            .IsEqualTo("true");
        await Assert
            .That(
                Run(
                    ImportI
                        + "declare variable $v as element(*, i:pt) := validate strict { "
                        + Person
                        + " }; $v instance of element(i:p, i:pt)"
                )
            )
            .IsEqualTo("true");
        await Assert
            .That(
                Run(
                    ImportI
                        + "validate strict { document { "
                        + Person
                        + " } } instance of document-node(element(*, i:pt))"
                )
            )
            .IsEqualTo("true");
    }

    [Test]
    public async Task ANamedComplexType_WithoutTheSecondOptIn_OrFromAnotherNamespace_StaysUnknown()
    {
        await Assert
            .That(Run(ImportI + Person + " instance of element(*, i:pt)", typeOptIn: false))
            .IsEqualTo("XPST0008");
        await Assert
            .That(Run(ImportI + "validate strict { " + Person + " } instance of element(*, i:nope)"))
            .IsEqualTo("XPST0008");
        await Assert.That(Run(ImportI + Person + " instance of element(*, j:pt)")).IsEqualTo("XPST0081");
        await Assert.That(Run(ImportI + "5 instance of i:pt")).IsEqualTo("XPST0051");
        await Assert.That(Run(ImportI + "<a/> instance of attribute(*, i:pt)")).IsEqualTo("XPST0008");
    }

    [Test]
    public async Task TreatAs_AndTypeswitch_UseTheImportedTypes()
    {
        await Assert
            .That(
                Run(ImportI + "(validate strict { " + Small + " } treat as element(*, i:small)) instance of element()")
            )
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate strict { " + Small + " } treat as element(*, xs:string)"))
            .IsEqualTo("XPDY0050");
        await Assert
            .That(
                Run(
                    ImportIJ
                        + "typeswitch (validate strict { "
                        + Small
                        + " }) case element(*, j:word) return 1 case element(*, i:small) return 2 default return 3"
                )
            )
            .IsEqualTo("2");
    }

    [Test]
    public async Task VariablesAndFunctions_CanBeDeclaredWithAnImportedType()
    {
        await Assert
            .That(Run(ImportI + "declare variable $v as i:small := i:small(7); $v instance of i:small"))
            .IsEqualTo("true");
        await Assert.That(Run(ImportI + "declare variable $v as i:small := 7; $v")).IsEqualTo("XPTY0004");
        await Assert
            .That(
                Run(
                    ImportI
                        + "declare variable $v as element(*, i:small) := validate strict { "
                        + Small
                        + " }; $v instance of element(*, xs:int)"
                )
            )
            .IsEqualTo("true");
        await Assert
            .That(
                Run(
                    ImportIJ
                        + "declare variable $v as element(*, j:word) := validate strict { "
                        + Small
                        + " }; count($v)"
                )
            )
            .IsEqualTo("XPTY0004");
        await Assert
            .That(Run(ImportI + "let $v as element(*, i:small) := validate strict { " + Small + " } return 1"))
            .IsEqualTo("1");
        await Assert
            .That(Run(ImportIJ + "let $v as element(*, j:word) := validate strict { " + Small + " } return count($v)"))
            .IsEqualTo("XPTY0004");
        await Assert
            .That(
                Run(
                    ImportI
                        + "declare function local:f($x as i:small) as xs:boolean { true() }; local:f(data(validate strict { "
                        + Small
                        + " }))"
                )
            )
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "declare function local:f($x as i:small) as xs:boolean { true() }; local:f(5)"))
            .IsEqualTo("XPTY0004");
        await Assert
            .That(Run(ImportI + "declare function local:g() as i:small { i:small(3) }; local:g() instance of i:small"))
            .IsEqualTo("true");
        await Assert
            .That(
                Run(
                    ImportI
                        + "declare function local:h($x as i:small*) as xs:integer { count($x) }; local:h((i:small(1), i:small(2)))"
                )
            )
            .IsEqualTo("2");
    }

    [Test]
    public async Task ContextItemDeclaration_CanUseAnImportedType()
    {
        await Assert
            .That(
                Run(
                    ImportI
                        + "declare context item as element(*, i:small) := validate strict { "
                        + Small
                        + " }; . instance of element(*, xs:int)"
                )
            )
            .IsEqualTo("true");
        await Assert
            .That(
                Run(
                    ImportIJ + "declare context item as element(*, j:word) := validate strict { " + Small + " }; true()"
                )
            )
            .IsEqualTo("XPTY0004");
        await Assert
            .That(Run(ImportI + "declare context item as i:small := i:small(4); . instance of i:small"))
            .IsEqualTo("true");
    }

    [Test]
    public async Task TheDefaultElementNamespaceForm_MakesTheTypesOfTheImportVisibleWithoutAPrefix() =>
        await Assert
            .That(
                Run(
                    "import schema default element namespace 'urn:i'; validate strict { <iroot>5</iroot> } instance of element(iroot, small)"
                )
            )
            .IsEqualTo("true");

    [Test]
    public async Task TwoImports_BothSetsOfTypesAreVisible()
    {
        var query =
            ImportI
            + "import schema namespace j = 'urn:j'; "
            + "(validate strict { <i:iroot>5</i:iroot> } instance of element(*, i:small), validate strict { <j:jroot>ab</j:jroot> } instance of element(*, j:word), i:small(1) instance of i:small, j:word('a') instance of j:word)";

        await Assert.That(Run(query)).IsEqualTo("true true true true");
    }

    [Test]
    public async Task AnImportedDocumentThatIsNotASchemaForItsNamespace_IsXQST0059WhenTheQueryIsCompiled()
    {
        await Assert.That(Run("import schema namespace w = 'urn:w'; true()")).IsEqualTo("XQST0059");
        await Assert.That(Run("import schema namespace b = 'urn:broken'; true()")).IsEqualTo("XQST0059");
    }

    [Test]
    public async Task Compilation_AsksTheResolverOncePerImportAndNothingElse()
    {
        var schemas = new Schemas();
        var counter = new Counter();
        var resolver = new HostResolver();

        var result = Run(
            ImportI
                + "import schema namespace k = 'urn:k'; validate strict { "
                + Small
                + " } instance of element(*, i:small)",
            schemas: schemas,
            counter: counter,
            resolver: resolver
        );

        // The document of urn:k includes and imports other documents, and its own namespace has no type that the query uses.
        await Assert.That(result).IsEqualTo("true");
        await Assert.That(schemas.Requests).IsEqualTo(2);
        await Assert.That(counter.Requests).IsEqualTo(0);
        await Assert.That(resolver.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task ASchemaLocationHintOfTheDocument_IsNeverFollowed()
    {
        var counter = new Counter();
        var resolver = new HostResolver();

        var result = Run(
            ImportI
                + "validate strict { <i:iroot xmlns:xsi='http://www.w3.org/2001/XMLSchema-instance' xsi:schemaLocation='urn:z file:///z.xsd'>5</i:iroot> } instance of element(*, i:small)",
            counter: counter,
            resolver: resolver
        );

        await Assert.That(result).IsEqualTo("true");
        await Assert.That(counter.Requests).IsEqualTo(0);
        await Assert.That(resolver.Requests).IsEqualTo(0);
    }

    [Test]
    public async Task WithoutTheTypeOptIn_TheImportedTypesAreNotInScopeAndValidateIsUnchanged()
    {
        await Assert.That(Run(ImportI + "5 instance of i:small", typeOptIn: false)).IsEqualTo("XPST0051");
        await Assert
            .That(
                Run(ImportI + "validate strict { <i:iroot>5</i:iroot> } instance of element(i:iroot)", typeOptIn: false)
            )
            .IsEqualTo("true");
    }

    [Test]
    public async Task WithoutAnImport_TheTypeOptInAddsNoType() =>
        await Assert.That(Run("declare namespace i = 'urn:i'; 5 instance of i:small")).IsEqualTo("XPST0051");

    [Test]
    public async Task ALibraryModule_DoesNotSeeTheTypesOfTheMainModule() =>
        await Assert
            .That(
                Run(
                    ImportI + "import module namespace m = 'urn:lib'; m:f(i:small(5))",
                    version: XQueryVersion.V30,
                    modules: true
                )
            )
            .IsEqualTo("XPST0051");

    [Test]
    public async Task AMainModuleThatImportsALibraryModule_StillSeesItsOwnImportedTypes() =>
        await Assert
            .That(
                Run(
                    ImportI
                        + "import module namespace m = 'urn:lib3'; declare variable $v as i:small := i:small(1); declare function local:f($x as i:small) as xs:boolean { true() }; (local:f($v), m:g(), $v instance of i:small)",
                    modules: true
                )
            )
            .IsEqualTo("true true true");

    [Test]
    public async Task LoadXQueryModule_StaysWithoutTheImportedTypes()
    {
        // The loaded module is compiled without the schema awareness of the main module: the outcome is the same with and without the second opt-in.
        const string plain = "load-xquery-module('urn:lib', map { 'location-hints': 'lib.xq' })('functions')";
        const string withImport = "load-xquery-module('urn:lib2', map { 'location-hints': 'lib2.xq' })('functions')";
        foreach (var query in new[] { ImportI + plain, ImportI + withImport })
        {
            var without = Run(query, version: XQueryVersion.V31, typeOptIn: false, modules: true);
            var with = Run(query, version: XQueryVersion.V31, modules: true);
            await Assert.That(with).IsEqualTo(without);
            await Assert.That(with).IsEqualTo("FOQM0003");
        }
    }

    [Test]
    public async Task ALibraryModuleWithAnImportSchema_StaysRejected() =>
        await Assert
            .That(Run(ImportI + "import module namespace m = 'urn:lib2'; m:f()", modules: true))
            .IsEqualTo("XQST0009");

    [Test]
    public async Task AnImportedDocumentThatCannotBeCompiledOnItsOwn_IsXQST0059WhenTheQueryIsCompiled() =>
        await Assert.That(Run("import schema namespace b = 'urn:bad'; true()")).IsEqualTo("XQST0059");

    [Test]
    public async Task ValidateType_WithTheCompiledSchema_FindsTheTypeAndReportsAnUnknownOneAsXQST0104()
    {
        await Assert
            .That(Run(ImportI + "data(validate type i:small { <v>5</v> }) instance of i:small"))
            .IsEqualTo("true");
        await Assert.That(Run(ImportI + "validate type i:nope { <v>5</v> }")).IsEqualTo("XQST0104");
        await Assert.That(Run(ImportI + "validate type i:small { <v>50</v> }")).IsEqualTo("XQDY0027");
    }

    [Test]
    public async Task AValidatorThatCannotAssembleASchema_KeepsTheImportedTypesOutOfScope() =>
        await Assert
            .That(Run(ImportI + "5 instance of i:small", typeValidator: new PlainValidator()))
            .IsEqualTo("XPST0051");

    [Test]
    public async Task AnotherValidatorAtEvaluation_MakesValidateAssembleItsOwnSchema()
    {
        // The nodes do not carry the types of the compiled schema then, but the validation itself works as without the second opt-in.
        await Assert
            .That(
                Run(
                    ImportI + "validate strict { " + Small + " } instance of element(i:iroot)",
                    otherRuntimeValidator: true
                )
            )
            .IsEqualTo("true");
        await Assert
            .That(Run(ImportI + "validate type i:nope { <v>5</v> }", otherRuntimeValidator: true))
            .IsEqualTo("XQST0104");
    }
}
