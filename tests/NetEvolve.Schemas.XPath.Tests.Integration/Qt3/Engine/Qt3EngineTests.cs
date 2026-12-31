namespace NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Engine;

using System.Globalization;
using System.Xml.Linq;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Api;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Assertions.Static;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XPath.Xdm.Values;
using static NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner.Qt3Fixtures;

/// <summary>The engine against small suites on disk: environments, documents, namespaces, variables, and error codes.</summary>
public class Qt3EngineTests
{
    private const string Catalog = "http://www.w3.org/2010/09/qt-fots-catalog";

    private const string Document = "<p:root xmlns:p=\"urn:p\" id=\"7\"><p:item>a</p:item><p:item>b</p:item></p:root>";

    private const string Environment =
        "<environment name=\"e\"><namespace prefix=\"p\" uri=\"urn:p\"/><source role=\".\" file=\"doc.xml\"/></environment>";

    private const string UseE = "<environment ref=\"e\"/>";

    private static string CaseXml(string query, string result = "<assert-true/>", string environment = "") =>
        $"<test-case name=\"c1\">{environment}<test>{query}</test><result>{result}</result></test-case>";

    private static Qt3Case Prepare(TempDirectory directory, string setBody, string? catalogEnvironments = null)
    {
        var root = WriteSuite(directory, ("set", setBody));
        File.WriteAllText(Path.Combine(directory.Path, "doc.xml"), Document);
        File.WriteAllText(Path.Combine(directory.Path, "text.txt"), "hello");
        if (catalogEnvironments is not null)
        {
            File.WriteAllText(
                Path.Combine(root, "catalog.xml"),
                $"<catalog xmlns=\"{Catalog}\">{catalogEnvironments}<test-set name=\"set\" file=\"set.xml\"/></catalog>"
            );
        }
        return Qt3CatalogReader.Read(root)[0].Cases[0];
    }

    private static EngineResult Evaluate(string setBody, string? catalogEnvironments = null)
    {
        using var directory = new TempDirectory();
        var testCase = Prepare(directory, setBody, catalogEnvironments);
        return new Qt3Engine(directory.Path).Evaluate(testCase);
    }

    private static string Text(object item) =>
        item switch
        {
            string text => text,
            bool value => value ? "true" : "false",
            XdmItem xdm when xdm.TryGetInteger(out var integer) => integer.ToString(CultureInfo.InvariantCulture),
            _ => item.GetType().Name,
        };

    private const string SchemaFile =
        "<xs:schema xmlns:xs=\"http://www.w3.org/2001/XMLSchema\" targetNamespace=\"urn:s\" xmlns=\"urn:s\" elementFormDefault=\"qualified\">"
        + "<xs:element name=\"r\" type=\"xs:int\"/>"
        + "<xs:simpleType name=\"pos\"><xs:restriction base=\"xs:int\"><xs:minInclusive value=\"1\"/></xs:restriction></xs:simpleType>"
        + "</xs:schema>";

    private static EngineResult EvaluateWithSchema(string source, string query, string validation = "strict")
    {
        using var directory = new TempDirectory();
        var environment =
            "<environment name=\"s\"><schema uri=\"urn:s\" file=\"s.xsd\"/><namespace prefix=\"s\" uri=\"urn:s\"/>"
            + $"<source role=\".\" file=\"s.xml\" validation=\"{validation}\"/></environment>";
        var root = WriteSuite(
            directory,
            ("set", environment + CaseXml(query, environment: "<environment ref=\"s\"/>"))
        );
        File.WriteAllText(Path.Combine(directory.Path, "s.xsd"), SchemaFile);
        File.WriteAllText(Path.Combine(directory.Path, "s.xml"), source);
        return new Qt3Engine(root).Evaluate(Qt3CatalogReader.Read(root)[0].Cases[0]);
    }

    [Test]
    public async Task Evaluate_Xml11Source_UndeclaresThePrefix(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        using var directory = new TempDirectory();
        var root = WriteSuite(
            directory,
            (
                "set",
                "<environment name=\"x\"><source role=\".\" file=\"x.xml\"/></environment>"
                    + CaseXml("count(in-scope-prefixes(/*/*)[. = 'p'])", environment: "<environment ref=\"x\"/>")
            )
        );
        await File.WriteAllTextAsync(
            Path.Combine(directory.Path, "x.xml"),
            "<?xml version=\"1.1\"?><r xmlns:p=\"urn:p\"><c xmlns:p=\"\"/></r>",
            cancellationToken
        );

        var result = new Qt3Engine(root).Evaluate(Qt3CatalogReader.Read(root)[0].Cases[0]);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason);
        await Assert.That(Text(result.Items[0])).IsEqualTo("0");
    }

    [Test]
    public async Task Evaluate_SchemaEnvironmentWithStrictSource_ContextItemIsTyped()
    {
        var result = EvaluateWithSchema("<r xmlns=\"urn:s\">5</r>", "data(/s:r) instance of xs:int");

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason);
        await Assert.That(Text(result.Items[0])).IsEqualTo("true");
    }

    [Test]
    public async Task Evaluate_SchemaEnvironment_RegistersTheSchemaTypes()
    {
        var result = EvaluateWithSchema(
            "<r xmlns=\"urn:s\">5</r>",
            "(\"5\" castable as s:pos, \"0\" castable as s:pos)"
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(result.Items.Count).IsEqualTo(2);
        await Assert.That(Text(result.Items[0])).IsEqualTo("true");
        await Assert.That(Text(result.Items[1])).IsEqualTo("false");
    }

    [Test]
    public async Task Evaluate_SchemaEnvironmentWithInvalidStrictSource_IsNotBound()
    {
        var result = EvaluateWithSchema("<r xmlns=\"urn:s\">five</r>", "1");

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.NotBound);
    }

    [Test]
    public async Task Evaluate_EnvironmentWithSourceAndNamespace_ContextItemIsTheDocument()
    {
        var id = Evaluate(Environment + CaseXml("string(/p:root/@id)", environment: UseE));
        var same = Evaluate(Environment + CaseXml(". is /", environment: UseE));

        await Assert.That(id.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(id.Items.Count).IsEqualTo(1);
        await Assert.That(id.Items[0]).IsEqualTo("7");
        await Assert.That(same.Items.Count).IsEqualTo(1);
        await Assert.That(Text(same.Items[0])).IsEqualTo("true");
    }

    [Test]
    public async Task Evaluate_EnvironmentFromTheCatalog_IsFoundByReference()
    {
        var result = Evaluate(CaseXml("count(/p:root/p:item)", environment: UseE), Environment);

        await Assert.That(result.Items.Count).IsEqualTo(1);
        await Assert.That(Text(result.Items[0])).IsEqualTo("2");
    }

    [Test]
    public async Task Evaluate_EnvironmentDefinedInTheCase_IsUsed()
    {
        var inline =
            "<environment><namespace prefix=\"p\" uri=\"urn:p\"/><source role=\".\" file=\"doc.xml\"/></environment>";

        var result = Evaluate(CaseXml("string(/p:root/p:item[2])", environment: inline));

        await Assert.That(result.Items[0]).IsEqualTo("b");
    }

    [Test]
    public async Task Evaluate_SourceWithVariableRole_BindsTheDocumentToTheVariable()
    {
        var environment =
            "<environment name=\"v\"><namespace prefix=\"p\" uri=\"urn:p\"/><source role=\"$doc\" file=\"doc.xml\"/></environment>";

        var result = Evaluate(
            environment + CaseXml("string($doc/p:root/@id)", environment: "<environment ref=\"v\"/>")
        );

        await Assert.That(result.Items[0]).IsEqualTo("7");
    }

    [Test]
    public async Task Evaluate_SourceWithVariableRole_LeavesNoContextItem()
    {
        var environment = "<environment name=\"v\"><source role=\"$doc\" file=\"doc.xml\"/></environment>";

        var result = Evaluate(environment + CaseXml(".", environment: "<environment ref=\"v\"/>"));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "XPDY0002"));
    }

    [Test]
    public async Task Evaluate_ParamWithSelect_BindsTheValue()
    {
        var environment =
            "<environment name=\"v\"><param name=\"n\" select=\"2 + 3\" declared=\"true\"/></environment>";
        var testCase = CaseXml("$n * 2", "<assert-eq>10</assert-eq>", "<environment ref=\"v\"/>");

        using var directory = new TempDirectory();
        var read = Prepare(directory, environment + testCase);
        var result = Qt3Runner.Run(read, new Qt3Engine(directory.Path));

        await Assert.That(result.Outcome).IsEqualTo(CaseOutcome.Pass);
    }

    [Test]
    public async Task Evaluate_WithoutEnvironment_HasNoContextItem()
    {
        var result = Evaluate(CaseXml("."));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "XPDY0002"));
    }

    [Test]
    [Arguments("1 +", "XPST0003")]
    [Arguments("1 div 0", "FOAR0001")]
    [Arguments("nosuch:f()", "XPST0081")]
    [Arguments("nosuch()", "XPST0017")]
    [Arguments("$undeclared", "XPST0008")]
    public async Task Evaluate_QueryThatFails_ReturnsTheErrorCode(string query, string code)
    {
        var result = Evaluate(CaseXml(query));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, code));
    }

    [Test]
    public async Task Evaluate_PredeclaredPrefixes_AreBound()
    {
        var result = Evaluate(CaseXml("xs:integer('4') + fn:count((1, 2))"));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(Text(result.Items[0])).IsEqualTo("6");
    }

    [Test]
    public async Task Evaluate_Items_AreBooleanStringOrXdmItem()
    {
        var result = Evaluate(CaseXml("(true(), 'a', 1, 2.5e0)"));

        await Assert.That(result.Items.Count).IsEqualTo(4);
        await Assert.That(Text(result.Items[0])).IsEqualTo("true");
        await Assert.That(result.Items[1]).IsEqualTo("a");
        await Assert.That(result.Items[2]).IsTypeOf<XdmItem>();
        await Assert.That(result.Items[3]).IsTypeOf<XdmItem>();
    }

    [Test]
    public async Task Evaluate_ResultVariable_IsBoundToTheGivenItems()
    {
        using var directory = new TempDirectory();
        var read = Prepare(directory, CaseXml("1"));
        var engine = new Qt3Engine(directory.Path);
        var first = engine.Evaluate(read);

        var count = engine.Evaluate(
            read with
            {
                Query = "count($result)",
                ResultVariable = [.. first.Items, "b", true],
            }
        );

        await Assert.That(Text(count.Items[0])).IsEqualTo("3");
    }

    [Test]
    public async Task Evaluate_SourceWithUri_LoadsTheDocumentUnderThatUri()
    {
        var environment =
            "<environment name=\"u\"><source role=\".\" file=\"doc.xml\" uri=\"http://example.com/doc.xml\"/></environment>";

        var result = Evaluate(environment + CaseXml("string(base-uri(/))", environment: "<environment ref=\"u\"/>"));

        await Assert.That(result.Items[0]).IsEqualTo("http://example.com/doc.xml");
    }

    [Test]
    public async Task Evaluate_SourceWithoutUri_HasItsFileUriAsDocumentUriAndIsAvailable()
    {
        var result = Evaluate(
            CaseXml(
                "(doc-available(document-uri(/)), ends-with(document-uri(/), '/doc.xml'))",
                environment: "<environment ref=\"e\"/>"
            ),
            Environment
        );

        await Assert.That(Text(result.Items[0])).IsEqualTo("true");
        await Assert.That(Text(result.Items[1])).IsEqualTo("true");
    }

    [Test]
    public async Task Evaluate_DocOfASourceUri_ReturnsTheSourceDocument()
    {
        var environment =
            "<environment name=\"u\"><source role=\"$d\" file=\"doc.xml\" uri=\"http://example.com/doc.xml\"/></environment>";

        var result = Evaluate(
            environment
                + CaseXml("count(doc('http://example.com/doc.xml')//*)", environment: "<environment ref=\"u\"/>")
        );

        await Assert.That(Text(result.Items[0])).IsEqualTo("3");
    }

    [Test]
    public async Task Evaluate_DocAvailableOfASourceUri_IsTrueAndFalseForAnUnknownUri()
    {
        var environment =
            "<environment name=\"u\"><source role=\"$d\" file=\"doc.xml\" uri=\"http://example.com/doc.xml\"/></environment>";

        var result = Evaluate(
            environment
                + CaseXml(
                    "(doc-available('http://example.com/doc.xml'), doc-available('http://example.com/other.xml'))",
                    environment: "<environment ref=\"u\"/>"
                )
        );

        await Assert.That(Text(result.Items[0])).IsEqualTo("true");
        await Assert.That(Text(result.Items[1])).IsEqualTo("false");
    }

    [Test]
    public async Task Evaluate_DocOfARelativeSourceUri_IsResolvedAgainstTheStaticBaseUri()
    {
        var environment =
            "<environment name=\"b\"><static-base-uri uri=\"http://example.com/base/\"/><source role=\"$d\" file=\"doc.xml\" uri=\"sub/doc.xml\"/></environment>";

        var result = Evaluate(
            environment
                + CaseXml(
                    "count(doc('http://example.com/base/sub/doc.xml')//*)",
                    environment: "<environment ref=\"b\"/>"
                )
        );

        await Assert.That(Text(result.Items[0])).IsEqualTo("3");
    }

    private static EngineResult EvaluateParseXmlCase(string query)
    {
        using var directory = new TempDirectory();
        var root = WriteSuite(directory, ("fn-parse-xml", CaseXml(System.Security.SecurityElement.Escape(query))));
        _ = Directory.CreateDirectory(Path.Combine(directory.Path, "parse-xml"));
        File.WriteAllText(Path.Combine(directory.Path, "parse-xml", "foo.entity"), "<bar>baz</bar>");
        return new Qt3Engine(root, XPathVersion.V30).Evaluate(Qt3CatalogReader.Read(root)[0].Cases[0]);
    }

    [Test]
    public async Task Evaluate_ParseXmlTestSet_BaseUriOfTheParsedDocumentIsTheStaticBaseUri()
    {
        var result = EvaluateParseXmlCase("base-uri(parse-xml(\"<a>foo</a>\")) eq static-base-uri()");

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason + result.ErrorCode);
        await Assert.That(Text(result.Items[0])).IsEqualTo("true");
    }

    [Test]
    public async Task Evaluate_ParseXmlTestSet_ExternalEntityIsResolvedAgainstTheStaticBaseUri()
    {
        var result = EvaluateParseXmlCase(
            "string(parse-xml(\"<!DOCTYPE a [<!ELEMENT a ANY><!ENTITY foo SYSTEM 'parse-xml/foo.entity'>]><a>&foo;</a>\"))"
        );

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason + result.ErrorCode);
        await Assert.That(Text(result.Items[0])).IsEqualTo("baz");
    }

    [Test]
    public async Task Evaluate_DocOfARelativeUri_WithoutStaticBaseUri_ResolvesAgainstTheCaseFolder()
    {
        var environment =
            "<environment name=\"b\"><source role=\"$d\" file=\"doc.xml\" uri=\"doc.xml\"/></environment>";

        var result = Evaluate(
            environment + CaseXml("count(doc('doc.xml')//*)", environment: "<environment ref=\"b\"/>")
        );

        await Assert.That(Text(result.Items[0])).IsEqualTo("3");
    }

    private static EngineResult EvaluateEntitySource(string entityUri)
    {
        using var directory = new TempDirectory();
        var environment = "<environment name=\"e\"><source role=\".\" file=\"entity.xml\"/></environment>";
        var root = WriteSuite(
            directory,
            ("set", environment + CaseXml("string(.)", environment: "<environment ref=\"e\"/>"))
        );
        File.WriteAllText(
            Path.Combine(directory.Path, "entity.xml"),
            $"<!DOCTYPE doc [<!ENTITY ext SYSTEM '{entityUri}'>]><doc>Hello, &ext;!</doc>"
        );
        File.WriteAllText(Path.Combine(directory.Path, "world.txt"), "world");
        return new Qt3Engine(root, XPathVersion.V40).Evaluate(Qt3CatalogReader.Read(root)[0].Cases[0]);
    }

    [Test]
    public async Task Evaluate_SourceWithAnExternalEntity_ReadsTheEntityFromTheFolderOfTheSource()
    {
        var result = EvaluateEntitySource("world.txt");

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value).Because(result.Reason + result.ErrorCode);
        await Assert.That(Text(result.Items[0])).IsEqualTo("Hello, world!");
    }

    [Test]
    public async Task Evaluate_SourceWithAnExternalEntityOutsideTheFolder_DoesNotLoad()
    {
        var result = EvaluateEntitySource("../outside.txt");

        await Assert.That(result.Kind).IsNotEqualTo(EngineResultKind.Value);
    }

    [Test]
    public async Task Read_Resource_KeepsFileAndUri()
    {
        var read = Qt3EnvironmentReader.Read(
            XElement.Parse(
                $"<environment xmlns=\"{Catalog}\"><resource file=\"a/t.txt\" uri=\"http://example.com/t.txt\" encoding=\"utf-8\"/></environment>"
            ),
            "/suite"
        );

        await Assert.That(read.Resources).HasSingleItem();
        await Assert.That(read.Resources[0].Uri).IsEqualTo("http://example.com/t.txt");
        await Assert.That(read.Resources[0].File).IsEqualTo(Path.GetFullPath("/suite/a/t.txt"));
    }

    [Test]
    public async Task Read_PrefixedParam_UsesTheNamespaceDeclaredOnTheElement()
    {
        var read = Qt3EnvironmentReader.Read(
            XElement.Parse(
                $"<environment xmlns=\"{Catalog}\"><param name=\"t:x\" xmlns:t=\"urn:t\" select=\"2\"/><param name=\"u:y\"/></environment>"
            ),
            "."
        );

        await Assert.That(read.Params[0].Name).IsEqualTo("Q{urn:t}x");
        await Assert.That(read.Params[1].Name).IsEqualTo("u:y");
    }

    [Test]
    public async Task Read_DecimalFormat_KeepsNameAndTheGivenProperties()
    {
        var read = Qt3EnvironmentReader.Read(
            XElement.Parse(
                $"<environment xmlns=\"{Catalog}\"><decimal-format name=\"ch\" decimal-separator=\"x\"/><decimal-format exponent-separator=\"E\"/></environment>"
            ),
            "."
        );

        await Assert.That(read.DecimalFormats.Count).IsEqualTo(2);
        await Assert.That(read.DecimalFormats[0].Name).IsEqualTo("ch");
        await Assert.That(read.DecimalFormats[0].Format.DecimalSeparator).IsEqualTo("x");
        await Assert.That(read.DecimalFormats[0].Format.GroupingSeparator).IsEqualTo(",");
        await Assert.That(read.DecimalFormats[1].Name).IsNull();
        await Assert.That(read.DecimalFormats[1].Format.ExponentSeparator).IsEqualTo("E");
    }

    [Test]
    public async Task Evaluate_NamedDecimalFormatOfTheEnvironment_IsUsedByFormatNumber()
    {
        using var directory = new TempDirectory();
        var testCase = Prepare(
            directory,
            "<environment name=\"e\"><decimal-format name=\"fortran\" exponent-separator=\"E\"/></environment>"
                + CaseXml("format-number(0.234, '0.0E0', 'fortran')", environment: UseE)
        );

        var result = new Qt3Engine(directory.Path, XPathVersion.V31).Evaluate(testCase);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(result.Items[0]).IsEqualTo("2.3E-1");
    }

    [Test]
    public async Task Read_Collection_KeepsUriAndSources()
    {
        var read = Qt3EnvironmentReader.Read(
            XElement.Parse(
                $"<environment xmlns=\"{Catalog}\"><collection uri=\"\"><source file=\"a.xml\"/></collection><collection uri=\"urn:c\"><source file=\"b.xml\" uri=\"urn:b\"/><query>1 to 3</query></collection></environment>"
            ),
            "/suite"
        );

        await Assert.That(read.Collections.Count).IsEqualTo(2);
        await Assert.That(read.Collections[0].Uri).IsEqualTo(string.Empty);
        await Assert.That(read.Collections[0].Sources[0].File).IsEqualTo(Path.GetFullPath("/suite/a.xml"));
        await Assert.That(read.Collections[1].Uri).IsEqualTo("urn:c");
        await Assert.That(read.Collections[1].Sources[0].DocumentUri).IsEqualTo("urn:b");
        await Assert.That(read.Sources).IsEmpty();
    }

    [Test]
    [Arguments("count(collection())", "2")]
    [Arguments("count(collection(()))", "2")]
    [Arguments("count(uri-collection())", "2")]
    [Arguments("count(collection() | collection(()))", "2")]
    [Arguments("count(collection('http://example.com/named'))", "1")]
    [Arguments("count(uri-collection('http://example.com/named'))", "1")]
    [Arguments("count(collection('named'))", "1")]
    public async Task Evaluate_CollectionsOfTheEnvironment_AreServed(string query, string expected)
    {
        using var directory = new TempDirectory();
        var testCase = Prepare(
            directory,
            "<environment name=\"e\"><static-base-uri uri=\"http://example.com/\"/><collection uri=\"\"><source file=\"doc.xml\"/><source file=\"doc.xml\" uri=\"urn:other\"/></collection><collection uri=\"http://example.com/named\"><source file=\"doc.xml\"/></collection></environment>"
                + CaseXml(query, environment: UseE)
        );

        var result = new Qt3Engine(directory.Path, XPathVersion.V31).Evaluate(testCase);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(Text(result.Items[0])).IsEqualTo(expected);
    }

    [Test]
    public async Task Evaluate_DirectoryAsCollectionUri_ServesTheFilesInOrder(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var directory = new TempDirectory();
        var testCase = Prepare(
            directory,
            $"<test-case name=\"c1\">{Dependency("feature", "directory-as-collection-uri")}<test>string-join(collection('col/')/*/string(), ',')</test><result><assert-eq>'1,2,3'</assert-eq></result></test-case>"
        );
        _ = Directory.CreateDirectory(Path.Combine(directory.Path, "col"));
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "col", "b.xml"), "<n>2</n>", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "col", "c.xml"), "<n>3</n>", cancellationToken);
        await File.WriteAllTextAsync(Path.Combine(directory.Path, "col", "a.xml"), "<n>1</n>", cancellationToken);

        var result = new Qt3Engine(directory.Path, XPathVersion.V31).Evaluate(testCase);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(Text(result.Items[0])).IsEqualTo("1,2,3");
    }

    [Test]
    public async Task Evaluate_DirectoryUriWithoutTheFeature_RaisesFODC0002()
    {
        using var directory = new TempDirectory();
        var testCase = Prepare(directory, CaseXml("collection('col/')"));
        _ = Directory.CreateDirectory(Path.Combine(directory.Path, "col"));

        var result = new Qt3Engine(directory.Path, XPathVersion.V31).Evaluate(testCase);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
    }

    [Test]
    [Arguments("collection('urn:unknown')")]
    [Arguments("collection()")]
    public async Task Evaluate_CollectionNotDeclared_RaisesFODC0002(string query)
    {
        using var directory = new TempDirectory();
        var testCase = Prepare(
            directory,
            "<environment name=\"e\"><collection uri=\"http://example.com/named\"><source file=\"doc.xml\"/></collection></environment>"
                + CaseXml(query, environment: UseE)
        );

        var result = new Qt3Engine(directory.Path, XPathVersion.V31).Evaluate(testCase);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Error);
        await Assert.That(result.ErrorCode).IsEqualTo(new QName(QName.ErrorNamespace, "FODC0002"));
    }

    [Test]
    public async Task Evaluate_UnnamedDecimalFormatOfTheEnvironment_IsUsedByFormatNumber()
    {
        using var directory = new TempDirectory();
        var testCase = Prepare(
            directory,
            "<environment name=\"e\"><decimal-format NaN=\"non-numeric\"/></environment>"
                + CaseXml("format-number(number('foo'), '#')", environment: UseE)
        );

        var result = new Qt3Engine(directory.Path, XPathVersion.V31).Evaluate(testCase);

        await Assert.That(result.Items[0]).IsEqualTo("non-numeric");
    }

    [Test]
    public async Task Read_DecimalFormatName_IsBoundByTheNamespacesInScopeAtTheElement()
    {
        var read = Qt3EnvironmentReader.Read(
            XElement.Parse(
                $"<environment xmlns=\"{Catalog}\"><decimal-format xmlns:a=\"urn:a\" name=\"a:one\"/><decimal-format name=\"two\"/></environment>"
            ),
            "."
        );

        await Assert.That(read.DecimalFormats[0].Name).IsEqualTo("Q{urn:a}one");
        await Assert.That(read.DecimalFormats[1].Name).IsEqualTo("two");
    }

    [Test]
    public async Task Evaluate_CaseWithTheCompatibilityFeature_RunsInCompatibilityMode()
    {
        using var directory = new TempDirectory();
        var testCase = Prepare(
            directory,
            "<environment name=\"e\"/>"
                + CaseXml(
                    "format-number('foo', '#')",
                    environment: UseE + "<dependency type=\"feature\" value=\"xpath-1.0-compatibility\"/>"
                )
        );

        var result = new Qt3Engine(directory.Path, XPathVersion.V30).Evaluate(testCase);

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.Value);
        await Assert.That(result.Items[0]).IsEqualTo("NaN");
    }

    [Test]
    public async Task Read_StaticBaseUri_IsKeptExceptForUndefined()
    {
        var given = Qt3EnvironmentReader.Read(
            XElement.Parse(
                $"<environment xmlns=\"{Catalog}\"><static-base-uri uri=\"http://example.com/base/\"/></environment>"
            ),
            "."
        );
        var undefined = Qt3EnvironmentReader.Read(
            XElement.Parse($"<environment xmlns=\"{Catalog}\"><static-base-uri uri=\"#UNDEFINED\"/></environment>"),
            "."
        );
        var absent = Qt3EnvironmentReader.Read(XElement.Parse($"<environment xmlns=\"{Catalog}\"/>"), ".");

        await Assert.That(given.StaticBaseUri).IsEqualTo("http://example.com/base/");
        await Assert.That(undefined.StaticBaseUri).IsNull();
        await Assert.That(absent.StaticBaseUri).IsNull();
    }

    [Test]
    public async Task Evaluate_QueryInAFile_IsRead(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        using var directory = new TempDirectory();
        var read = Prepare(directory, CaseXml("0"));
        var file = Path.Combine(directory.Path, "query.xq");
        await File.WriteAllTextAsync(file, "40 + 2", cancellationToken);

        var result = new Qt3Engine(directory.Path).Evaluate(read with { Query = string.Empty, QueryFile = file });

        await Assert.That(Text(result.Items[0])).IsEqualTo("42");
    }

    [Test]
    public async Task Evaluate_SourceFileMissing_IsNotAnErrorResult()
    {
        var environment = "<environment name=\"m\"><source role=\".\" file=\"missing.xml\"/></environment>";

        var result = Evaluate(environment + CaseXml("1", "<error code=\"*\"/>", "<environment ref=\"m\"/>"));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.NotBound);
        await Assert.That(result.Reason).Contains("source document");
    }

    [Test]
    public async Task Evaluate_EvaluationLimitExceeded_IsNotBoundBecauseOfTheLimit()
    {
        var result = Evaluate(CaseXml("count(1 to 10000000000000)"));

        await Assert.That(result.Kind).IsEqualTo(EngineResultKind.NotBound);
        await Assert.That(result.Reason).Contains("limit");
    }

    [Test]
    public async Task Run_EvaluationLimitExceeded_FailsEvenWhereAnyErrorIsExpected()
    {
        using var directory = new TempDirectory();
        var read = Prepare(directory, CaseXml("count(1 to 10000000000000)", "<error code=\"*\"/>"));

        var result = Qt3Runner.Run(read, new Qt3Engine(directory.Path));

        await Assert.That(result.Outcome).IsEqualTo(CaseOutcome.Fail);
    }

    [Test]
    public async Task Run_RangeSizeBreachWithAnyOfNamingXPDY0130_Passes()
    {
        using var directory = new TempDirectory();
        var read = Prepare(
            directory,
            CaseXml("count(1 to 10000000000000)", "<any-of><error code=\"XPDY0130\"/><assert-eq>1</assert-eq></any-of>")
        );

        var result = Qt3Runner.Run(read, new Qt3Engine(directory.Path));

        await Assert.That(result.Outcome).IsEqualTo(CaseOutcome.Pass);
    }

    [Test]
    public async Task Run_RangeSizeBreachWithAnyOfNamingAnotherCode_Fails()
    {
        using var directory = new TempDirectory();
        var read = Prepare(
            directory,
            CaseXml("count(1 to 10000000000000)", "<any-of><error code=\"FORG0001\"/><assert-eq>1</assert-eq></any-of>")
        );

        var result = Qt3Runner.Run(read, new Qt3Engine(directory.Path));

        await Assert.That(result.Outcome).IsEqualTo(CaseOutcome.Fail);
    }

    [Test]
    public async Task Run_Xpath40AssertOfASingleResultItem_StartsAtTheContextItem()
    {
        using var directory = new TempDirectory();
        var read = Prepare(directory, CaseXml("map { 'a': 1 }", "<assert>?a = 1</assert>"));

        var result = Qt3Runner.Run(read, new Qt3Engine(directory.Path, XPathVersion.V40));

        await Assert.That(result.Outcome).IsEqualTo(CaseOutcome.Pass).Because(result.Reason);
    }

    [Test]
    public async Task Run_Xpath40AssertOfAResultSequence_HasNoContextItem()
    {
        using var directory = new TempDirectory();
        var read = Prepare(directory, CaseXml("(1, 2)", "<assert>. = 1</assert>"));

        var result = Qt3Runner.Run(read, new Qt3Engine(directory.Path, XPathVersion.V40));

        await Assert.That(result.Outcome).IsEqualTo(CaseOutcome.Fail);
    }

    [Test]
    public async Task Run_Xpath40AssertOfASingleResultItem_KeepsTheContextItemOfTheEnvironment()
    {
        using var directory = new TempDirectory();
        var read = Prepare(directory, Environment + CaseXml("1", "<assert>exists(/p:root)</assert>", UseE));

        var result = Qt3Runner.Run(read, new Qt3Engine(directory.Path, XPathVersion.V40));

        await Assert.That(result.Outcome).IsEqualTo(CaseOutcome.Pass).Because(result.Reason);
    }

    [Test]
    public async Task Run_Xpath20AssertOfASingleResultItem_StaysWithoutAContextItem()
    {
        using var directory = new TempDirectory();
        var read = Prepare(directory, CaseXml("1", "<assert>. = 1</assert>"));

        var result = Qt3Runner.Run(read, new Qt3Engine(directory.Path));

        await Assert.That(result.Outcome).IsEqualTo(CaseOutcome.Fail);
    }
}
