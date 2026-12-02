namespace NetEvolve.Schemas.Schematron.Tests.Integration.Goldens.Scapval;

using System.Buffers;
using System.Text;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using NetEvolve.Schemas.Conformance.Results;
using NetEvolve.Schemas.Schematron.Svrl;

/// <summary>
/// Runs the decima unit-test templates of the SCAPVal archive whose operations <see cref="ScapvalTemplate"/> interprets.
/// </summary>
/// <remarks>
/// The requirement id of an expectation is the text before the first <c>|</c> in the message of an assert of the rule set; the failed
/// asserts and successful reports of a run name the requirement ids that failed. The rule sets read the data feeds
/// of the archive through the <c>datafiles_directory</c> parameter. A result other than <c>PASS</c> (<c>FAIL</c>, <c>WARNING</c>)
/// expects the requirement to be reported, <c>PASS</c> expects it absent. <c>INFORMATIONAL</c> is not judged: the templates expect it for
/// a content that holds the requirement and for one that violates it alike (<c>A-21-1</c>). <c>assert-remaining</c> (always quantifier <c>ALL</c>) expects every requirement the test does not name to have its result. A test is skipped with a reason when it names a Java handler class other than the standard one or uses an operation that is
/// not interpreted yet.
/// </remarks>
internal static partial class ScapvalUnitTests
{
    /// <summary>The test set of the unit-test templates.</summary>
    public const string TestSet = "decima-templates";

    /// <summary>The only Java handler class whose assessment is a plain Schematron run.</summary>
    public const string StandardHandler = "gov.nist.secauto.scap.validation.decima.requirements.SCAPSchematronHandler";

    private static readonly XNamespace Decima = "http://decima.nist.gov/xml/unit-test";
    private static readonly XNamespace TemplateNamespace = "http://csrc.nist.gov/ns/decima/template/1.0";
    private static readonly XNamespace Svrl = "http://purl.oclc.org/dsdl/svrl";
    private static readonly XNamespace Sch = "http://purl.oclc.org/dsdl/schematron";

    /// <summary>Runs every template of the archive.</summary>
    /// <param name="root">The suite root.</param>
    /// <param name="cancellationToken">A token to cancel the run.</param>
    /// <returns>One result per template.</returns>
    public static List<CaseResult> Run(string root, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var validators = new Dictionary<string, ISchematronValidator>(StringComparer.Ordinal);
        var results = new List<CaseResult>();
        var files = Directory
            .EnumerateFiles(Path.Combine(root, "test", "resources", "unit-tests"), "*.xml", SearchOption.AllDirectories)
            .OrderBy(f => f, StringComparer.Ordinal);
        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var id = ScapvalRun.CaseId(root, file);
            try
            {
                results.Add(RunOne(root, file, id, validators, cancellationToken));
            }
            catch (Exception exception) when (exception is not (OperationCanceledException or OutOfMemoryException))
            {
                results.Add(
                    new CaseResult(id, TestSet, CaseOutcome.Fail, $"{exception.GetType().Name}: {exception.Message}")
                );
            }
        }

        return results;
    }

    /// <summary>Lists the requirement ids the asserts and reports of a rule set carry in their messages.</summary>
    /// <param name="ruleSet">The full path of the rule set.</param>
    /// <returns>The requirement ids.</returns>
    public static HashSet<string> RequirementIds(string ruleSet) =>
        [
            .. XDocument
                .Load(ruleSet)
                .Descendants()
                .Where(e => e.Name == Sch + "assert" || e.Name == Sch + "report")
                .Select(e =>
                    RequirementPrefix().Match(e.Nodes().OfType<XText>().FirstOrDefault()?.Value ?? string.Empty)
                )
                .Where(m => m.Success)
                .Select(m => m.Groups[1].Value),
        ];

    private static CaseResult RunOne(
        string root,
        string file,
        string id,
        Dictionary<string, ISchematronValidator> validators,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var test = XDocument.Load(file).Root!;
        var assessment = test.Descendants(Decima + "schematron-assessment").Single();
        var handler = (string?)assessment.Attribute("handler-class");
        if (!string.Equals(handler, StandardHandler, StringComparison.Ordinal))
        {
            return Skip(
                id,
                $"The assessment names the Java handler class {handler}, whose derived requirement (COMP-1) is defined outside the archive."
            );
        }

        var template = test.Elements().Single(e => e.Name.LocalName == "template");
        var unsupported = template
            .Elements()
            .Select(e => e.Name.LocalName)
            .FirstOrDefault(n => !ScapvalTemplate.SupportedOperations.Contains(n));
        if (unsupported is not null)
        {
            return Skip(id, $"The template operation '{unsupported}' is not interpreted yet.");
        }

        var named = test.Descendants(Decima + "assert-derived-requirement")
            .Select(e => (Id: (string)e.Attribute("requirement-id")!, Result: (string)e.Attribute("result")!))
            .ToList();
        var expectations = named.Where(e => e.Result is "PASS" or "FAIL" or "WARNING").ToList();
        if (expectations.Count == 0)
        {
            return Skip(
                id,
                "The test names no derived requirement with a result that is judged (INFORMATIONAL is not)."
            );
        }

        var ruleSet = ResolveClasspath(root, "main", (string)assessment.Attribute("ruleset")!);
        var mapped = RequirementIds(ruleSet);
        var (unmappedId, _) = expectations.Find(e => !mapped.Contains(e.Id));
        if (unmappedId is not null)
        {
            return Skip(id, $"The requirement id {unmappedId} has no assert in the rule set.");
        }

        if (!validators.TryGetValue(ruleSet, out var validator))
        {
            validators[ruleSet] = validator = ScapvalRun.Build(ruleSet, DataDirectory(root));
        }

        var baseFile = ResolveClasspath(root, "test", (string)template.Attribute("template")!);
        var document = LoadBase(baseFile);
        ScapvalTemplate.Apply(document, template);

        var failed = Failed(validator, document, new Uri(baseFile).AbsoluteUri, cancellationToken);
        // assert-remaining: every requirement the test does not name must have the given result (the templates use only quantifier ALL).
        var remaining = test.Descendants(Decima + "assert-remaining")
            .Select(e => (string?)e.Attribute("result"))
            .SingleOrDefault();
        if (remaining is "PASS" or "FAIL")
        {
            var namedIds = named.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
            expectations.AddRange(mapped.Where(m => !namedIds.Contains(m)).Select(m => (m, remaining)));
        }

        var wrong = expectations
            .Where(e => failed.Contains(e.Id) == string.Equals(e.Result, "PASS", StringComparison.Ordinal))
            .Select(e => $"{e.Id} expected {e.Result}")
            .ToList();
        return wrong.Count == 0
            ? new CaseResult(id, TestSet, CaseOutcome.Pass)
            : new CaseResult(id, TestSet, CaseOutcome.Fail, $"{string.Join(", ", wrong)}.");
    }

    /// <summary>Loads a base document; a base that is itself a template (it names a <c>template</c> of its own) is resolved first.</summary>
    private static XDocument LoadBase(string file)
    {
        var document = XDocument.Load(file);
        var root = document.Root!;
        if (root.Name != TemplateNamespace + "template" || (string?)root.Attribute("template") is not { } parent)
        {
            return document;
        }

        var resolved = LoadBase(Path.Combine(Path.GetDirectoryName(file)!, parent));
        ScapvalTemplate.Apply(resolved, root);
        return resolved;
    }

    private static string DataDirectory(string root) => Path.Combine(root, "main", "resources", "data_feeds");

    private static string ResolveClasspath(string root, string source, string classpath) =>
        Path.Combine(
            root,
            source,
            "resources",
            classpath.Replace("classpath:", string.Empty, StringComparison.Ordinal)
        );

    private static CaseResult Skip(string id, string reason) => new(id, TestSet, CaseOutcome.Skipped, reason);

    private static HashSet<string> Failed(
        ISchematronValidator validator,
        XDocument document,
        string systemId,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var encoding = new UTF8Encoding(false);
        var output = new ArrayBufferWriter<byte>();
        using (var sink = new SvrlReportSink(output))
        {
            _ = validator
                .WithReportSink(sink)
                .Validate(
                    encoding.GetBytes(document.ToString(SaveOptions.DisableFormatting)),
                    systemId,
                    cancellationToken
                );
        }

        return
        [
            .. XDocument
                .Parse(encoding.GetString(output.WrittenSpan))
                .Descendants()
                .Where(e => e.Name == Svrl + "failed-assert" || e.Name == Svrl + "successful-report")
                .Select(e => RequirementPrefix().Match(e.Element(Svrl + "text")?.Value ?? string.Empty))
                .Where(m => m.Success)
                .Select(m => m.Groups[1].Value),
        ];
    }

    [GeneratedRegex(@"^\s*([A-Za-z0-9]+(?:-[A-Za-z0-9]+)+)\|")]
    private static partial Regex RequirementPrefix();
}
