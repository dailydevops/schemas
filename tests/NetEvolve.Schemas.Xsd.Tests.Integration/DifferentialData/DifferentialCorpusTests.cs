namespace NetEvolve.Schemas.Xsd.Tests.Integration.DifferentialData;

using NetEvolve.Schemas.Xsd.Tests.Integration.Conformance;
using NetEvolve.Schemas.Xsd.Tests.Integration.Differential;
using NetEvolve.Schemas.Xsd.Tests.Integration.Xsts;

/// <summary>
/// The differential run over the XSTS 1.0 corpus: this library and System.Xml.Schema read every schema and instance case, and
/// every difference is an entry of the deviation list or a case that the known-failures lists track with a bug issue.
/// </summary>
[BaselineLeg]
public class DifferentialCorpusTests
{
    /// <summary>The test sets of the pinned suite; the names come from the committed manifest, so discovery needs no download.</summary>
    public static IEnumerable<Func<string>> TestSets()
    {
        foreach (var (testSet, _) in TestSetSizes.Load())
        {
            var captured = testSet;
            yield return () => captured;
        }
    }

    [Test]
    [MethodDataSource(nameof(TestSets))]
    public async Task TestSet_EveryDifferenceToSystemXmlSchema_IsTriaged(
        string testSet,
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        var tracked = TrackedDefects.Load();
        var cases = new List<DifferentialCase>();
        foreach (var differentialCase in await DifferentialCorpus.LoadAsync(cancellationToken))
        {
            if (
                differentialCase.Id.StartsWith($"{testSet}/", StringComparison.Ordinal)
                && !tracked.ContainsKey(differentialCase.Id)
            )
            {
                cases.Add(differentialCase);
            }
        }

        var report = await DifferentialRunner.RunAsync(
            cases,
            // attgD003 has 2,000 attributes on one element; the harness raises the limit, the default stays.
            new OursEngine(
                await XstsSuite.LoadRootAsync(cancellationToken),
                ValidationLimits.Default.WithMaxAttributesPerElement(4_096)
            ),
            new SystemXmlSchemaEngine(),
            DeviationList.Load(DeviationData.ListPath),
            DifferentialLeg.Current(typeof(DifferentialCorpusTests).Assembly),
            cancellationToken
        );

        await Assert.That(report.BaselineRun).IsTrue();
        await Assert.That(report.Failures).IsEmpty();
    }

    private static XsdSystemXmlSchemaDeviations AllSwitches =>
        Enum.GetValues<XsdSystemXmlSchemaDeviations>().Aggregate((all, next) => all | next);

    // Every switch at once. A switch that covers part of an entry only contributes the cases it covers.
    [Test]
    public async Task SwitchedCases_WithTheCompatibilitySwitches_HaveNoDifferenceToSystemXmlSchema(
        CancellationToken cancellationToken
    )
    {
        cancellationToken.ThrowIfCancellationRequested();
        string[] ids =
        [
            "msMeta-SimpleType_w3c/1.0/stZ041/stZ041",
            "msMeta-Additional_w3c/1.0/addB32/addB32",
            "ibmMeta-cyclicRedefineIncludeImportOverride/1.0/s4_2_4si01/s4_2_4si01s",
            "ibmMeta-cyclicRedefineIncludeImportOverride/1.0/s4_2_4si01b/s4_2_4si01bs",
            "msMeta-DataTypes_w3c/1.0/IDREFS_length006_395/IDREFS_length006_395",
            "msMeta-DataTypes_w3c/1.0/NMTOKENS_length006_438/NMTOKENS_length006_438",
            "msMeta-SimpleType_w3c/1.0/stZ072/stZ072",
            "msMeta-DataTypes_w3c/1.0/anyURI_a003_1338/anyURI_a003_1338",
            "msMeta-DataTypes_w3c/1.0/anyURI_b004_1354/anyURI_b004_1354",
            "msMeta-DataTypes_w3c/1.0/base64Binary_enumeration003_1321/base64Binary_enumeration003_1321",
            "msMeta-DataTypes_w3c/1.0/gMonth_enumeration001_1275/gMonth_enumeration001_1275",
            "msMeta-DataTypes_w3c/1.0/gMonth_enumeration002_1276/gMonth_enumeration002_1276",
            "msMeta-DataTypes_w3c/1.0/gMonth_enumeration002_203/gMonth_enumeration002_203",
            "msMeta-DataTypes_w3c/1.0/gMonth_enumeration003_1277/gMonth_enumeration003_1277",
            "msMeta-DataTypes_w3c/1.0/gMonth_enumeration004_1278/gMonth_enumeration004_1278",
            "msMeta-DataTypes_w3c/1.0/gMonth_maxExclusive001_1282/gMonth_maxExclusive001_1282",
            "msMeta-DataTypes_w3c/1.0/gMonth_maxExclusive002_1283/gMonth_maxExclusive002_1283",
            "msMeta-DataTypes_w3c/1.0/gMonth_maxExclusive002_208/gMonth_maxExclusive002_208",
            "msMeta-DataTypes_w3c/1.0/gMonth_maxExclusive003_1284/gMonth_maxExclusive003_1284",
            "msMeta-DataTypes_w3c/1.0/gMonth_maxInclusive001_1279/gMonth_maxInclusive001_1279",
            "msMeta-DataTypes_w3c/1.0/gMonth_maxInclusive002_1280/gMonth_maxInclusive002_1280",
            "msMeta-DataTypes_w3c/1.0/gMonth_maxInclusive002_205/gMonth_maxInclusive002_205",
            "msMeta-DataTypes_w3c/1.0/gMonth_maxInclusive003_1281/gMonth_maxInclusive003_1281",
            "msMeta-DataTypes_w3c/1.0/gMonth_minExclusive001_1290/gMonth_minExclusive001_1290",
            "msMeta-DataTypes_w3c/1.0/gMonth_minExclusive002_1291/gMonth_minExclusive002_1291",
            "msMeta-DataTypes_w3c/1.0/gMonth_minExclusive002_213/gMonth_minExclusive002_213",
            "msMeta-DataTypes_w3c/1.0/gMonth_minExclusive003_1292/gMonth_minExclusive003_1292",
            "msMeta-DataTypes_w3c/1.0/gMonth_minExclusive004_1293/gMonth_minExclusive004_1293",
            "msMeta-DataTypes_w3c/1.0/gMonth_minExclusive005_1294/gMonth_minExclusive005_1294",
            "msMeta-DataTypes_w3c/1.0/gMonth_minInclusive001_1285/gMonth_minInclusive001_1285",
            "msMeta-DataTypes_w3c/1.0/gMonth_minInclusive002_1286/gMonth_minInclusive002_1286",
            "msMeta-DataTypes_w3c/1.0/gMonth_minInclusive002_210/gMonth_minInclusive002_210",
            "msMeta-DataTypes_w3c/1.0/gMonth_minInclusive003_1287/gMonth_minInclusive003_1287",
            "msMeta-DataTypes_w3c/1.0/gMonth_minInclusive004_1288/gMonth_minInclusive004_1288",
            "msMeta-DataTypes_w3c/1.0/gMonth_minInclusive005_1289/gMonth_minInclusive005_1289",
            "msMeta-DataTypes_w3c/1.0/positiveInteger_maxExclusive001_1834/positiveInteger_maxExclusive001_1834",
            "msMeta-DataTypes_w3c/1.0/positiveInteger_maxExclusive002_1835/positiveInteger_maxExclusive002_1835",
            "msMeta-DataTypes_w3c/1.0/NMTOKENS_maxLength001_1468/NMTOKENS_maxLength001_1468",
            "msMeta-DataTypes_w3c/1.0/NMTOKENS_minLength001_1464/NMTOKENS_minLength001_1464",
            "msMeta-DataTypes_w3c/1.0/NMTOKENS_minLength004_1467/NMTOKENS_minLength004_1467",
            "msMeta-Attribute_w3c/1.0/attKb018/attKb018",
            "msMeta-Attribute_w3c/1.0/attKc018/attKc018",
            "msMeta-SimpleType_w3c/1.0/stZ075/stZ075",
            "msMeta-SimpleType_w3c/1.0/stZ075/stZ075.v",
            "sunMeta-Notation/1.0/name00101m1/Positive",
            "sunMeta-Notation/1.0/name00101m1/name00101m1",
            "msMeta-Regex_w3c/1.0/reM89/reM89",
            "msMeta-Regex_w3c/1.0/reM89/reM89.i",
            "msMeta-Regex_w3c/1.0/reM90/reM90",
            "msMeta-Regex_w3c/1.0/reM90/reM90.i",
            "msMeta-Regex_w3c/1.0/reM91/reM91",
            "msMeta-Regex_w3c/1.0/reM91/reM91.i",
            "msMeta-Regex_w3c/1.0/reM92/reM92",
            "msMeta-Regex_w3c/1.0/reM92/reM92.i",
            "msMeta-Regex_w3c/1.0/reM93/reM93",
            "msMeta-Regex_w3c/1.0/reM93/reM93.i",
            "msMeta-Regex_w3c/1.0/reM94/reM94",
            "msMeta-Regex_w3c/1.0/reM94/reM94.i",
            "msMeta-Regex_w3c/1.0/reM95/reM95",
            "msMeta-Regex_w3c/1.0/reM95/reM95.i",
            "msMeta-Regex_w3c/1.0/reM96/reM96",
            "msMeta-Regex_w3c/1.0/reM96/reM96.i",
            "msMeta-Regex_w3c/1.0/reM97/reM97",
            "msMeta-Regex_w3c/1.0/reM97/reM97.i",
            "msMeta-Regex_w3c/1.0/reN89/reN89",
            "msMeta-Regex_w3c/1.0/reN89/reN89.i",
            "msMeta-Regex_w3c/1.0/reN90/reN90",
            "msMeta-Regex_w3c/1.0/reN90/reN90.i",
            "msMeta-Regex_w3c/1.0/reN91/reN91",
            "msMeta-Regex_w3c/1.0/reN91/reN91.i",
            "msMeta-Regex_w3c/1.0/reN92/reN92",
            "msMeta-Regex_w3c/1.0/reN92/reN92.i",
            "msMeta-Regex_w3c/1.0/reN93/reN93",
            "msMeta-Regex_w3c/1.0/reN93/reN93.i",
            "msMeta-Regex_w3c/1.0/reN94/reN94",
            "msMeta-Regex_w3c/1.0/reN94/reN94.i",
            "msMeta-Regex_w3c/1.0/reN95/reN95",
            "msMeta-Regex_w3c/1.0/reN95/reN95.i",
            "msMeta-Regex_w3c/1.0/reN96/reN96",
            "msMeta-Regex_w3c/1.0/reN96/reN96.i",
            "msMeta-Regex_w3c/1.0/reN97/reN97",
            "msMeta-Regex_w3c/1.0/reN97/reN97.i",
            "msMeta-Element_w3c/1.0/elemZ006/elemZ006",
            "msMeta-Element_w3c/1.0/elemZ007/elemZ007",
            "msMeta-Element_w3c/1.0/elemZ028d/elemZ028d",
            "msMeta-Element_w3c/1.0/elemZ028f1/elemZ028f1",
            "msMeta-Element_w3c/1.0/elemZ028f2/elemZ028f2",
            "msMeta-Element_w3c/1.0/elemZ028f3/elemZ028f3",
            "msMeta-IdentityConstraint_w3c/1.0/idC019/idC019",
            "msMeta-Schema_w3c/1.0/schG9/schG9",
            "msMeta-Schema_w3c/1.0/schZ004/schZ004",
            "msMeta-Schema_w3c/1.0/schZ005/schZ005",
            "msMeta-DataTypes_w3c/1.0/anyURI_a001_1336/anyURI_a001_1336",
            "saxonMeta-XmlVersions/1.0/xv001/xv001.xsd",
            "msMeta-SimpleType_w3c/1.0/ste110/ste110.i",
            "msMeta-DataTypes_w3c/1.0/QName009_2092/QName009_2092.v",
            "msMeta-DataTypes_w3c/1.0/QName_length001_1357/QName_length001_1357.i",
            "msMeta-DataTypes_w3c/1.0/QName_maxLength001_1364/QName_maxLength001_1364.i",
            "msMeta-DataTypes_w3c/1.0/QName_minLength003_1362/QName_minLength003_1362.i",
            "msMeta-Additional_w3c/1.0/addB003/addB003.i",
            "sunMeta-ElemDecl/1.0/targetns00401m/targetNS00401m1_n",
            "msMeta-Additional_w3c/1.0/addB063/addB063.i",
            "msMeta-Additional_w3c/1.0/addB124/addB124.i",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/atomic-QName-enumeration/NISTXML-SV-IV-atomic-QName-enumeration-1-1",
            "msMeta-IdentityConstraint_w3c/1.0/idL100/idL100.v",
            "msMeta-Regex_w3c/1.0/reZ001/reZ001.v",
            "msMeta-Additional_w3c/1.0/addB068/addB068.i",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/atomic-QName-length/NISTXML-SV-IV-atomic-QName-length-1-1",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/list-ID-enumeration-1/NISTXML-SV-IV-list-ID-enumeration-2-1",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/list-NCName-enumeration-1/NISTXML-SV-IV-list-NCName-enumeration-2-1",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/list-NMTOKEN-enumeration-1/NISTXML-SV-IV-list-NMTOKEN-enumeration-2-1",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/list-NMTOKENS-enumeration-1/NISTXML-SV-IV-list-NMTOKENS-enumeration-2-1",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/list-Name-enumeration-1/NISTXML-SV-IV-list-Name-enumeration-2-1",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/list-QName-enumeration-1/NISTXML-SV-IV-list-QName-enumeration-2-1",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/list-anyURI-enumeration-1/NISTXML-SV-IV-list-anyURI-enumeration-2-1",
            "nistMeta-NISTXMLSchemaDatatypes/1.0/list-base64Binary-enumeration-1/NISTXML-SV-IV-list-base64Binary-enumeration-2-1",
            "msMeta-Regex_w3c/1.0/RegexTest_1139/RegexTest_1139",
            "msMeta-Regex_w3c/1.0/RegexTest_1378/RegexTest_1378",
            "msMeta-Regex_w3c/1.0/RegexTest_1180/RegexTest_1180",
            "msMeta-Regex_w3c/1.0/RegexTest_1132/RegexTest_1132",
            "msMeta-Regex_w3c/1.0/RegexTest_1000/RegexTest_1000",
            "msMeta-Regex_w3c/1.0/RegexTest_1078/RegexTest_1078",
            "msMeta-Regex_w3c/1.0/RegexTest_1454/RegexTest_1454",
            "msMeta-Regex_w3c/1.0/RegexTest_1472/RegexTest_1472",
            "msMeta-Regex_w3c/1.0/RegexTest_1323/RegexTest_1323",
        ];
        var cases = (await DifferentialCorpus.LoadAsync(cancellationToken))
            .Where(c => ids.Contains(c.Id, StringComparer.Ordinal))
            .ToList();

        var report = await DifferentialRunner.RunAsync(
            cases,
            new OursEngine(await XstsSuite.LoadRootAsync(cancellationToken), deviations: AllSwitches),
            new SystemXmlSchemaEngine(),
            new DeviationList(DeviationList.Load(DeviationData.ListPath).BaselineRuntime, []),
            DifferentialLeg.Current(typeof(DifferentialCorpusTests).Assembly),
            cancellationToken
        );

        await Assert.That(cases.Count).IsEqualTo(ids.Length);
        await Assert.That(report.BaselineRun).IsTrue();
        // The verdicts agree; the issue positions of an invalid schema are a separate, equivalent difference.
        var verdictFailures = report
            .Failures.Where(f => !f.Contains("(IssuePositions)", StringComparison.Ordinal))
            .ToList();
        await Assert.That(verdictFailures).IsEmpty().Because(string.Join(" | ", verdictFailures));
    }

    [Test]
    public async Task Corpus_HasTheCasesOfXsd10Only_WithUniqueIds(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var cases = await DifferentialCorpus.LoadAsync(cancellationToken);
        var selection = await XstsSuite.LoadSelectionAsync(cancellationToken);

        await Assert
            .That(cases.Count)
            .IsEqualTo(
                selection.Selected.Count(c => string.Equals(c.Version, XstsVersions.V10, StringComparison.Ordinal))
            );
        await Assert.That(cases.Select(c => c.Id).Distinct(StringComparer.Ordinal).Count()).IsEqualTo(cases.Count);
    }
}
