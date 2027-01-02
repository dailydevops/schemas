namespace NetEvolve.Schemas.XQuery.Tests.Integration.Qt4;

using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.XPath.Tests.Integration.Qt3.Runner;
using NetEvolve.Schemas.XQuery.Api;
using NetEvolve.Schemas.XQuery.Tests.Integration.Qt3.Engine;

/// <summary>
/// What the XQuery 4.0 run serves to a case and what it denies, on a hand-written catalog below a temporary directory (the suite root); nothing is
/// read outside that directory and no network is used. The suite root sits in a sub directory of the temporary directory, so a file next to it is
/// outside the suite.
/// </summary>
public class Qt4Xq40RunnerPolicyTests
{
    private const string FileNamespace = "http://expath.org/ns/file";
    private const string FileEnvironment =
        $"<environment name=\"EXPath-file\"><namespace prefix=\"file\" uri=\"{FileNamespace}\"/><sandpit path=\"sandpit\"/></environment>";

    private sealed record Setup(
        string Query,
        string Result,
        string TestSet = "set",
        string Environment = "",
        string EnvironmentRef = "",
        string CaseElements = "",
        string? TestElement = null
    )
    {
        public Action<string, string>? Prepare { get; init; }

        // Runs after the case, before the temporary directory goes; it gets the suite root.
        public Action<string>? After { get; init; }
    }

    // The action gets the suite root and the directory that holds it; the files it writes there are the fixtures of the case.
    private static CaseOutcome Run(Setup setup, XQueryVersion level)
    {
        using var directory = new TempDirectory();
        var root = Directory.CreateDirectory(Path.Combine(directory.Path, "suite")).FullName;
        setup.Prepare?.Invoke(root, directory.Path);
        var reference =
            setup.EnvironmentRef.Length == 0 ? string.Empty : $"<environment ref=\"{setup.EnvironmentRef}\"/>";
        File.WriteAllText(
            Path.Combine(root, $"{setup.TestSet}.xml"),
            $"""
            <test-set xmlns="http://www.w3.org/2010/09/qt-fots-catalog" name="{setup.TestSet}">{setup.Environment}
            <test-case name="c1">{reference}{setup.CaseElements}{setup.TestElement
                ?? $"<test><![CDATA[{setup.Query}]]></test>"}<result>{setup.Result}</result></test-case>
            </test-set>
            """
        );
        File.WriteAllText(
            Path.Combine(root, "catalog.xml"),
            $"<catalog xmlns=\"http://www.w3.org/2010/09/qt-fots-catalog\"><test-set name=\"{setup.TestSet}\" file=\"{setup.TestSet}.xml\"/></catalog>"
        );

        var testCase = Qt3CatalogReader.Read(root)[0].Cases[0];
        var result = Qt3Runner.Run(testCase, new Qt3Xq10Engine(root, level));
        setup.After?.Invoke(root);

        // The reason of a failure is in the output of the test.
        Console.WriteLine(result.Reason);
        return result.Outcome;
    }

    // #3576: the context item of an assertion

    [Test]
    [Arguments(XQueryVersion.V40, CaseOutcome.Pass)]
    [Arguments(XQueryVersion.V31, CaseOutcome.Fail)]
    public async Task Evaluate_SingleAtomicResult_IsTheContextItemOfAnAssertionUnderV40(
        XQueryVersion level,
        CaseOutcome outcome
    ) => await Assert.That(Run(new Setup("1", "<assert>. = 1</assert>"), level)).IsEqualTo(outcome);

    [Test]
    public async Task Evaluate_SingleMapResult_IsTheContextItemOfAnAssertionUnderV40() =>
        await Assert
            .That(Run(new Setup("map { 'a': 1 }", "<assert>?a = 1</assert>"), XQueryVersion.V40))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_SequenceResult_LeavesTheContextItemOfAnAssertionAbsent() =>
        await Assert
            .That(Run(new Setup("(1, 2)", "<assert>. = 1</assert>"), XQueryVersion.V40))
            .IsEqualTo(CaseOutcome.Fail);

    [Test]
    public async Task Evaluate_EnvironmentWithContextItem_KeepsItAsTheContextItemOfAnAssertion() =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "1",
                        "<assert>name(/*) = 'doc'</assert>",
                        Environment: "<environment name=\"e\"><source role=\".\" file=\"doc.xml\"/></environment>",
                        EnvironmentRef: "e"
                    )
                    {
                        Prepare = (root, _) => File.WriteAllText(Path.Combine(root, "doc.xml"), "<doc/>"),
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    // #3578: the expression of an assertion is an XPath 4.0 expression

    [Test]
    [Arguments(XQueryVersion.V40, CaseOutcome.Pass)]
    [Arguments(XQueryVersion.V31, CaseOutcome.Fail)]
    public async Task Evaluate_QNameLiteralAssertion_IsAcceptedUnderV40(XQueryVersion level, CaseOutcome outcome) =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "fn:QName('http://www.example.com/example', 'person')",
                        "<assert-deep-eq>#Q{http://www.example.com/example}person</assert-deep-eq>"
                    ),
                    level
                )
            )
            .IsEqualTo(outcome);

    [Test]
    public async Task Evaluate_PrefixedQNameLiteralAssertion_IsAcceptedUnderV40() =>
        await Assert
            .That(
                Run(
                    new Setup("fn:atomic-type-annotation(23)?name", "<assert-deep-eq>#xs:integer</assert-deep-eq>"),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    // #3573: the resources of a test set

    [Test]
    [Arguments(XQueryVersion.V40, CaseOutcome.Pass)]
    public async Task Evaluate_FileBelowTheTestSet_IsServedUnderV40(XQueryVersion level, CaseOutcome outcome) =>
        await Assert
            .That(
                Run(
                    new Setup("unparsed-text('data/a.txt')", "<assert-eq>'abc'</assert-eq>", "fn-unparsed-text")
                    {
                        Prepare = (root, _) =>
                        {
                            var data = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
                            File.WriteAllText(Path.Combine(data, "a.txt"), "abc");
                        },
                    },
                    level
                )
            )
            .IsEqualTo(outcome);

    [Test]
    public async Task Evaluate_QueryFile_ResolvesRelativeReferencesAgainstTheQueryFile() =>
        await Assert
            .That(
                Run(
                    new Setup(string.Empty, "<assert-eq>'abc'</assert-eq>", "fn-unparsed-text")
                    {
                        TestElement = "<test file=\"app/q.xq\"/>",
                        Prepare = (root, _) =>
                        {
                            var app = Directory.CreateDirectory(Path.Combine(root, "app")).FullName;
                            File.WriteAllText(Path.Combine(app, "q.xq"), "unparsed-text('a.txt')");
                            File.WriteAllText(Path.Combine(app, "a.txt"), "abc");
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_QueryFile_StillDeniesAFileOutsideTheSuite() =>
        await Assert
            .That(
                Run(
                    new Setup(string.Empty, "<error code=\"FOUT1170\"/>", "fn-unparsed-text")
                    {
                        TestElement = "<test file=\"app/q.xq\"/>",
                        Prepare = (root, parent) =>
                        {
                            var app = Directory.CreateDirectory(Path.Combine(root, "app")).FullName;
                            File.WriteAllText(Path.Combine(app, "q.xq"), "unparsed-text('../../outside.txt')");
                            File.WriteAllText(Path.Combine(parent, "outside.txt"), "abc");
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_CatalogCheck_ReadsMoreFilesThanTheDefaultLimitOfResources() =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "count(for $i in 1 to 1500 return unparsed-binary(resolve-uri('f' || $i || '.bin')))",
                        "<assert-eq>1500</assert-eq>",
                        "app-CatalogCheck"
                    )
                    {
                        Prepare = (root, _) =>
                        {
                            for (var i = 1; i <= 1500; i++)
                            {
                                File.WriteAllText(Path.Combine(root, $"f{i}.bin"), "x");
                            }
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_OtherTestSet_KeepsTheDefaultLimitOfResources() =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "count(for $i in 1 to 1500 return try { unparsed-binary(resolve-uri('f' || $i || '.bin')) } catch * { () })",
                        "<assert>. lt 1500</assert>",
                        "fn-unparsed-binary"
                    )
                    {
                        Prepare = (root, _) =>
                        {
                            for (var i = 1; i <= 1500; i++)
                            {
                                File.WriteAllText(Path.Combine(root, $"f{i}.bin"), "x");
                            }
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_UndefinedStaticBaseUri_KeepsRelativeReferencesUnresolved() =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "unparsed-text('data/a.txt')",
                        "<error code=\"FOUT1170\"/>",
                        "fn-unparsed-text",
                        "<environment name=\"e\"><static-base-uri uri=\"#UNDEFINED\"/></environment>",
                        "e"
                    )
                    {
                        Prepare = (root, _) =>
                        {
                            var data = Directory.CreateDirectory(Path.Combine(root, "data")).FullName;
                            File.WriteAllText(Path.Combine(data, "a.txt"), "abc");
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_ConstructorInAnAssertion_StaysWithTheQueryCompiler() =>
        await Assert
            .That(
                Run(new Setup("<a>x</a>", "<assert-deep-eq><![CDATA[<a>x</a>]]></assert-deep-eq>"), XQueryVersion.V40)
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_FileOutsideTheSuite_IsNotServed()
    {
        var outcome = Run(
            new Setup("unparsed-text('../outside.txt')", "<error code=\"FOUT1170\"/>", "fn-unparsed-text")
            {
                Prepare = (_, parent) => File.WriteAllText(Path.Combine(parent, "outside.txt"), "secret"),
            },
            XQueryVersion.V40
        );

        await Assert.That(outcome).IsEqualTo(CaseOutcome.Pass);
    }

    [Test]
    public async Task Evaluate_FileUriOutsideTheSuite_IsNotServed()
    {
        string? target = null;
        var outcome = Run(
            new Setup("unparsed-text(unparsed-text('target.txt'))", "<error code=\"FOUT1170\"/>", "fn-unparsed-text")
            {
                Prepare = (root, parent) =>
                {
                    var secret = Path.Combine(parent, "outside.txt");
                    File.WriteAllText(secret, "secret");
                    target = new Uri(secret).AbsoluteUri;
                    File.WriteAllText(Path.Combine(root, "target.txt"), target);
                },
            },
            XQueryVersion.V40
        );

        await Assert.That(target).IsNotNull();
        await Assert.That(outcome).IsEqualTo(CaseOutcome.Pass);
    }

    // #3574: the file module reads and writes a copy of the sandpit, and only the cases of the file test sets get it

    private static Setup FileCase(string query, string result, string testSet = "file-write") =>
        new(query, result, testSet, FileEnvironment, "EXPath-file")
        {
            Prepare = (root, _) =>
            {
                var sandpit = Directory.CreateDirectory(Path.Combine(root, "sandpit")).FullName;
                File.WriteAllText(Path.Combine(sandpit, "test.txt"), "abcd");
            },
        };

    [Test]
    public async Task Evaluate_FileTestSet_ReadsTheSandpitCopy() =>
        await Assert
            .That(Run(FileCase("file:read-text('test.txt')", "<assert-eq>'abcd'</assert-eq>"), XQueryVersion.V40))
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_FileTestSet_WritesTheCopyAndLeavesTheSandpitOfTheSuiteAlone()
    {
        string? fixture = null;
        var setup = FileCase(
            "file:write-text('test.txt', 'changed'), file:read-text('test.txt')",
            "<assert-eq>'changed'</assert-eq>"
        ) with
        {
            After = root => fixture = File.ReadAllText(Path.Combine(root, "sandpit", "test.txt")),
        };

        await Assert.That(Run(setup, XQueryVersion.V40)).IsEqualTo(CaseOutcome.Pass);
        await Assert.That(fixture).IsEqualTo("abcd");
    }

    [Test]
    public async Task Evaluate_FileTestSet_GivesTheAssertionTheSameCopyAsTheQuery() =>
        await Assert
            .That(
                Run(
                    FileCase("file:write-text('new.txt', 'x')", "<assert>file:read-text('new.txt') = 'x'</assert>"),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_FileTestSet_GrantsTheExtendedFunctionsInsideTheCopy() =>
        await Assert
            .That(
                Run(
                    FileCase(
                        "file:write('w.xml', <a>1</a>), file:delete('w.xml', true()), file:write('w.xml', <a>2</a>), file:read-text('w.xml')",
                        "<assert-string-value><![CDATA[<a>2</a>]]></assert-string-value>"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_FileTestSet_DeniesTheExtendedFunctionsOutsideTheCopy() =>
        await Assert
            .That(
                Run(
                    FileCase(
                        "file:write('../outside.xml', <a/>)",
                        $"<error code=\"Q{{{FileNamespace}}}access-denied\"/>"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_OtherTestSet_KeepsTheExtendedFunctionsDenied() =>
        await Assert
            .That(
                Run(
                    FileCase(
                        "file:write('w.xml', <a/>)",
                        $"<error code=\"Q{{{FileNamespace}}}access-denied\"/>",
                        "fn-other"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_FileTestSet_DeniesAPathOutsideTheCopy() =>
        await Assert
            .That(
                Run(
                    FileCase(
                        "file:read-text('../outside.txt')",
                        $"<error code=\"Q{{{FileNamespace}}}access-denied\"/>"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_FileTestSet_DeniesTheSuiteItself() =>
        await Assert
            .That(
                Run(
                    FileCase(
                        "file:read-text('../catalog.xml')",
                        $"<error code=\"Q{{{FileNamespace}}}access-denied\"/>"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_OtherTestSet_KeepsFileAccessDenied() =>
        await Assert
            .That(
                Run(
                    FileCase(
                        "file:read-text('test.txt')",
                        $"<error code=\"Q{{{FileNamespace}}}access-denied\"/>",
                        "fn-other"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    // #3577: the layout white space of the expected XML of assert-xml

    [Test]
    [Arguments(XQueryVersion.V40)]
    [Arguments(XQueryVersion.V31)]
    public async Task Evaluate_AssertXmlWithLayoutWhiteSpace_IsComparedWithoutItAtEveryLevel(XQueryVersion level) =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "<a><b/><c>x</c></a>",
                        "<assert-xml><![CDATA[<a>\n   <b/>\n   <c>x</c>\n</a>\n   ]]></assert-xml>"
                    ),
                    level
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    [Arguments("<a/>", "<a> </a>")]
    [Arguments("<a>x</a>", "<a> x </a>")]
    [Arguments("<a><b/></a>", "<a><b/> </a><b/>")]
    public async Task Evaluate_AssertXmlWithSignificantWhiteSpace_StillFails(string query, string expected) =>
        await Assert
            .That(Run(new Setup(query, $"<assert-xml><![CDATA[{expected}]]></assert-xml>"), XQueryVersion.V40))
            .IsEqualTo(CaseOutcome.Fail);

    [Test]
    public async Task Evaluate_AssertXmlWithLayoutWhiteSpaceInTheResult_IsComparedWithoutItUnderV40() =>
        await Assert
            .That(
                Run(
                    new Setup("<a>{' '}<b/>{' '}</a>", "<assert-xml><![CDATA[<a><b/></a>]]></assert-xml>"),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_AssertXmlWithSpacePreserve_KeepsTheWhiteSpace() =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "<a xml:space=\"preserve\"><b/></a>",
                        "<assert-xml><![CDATA[<a xml:space=\"preserve\"> <b/></a>]]></assert-xml>"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Fail);

    // #3575: fn:load-xquery-module reads the modules that the case lists and denies every other namespace and location

    private const string ModuleText = "module namespace m = 'http://example.com/m'; declare function m:f() { 42 };";

    private static Setup ModuleCase(string query, string result) =>
        new(query, result, CaseElements: "<module uri=\"http://example.com/m\" file=\"m.xq\"/>")
        {
            Prepare = (root, parent) =>
            {
                File.WriteAllText(Path.Combine(root, "m.xq"), ModuleText);
                File.WriteAllText(Path.Combine(parent, "outside.xq"), ModuleText);
            },
        };

    [Test]
    public async Task Evaluate_LoadXQueryModuleOfTheCase_LoadsTheModule() =>
        await Assert
            .That(
                Run(
                    ModuleCase(
                        "fn:load-xquery-module('http://example.com/m')?functions(fn:QName('http://example.com/m', 'f'))(0)()",
                        "<assert-eq>42</assert-eq>"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_LoadXQueryModuleWithAnUnlistedLocation_IsDenied() =>
        await Assert
            .That(
                Run(
                    ModuleCase(
                        "fn:load-xquery-module('http://example.com/m', map { 'location-hints': ('../outside.xq') })",
                        "<error code=\"FOQM0002\"/>"
                    ),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_LoadXQueryModuleWithoutAModuleInTheCase_FindsNoModule() =>
        await Assert
            .That(
                Run(
                    new Setup("fn:load-xquery-module('http://example.com/m')", "<error code=\"FOQM0002\"/>"),
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_LoadXQueryModuleWithTheCatalogFilePathAsHint_LoadsTheModule() =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "fn:load-xquery-module('http://example.com/m', map { 'location-hints': ('lib/m.xq') })?functions(fn:QName('http://example.com/m', 'f'))(0)()",
                        "<assert-eq>42</assert-eq>",
                        CaseElements: "<module uri=\"http://example.com/m\" file=\"lib/m.xq\"/>"
                    )
                    {
                        Prepare = (root, _) =>
                        {
                            var lib = Directory.CreateDirectory(Path.Combine(root, "lib")).FullName;
                            File.WriteAllText(Path.Combine(lib, "m.xq"), ModuleText);
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_LoadXQueryModuleWithAHintOfAnotherDirectory_IsDenied() =>
        await Assert
            .That(
                Run(
                    new Setup(
                        "fn:load-xquery-module('http://example.com/m', map { 'location-hints': ('other/m.xq') })",
                        "<error code=\"FOQM0002\"/>",
                        CaseElements: "<module uri=\"http://example.com/m\" file=\"lib/m.xq\"/>"
                    )
                    {
                        Prepare = (root, _) =>
                        {
                            var lib = Directory.CreateDirectory(Path.Combine(root, "lib")).FullName;
                            File.WriteAllText(Path.Combine(lib, "m.xq"), ModuleText);
                            var other = Directory.CreateDirectory(Path.Combine(root, "other")).FullName;
                            File.WriteAllText(Path.Combine(other, "m.xq"), ModuleText);
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    [Test]
    public async Task Evaluate_TransformWithLocationsRelativeToTheQueryFile_ReadsTheFilesBelowTheSuite() =>
        await Assert
            .That(
                Run(
                    new Setup(string.Empty, "<assert>count($result//section) = 3</assert>", "fn-transform")
                    {
                        TestElement = "<test file=\"transform/dir/q.xquery\"/>",
                        Prepare = (root, _) =>
                        {
                            var dir = Directory.CreateDirectory(Path.Combine(root, "transform", "dir")).FullName;
                            File.WriteAllText(
                                Path.Combine(dir, "q.xquery"),
                                "let $result := fn:transform(map { 'stylesheet-location': '../identity.xsl', 'source-location': '../sections.xml' }) return $result?output"
                            );
                            File.WriteAllText(
                                Path.Combine(root, "transform", "identity.xsl"),
                                "<xsl:stylesheet version=\"2.0\" xmlns:xsl=\"http://www.w3.org/1999/XSL/Transform\"><xsl:template match=\"/\"><xsl:copy-of select=\".\"/></xsl:template></xsl:stylesheet>"
                            );
                            File.WriteAllText(
                                Path.Combine(root, "transform", "sections.xml"),
                                "<doc><section>a</section><section>b</section><section>c</section></doc>"
                            );
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);

    // The folder of the test-set file that the reader assumes for an environment with a source URI does not replace the query file (QT4 fn-transform-94).
    [Test]
    [Arguments("", "<assert-eq>'abc'</assert-eq>")]
    [Arguments("<static-base-uri uri=\"http://example.invalid/\"/>", "<error code=\"FOUT1170\"/>")]
    public async Task Evaluate_QueryFileWithASourceUri_IsLocatedAtTheQueryFileUnlessTheEnvironmentDeclaresABase(
        string baseElement,
        string result
    ) =>
        await Assert
            .That(
                Run(
                    new Setup(
                        string.Empty,
                        result,
                        "fn-unparsed-text",
                        $"<environment name=\"e\">{baseElement}<source role=\".\" file=\"doc.xml\" uri=\"http://example.com/doc.xml\"/></environment>",
                        "e"
                    )
                    {
                        TestElement = "<test file=\"app/q.xq\"/>",
                        Prepare = (root, _) =>
                        {
                            File.WriteAllText(Path.Combine(root, "doc.xml"), "<doc/>");
                            var app = Directory.CreateDirectory(Path.Combine(root, "app")).FullName;
                            File.WriteAllText(Path.Combine(app, "q.xq"), "unparsed-text('a.txt')");
                            File.WriteAllText(Path.Combine(app, "a.txt"), "abc");
                        },
                    },
                    XQueryVersion.V40
                )
            )
            .IsEqualTo(CaseOutcome.Pass);
}
