# Conformance suite manifests

Conformance suites and rule sets are never committed. Each suite is pinned by one manifest file in this
folder, `tests/conformance/suites/<suite>.json`, and fetched on demand by pinned checksum. The loader and
fetch step live in `tests/NetEvolve.Schemas.Conformance`.

## Manifest fields

| Field     | Required | Description                                                                               |
| --------- | -------- | ----------------------------------------------------------------------------------------- |
| `key`     | yes      | Suite key. A plain name (no path separators), unique across all manifests in this folder. |
| `url`     | yes      | Absolute `http` or `https` URL of the archive.                                            |
| `sha256`  | yes      | SHA-256 (FIPS 180-4) of the archive as 64 hexadecimal characters, case-insensitive.       |
| `archive` | yes      | Archive type: `zip` or `tar.gz`.                                                          |
| `subPath` | no       | Relative directory inside the archive that is the suite root. Must not leave the archive. |

```json
{
  "key": "example-suite",
  "url": "https://example.invalid/suite-1.2.3.zip",
  "sha256": "0000000000000000000000000000000000000000000000000000000000000000",
  "archive": "zip",
  "subPath": "suite-1.2.3/tests"
}
```

A manifest with a missing or malformed field is rejected when it is loaded, and two files that declare the
same `key` fail the load.

A `*.json` file in this folder that is a JSON object declaring none of `key`, `url`, `sha256` or `archive`
(for example the stage record `stage-sources.json`) is not a manifest and is skipped by the directory load.
Any file that declares at least one of these fields is a manifest and is validated in full.

## How to pin a suite

1. Download the archive once from its official release location.
2. Compute its SHA-256, for example `sha256sum archive.zip` or `Get-FileHash -Algorithm SHA256 archive.zip`.
3. Add `<suite>.json` with the fields above. Pin a release, never a moving branch archive.
4. Commit only the manifest. The archive itself is never committed.

## Fetch and cache

- The fetch downloads the archive, verifies the checksum, and only then extracts it. A checksum mismatch
  fails with an error that names the suite key, and nothing is extracted.
- Extraction rejects entries with an absolute path, entries that leave the target directory, and tar links.
- The cache is keyed by checksum: a second fetch with a filled cache performs no download.
- The cache folder is the environment variable `SCHEMAS_CONFORMANCE_CACHE` when set, otherwise the git-ignored
  `artifacts/conformance-cache` folder in the repository.

## QT3 (`qt3.json`)

The W3C QT3 test suite is pinned by commit, not by branch. The archive is the GitHub commit-SHA archive
`https://github.com/w3c/qt3tests/archive/<commit>.zip`; the manifest carries its SHA-256 and the `subPath`
`qt3tests-<commit>`. The runner lives in `tests/NetEvolve.Schemas.XPath.Tests.Integration/Qt3`.

- **Limitation, byte stability:** GitHub generates these archives on request and does not promise
  byte-identical output over time. If GitHub changes its archive format, the fetch fails with a checksum
  mismatch even though the commit is unchanged. Re-pin by downloading the archive for the same commit,
  verifying its content against the commit, and updating `sha256`.
- **Selection:** XPath 2.0 cases (`XP20`, `XP20+`, `XP10+`). XQuery and XSLT cases are never selected.
  Cases that need XSD 1.1, XML 1.1, schema import, schema validation, static typing, the namespace axis, or
  a non-codepoint collation are excluded; each exclusion keeps its reason in the selection result.
- **Engine:** `Qt3Engine` evaluates each case with the public XPath API. It loads the environment of the case
  (the sources, the namespace bindings, the parameters, and the static base URI; defined in the case, the test
  set, or the catalog) with the Xml document loader and binds the context item and the variables.
- **Assertions:** `error`, `assert-true`, `assert-false`, `assert-empty`, `assert`, `assert-eq`, `assert-count`,
  `assert-string-value`, `assert-deep-eq`, `assert-permutation`, `assert-type`, and `assert-xml` decide a case.
  Every other kind (the serialization assertions and the compound `any-of`, `all-of`, and `not`) is skipped and
  never counts as passed. `assert-xml` writes the result and the expected XML through the canonical XML writer and
  compares the two texts; `ignore-prefixes` compares them without prefixes and namespace declarations, and the
  expected XML of a `file` attribute is read as a fragment. The test `StructuralSuiteTests` reports, per test set,
  how many of these cases moved from skipped to passed or failed.
- **Limitations:** the schema, collection, resource, collation, decimal-format, function-library, and
  context-item elements of an environment are ignored. The static base URI is absent unless the environment
  gives one, so a result never depends on the checkout path. A case whose query raises an engine condition that is
  no error of the specifications (a limit, a document that does not load, an unexpected exception) fails, also
  where the case expects `error code="*"`.
- **Baseline:** `tests/conformance/baselines/qt3/<test-set>.txt` lists every selected case of one test set that
  does not pass, failed or skipped, as `<test-set>/<case-name>`, one per line. A case that passes but is still
  listed fails the run, so a baseline only shrinks on purpose. Test sets without a selected case have no file.
  Regenerate the files with the explicit test `Qt3BaselineTests.Baseline_Regenerate` after a deliberate change.
- **Tiers:** `qt3.json` also feeds the XPath 3.0 and 3.1 tiers (`qt3-xp30` and `qt3-xp31`). Their selections, counts, and baselines
  (`tests/conformance/baselines/qt3-xp30` and `qt3-xp31`) are described in
  `tests/NetEvolve.Schemas.XPath.Tests.Integration/Qt3/Selections/README.md`.

## QT4 (`qt4.json`)

The QT4 test suite is pinned by commit, like QT3. The XPath 4.0 runner lives in `tests/NetEvolve.Schemas.XPath.Tests.Integration/Qt4`; its
baselines are `tests/conformance/baselines/qt4/<test-set>.txt`, written only by `Qt4ConformanceTests.Baseline_Regenerate` (explicit, run on one
target framework), and every entry links an open issue in `known-failure-links.tsv`.

- **Resources:** the test sets that read a file placed relative to the test-set file (`fn-unparsed-text*`, `fn-csv-doc`, `fn-html-doc`,
  `fn-lowest`, `fn-highest`, `fn-location`, `fn-parse-json`, `fn-parse-xml*`) get the directory of the test-set file as
  static base URI, and the resolver serves files below the suite root only. A case that declares the static base URI as `#UNDEFINED` keeps it
  undefined.
- **Static typing:** a case that carries the dependency `feature staticTyping` on the case or on its test set is compiled with static typing on;
  the expressions of assertions never are.
- **Documented deviation (#3511):** 13 cases expect a processor without an optional feature or with an older Unicode version, through a dependency
  with `satisfied="false"` for something this library has. They cannot pass as long as the library has the feature, so they stay in the baseline and
  linked to #3511 on purpose:
  - `unicode-version` 18.0 (`fn-graphemes/graphemes-1045`, `-1046`, `-1177`, `-1187`, `-1188`): the grapheme break rules of an older Unicode
    version; the library embeds Unicode 18.0.
  - `unicode-normalization-form` `FULLY-NORMALIZED` (`fn-normalize-unicode/cbcl-fn-normalize-unicode-001a`, `-006a`): the cases expect
    `FOCH0003`; the library supports the form.
  - `feature fn-transform-XSLT` and `fn-transform-XSLT30` (`fn-transform/fn-transform-901`, `-902`, `-err-14`): the cases expect `FOXT0004` or
    `FOXT0002` from a processor without dynamic XSLT; the library runs XSLT.
  - `feature typedData` and `fn-invisible-xml` (`fn-system-properties/fn-system-properties-accepts-typed-data-false`,
    `-supports-dynamic-xslt-false`, `-supports-invisible-xml-false`): the cases expect these properties to be `false`.
  - Five more entries of the same kind are linked to #3511 in `known-failure-links.tsv`, with their reason:
    `fn-system-properties/fn-system-properties-0021`, `-schema-aware-false`, `-supports-binary-library-false`, `-supports-xinclude-false`, and
    `fn-function-lookup/fn-function-lookup-766b`.
- **Documented deviation (#3645):** four `fn:deep-equal` cases expect a result that the draft does not give.
  - `fn-deep-equal/deep-equal-40-function-items-119`, `-120`, `-122`: the cases expect two function items to be equal when their captured values
    are only deep-equal (`1` and `1.0`, `'a'` and `xs:untypedAtomic('a')`, `(1, 2)` and `(1.0, 2.0)`); the draft compares captured values as
    identical values, so the library returns `false`.
  - `fn-deep-equal/deep-equal-40-normalize-unicode-006`: the case expects `FOJS0002` or `XPTY0004` for the invalid normalization form `KFC`;
    the library raises `FOJS0005`, the code that the draft defines for an invalid option value.
  - An entry leaves the baseline when a re-pin of the suite makes the case pass, together with its line in `known-failure-links.tsv`.
- **Documented deviation (#3675):** the file module refuses a path with a parent segment (`..`), a backslash, or a location outside the
  configured read and write roots with `file:access-denied`, whether or not the target exists. The runner gives every case a private directory
  as the only read and write root (`Qt4FileSandbox`), and it must not be widened. This is a deliberate security property, so seven cases that
  assume an unrestricted file system stay baselined: `file-exists/EXPath-file-exists-002`, `file-is-dir/EXPath-file-isDir-005`,
  `file-is-file/EXPath-file-isFile-002`, `file-list/EXPath-file-list-019`, `file-parent/EXPath-file-parent-004`, and
  `file-path-to-native/EXPath-file-pathToNative-002` and `-004`. They inspect the parent of the sandpit, use a backslash in a name, or probe the
  root directory and a non-existing absolute location.
- **Excluded on every operating system (#3735):** two file cases have an outcome that depends on the operating system, so the selection leaves
  them out instead of the baseline listing them. `file-exists/EXPath-file-exists-010` uses a backslash in a name, which is a separator on Windows
  and is refused elsewhere (XPath only; the XQuery selection does not contain the case). `file-list-roots/EXPath-file-listRoots-002` accepts only
  `"/"` or a drive letter path, and `file:list-roots` returns the configured read roots (XPath and XQuery).
- **Documented deviation (#3676):** `app-spec-examples/fo-test-fn-unparsed-text-lines-001` and `-002` read `list.txt` through the environment
  `global`. The pinned suite contains no file of that name, so `fn:unparsed-text-lines` correctly raises `FOUT1170` and the runner has nothing to
  serve. Both entries leave the baseline when a re-pin of the suite supplies `list.txt`.

## Suites without releases

Some suites publish no tags or releases, so there is no release asset to pin. `xsts.json` pins the commit
archive of the suite repository (`.../archive/<commit-sha>.zip`) instead. The commit is immutable, and the
archive is the file that GitHub generates for it on request.

Limitation: GitHub does not promise byte-identical generated archives over time. A change of its archive
tool would change the SHA-256 and make the fetch fail with a checksum mismatch that names the suite key; the
content of the commit is unaffected. In that case, download the archive for the same commit again, verify
the extracted content against the commit, and update the checksum in the manifest.

`xsts.json` pins the W3C XML Schema Test Suite at the head of the default branch (commit `7bc3365c`) because
the repository has neither tags nor releases, and the dated 2007 release contains XSD 1.0 tests only.

## XML Conformance Test Suite (`xmlconf.json`)

The W3C XML Conformance Test Suite is pinned by its official release archive,
`https://www.w3.org/XML/Test/xmlts20130923.zip`, with the `subPath` `xmlconf`. The runner lives in
`tests/NetEvolve.Schemas.Xml.Tests.Integration/XmlConf`.

- **Byte stability:** the archive is a static file on the W3C server, so its bytes do not change between downloads
  (two independent downloads produced the same SHA-256). If the W3C ever replaces the file, the fetch fails with a
  checksum mismatch; re-pin by downloading the new release and updating `sha256`.
- **Selection:** every case of the catalog `xmlconf.xml` except cases for XML 1.1 (`RECOMMENDATION` `XML1.1`, `VERSION`
  without `1.0`), for Namespaces in XML 1.1, and cases that apply only to XML 1.0 editions one to four (`EDITION`
  without `5`). Each exclusion keeps its reason in the selection result. Every selected case carries its `ENTITIES`
  tag (`none`, `general`, `parameter`, `both`) and its `NAMESPACE` flag.
- **Outcome rules:** a `not-wf` case passes only when the reader reports a fatal error; `valid` and `invalid` cases
  pass only when it reports none (a non-validating reader accepts an invalid document); an `error` case passes with
  any observation of a bound reader, because readers are not required to report it. Without a bound reader (XML-53)
  every selected case is a known failure.
- **Baseline:** `tests/conformance/baselines/xmlconf/<test-set>.txt` lists every selected case of one test set as
  `<test-set>/<case-id>`, one per line. The test set is the effective `xml:base` of the case with `/` replaced by
  `-`. Regenerate the files with the explicit test `XmlConfSuiteTests.Baseline_Regenerate` after a deliberate filter
  change.

## Schematron conformance suite (`schematron-conformance.json`)

The Schematron conformance suite is pinned by release tag (`v2.0`); the runner lives in
`tests/NetEvolve.Schemas.Schematron.Tests.Integration/Conformance`. The bindings `xslt-1` and `xslt-2` are selected, and the
cases of `xslt-3` are excluded with a reason (SCH-21). Every selected case runs once per selected binding, with the `queryBinding` of
the schema set to the binding (`xslt1`, `xslt2`); a test set is named `<binding>.<case folder>` and has its own baseline file.

- **Comparison:** the suite states its expectations as XPath assertions on the SVRL output, not as expected SVRL files. The engine
  validates each case with the public `SchemaValidator.ForSchematron` entry point and the SVRL report sink, loads the SVRL output,
  and evaluates the assertions on the XPath engine. The outcome is `error` for a schema that does not compile or an `svrl:error`,
  `invalid` for a failed assertion or a successful report, and `valid` otherwise. The comparison ignores the order of attributes,
  white space between elements, and the prefix of the SVRL namespace, and nothing else.
- **Baseline:** `tests/conformance/baselines/schematron-conformance/<test set>.txt` lists the known failures. Each entry has a line in
  `tests/NetEvolve.Schemas.Schematron.Tests.Integration/Conformance/Engine/known-failure-links.txt` with its issue and its reason,
  separated by tabs; a baseline entry without a line, or a line without an entry, fails the test.
- **Limitation:** the case reader keeps the text of an assertion and not its namespace declarations, so the engine declares the prefix
  `svrl` for the assertions; every assertion of the pinned release uses this prefix only.

## eForms SDK (`eforms-sdk.json`)

The eForms SDK is pinned by its release tag `1.16.1` (CC-BY-4.0); the runner lives in
`tests/NetEvolve.Schemas.Schematron.Tests.Integration/Goldens/EformsSdk`. The `subPath` is the SDK root, so the static rule set is
`schematrons/static/complete-validation.sch` and the notices and expected reports are in `examples/notices` and `examples/reports`.

- **Byte stability:** GitHub generates the tag archive on request and does not promise byte-identical output over time. If the
  checksum stops matching while the tag is unchanged, download the archive for the same tag again, verify its content, and update
  `sha256`. The archive is about 330 MB uncompressed, so a change of this manifest invalidates the cached archive of every suite
  that shares the cache.
- **Selection:** the 92 example notices, including the `INVALID_*` notices, each with the expected report of the same name. The
  static rule set is used; the dynamic rule set fetches the changed notice over HTTP in its stage 6 and is not run.
- **Phase:** the phase of the expected report (`eforms-<subtype>`) selects the rules of the notice, as the SDK does. The rule set
  includes about 260 files, so the run raises `MaxExternalResources` to 1000; the default of 16 is meant for untrusted input.
- **Comparison, rule ids:** one case per notice and validation stage in the test sets `stage-1` to `stage-5`, taken from the stage
  in the id of the active pattern. The failed assertions and successful reports are compared as a multiset of assertion id, role, and
  location. A notice that fires nothing on both sides is a case of the test set `valid`. Only findings of patterns that the expected
  report names as active are compared, because the reports of 1.16.1 predate some per-subtype patterns of the rule set.
- **Comparison, locations:** the engine writes the path of a node with `local-name()` and `namespace-uri()` steps and a position on
  every step; the reference writes prefixed names (the root too, since 1.16.1), and a position only where siblings of the same name
  exist. Both are brought to the form of the reference with `[1]` and the root prefix removed. An attribute
  context is written as `/@name` on both sides.
- **Comparison, text:** a separate verdict in the test set `text`: the findings that both sides share must carry the same text with
  collapsed white space.
- **Baseline:** `tests/conformance/baselines/eforms-sdk/<test set>.txt` lists the known failures; each entry has a line in
  `known-failure-links.txt` of the same folder with its issue and its reason, separated by tabs. Regenerate the files with the
  explicit test `EformsSdkBaselineTests.Baseline_Regenerate` after a deliberate change.

## XSpec Schematron scenarios (`xspec.json`)

The XSpec project is pinned by its release tag archive (`v4.1.2`, MIT license) with the `subPath` `xspec-4.1.2`. The reader and the
runner live in `tests/NetEvolve.Schemas.Schematron.Tests.Integration/Conformance/Xspec`; the class `XspecConformanceTests` is explicit and
selected by the conformance category.

- **Selection:** every `.xspec` file below `test` and `tutorial` whose path names Schematron. A test set is one such file, named by its path
  with `/` replaced by `-` and without the extension. A case is one declarative expectation: `x:expect-assert`, `x:expect-not-assert`,
  `x:expect-report`, `x:expect-not-report`, or `x:expect-valid`, with `id`, `role`, `location`, `count`, and text content. `x:import` adds the
  scenarios of the imported file, and the parameter `phase` (also `schxslt:phase`) selects the phase.
- **Exclusions:** every skipped file, scenario, or expectation keeps its reason in the selection result. Left out are everything that needs
  an XSLT or XQuery processor (`x:variable`, `x:call`, `x:helper`, `x:expect`, `x:like`, `x:expect-rule`, other parameters, `x:context/@select`,
  placeholders and value templates in a context), `pending` and `shared` scenarios, a file without a `schematron` attribute, a file that is not
  well formed XML 1.0, and the files listed in `XspecReader.ExcludedPaths`, which test XSpec itself (error handling, pending, focus, and
  failing expectations on purpose).
- **Outcome rules:** the SVRL output decides, as in XSpec. An id or role is the one of the assertion, else the one of the nearest preceding
  rule, else the one of the nearest preceding pattern. A location is an XPath expression whose selected node must equal the node of the
  location in the SVRL. The negative expectations and `x:expect-valid` also require that a rule fired. `x:expect-valid` fails on a failed
  assertion or a successful report without a role or with the role `error` or `fatal`, and tolerates every other role.
- **Baseline:** `tests/conformance/baselines/xspec/<test set>.txt` lists the known failures of one `.xspec` file as `<test set>/<case>`, one per
  line, and only files with failures have one. Each entry has a line in
  `tests/NetEvolve.Schemas.Schematron.Tests.Integration/Conformance/Xspec/known-failure-links.txt` with its issue and its reason, separated by
  tabs. Regenerate the files with the explicit test `XspecConformanceTests.Baseline_Regenerate` after a deliberate change.
- **Limitation:** XSpec compiles the schema to XSLT and runs the scenario on it; here the schema runs on the library validator. A scenario that
  XSpec reports as failed on purpose, or that checks XSpec itself, is excluded, not counted as a failure of the library.

## OASIS XLIFF 2.1 (`xliff.json`)

The OASIS XLIFF TC repository is pinned by commit archive (`.../archive/<commit>.zip`) with the `subPath`
`<archive-root>/xliff-21`. The archive is about 45 MB. GitHub does not promise byte-identical generated archives;
the limitation of `xsts.json` applies. The runner lives in
`tests/NetEvolve.Schemas.Schematron.Tests.Integration/Goldens/Xliff`.

- **Selection:** every `.xlf` file of the `valid` and `invalid` folders of `test-suite/core` and `test-suite/modules`
  (221 cases). The `in-out` folder holds no verdict and is not selected.
- **Verdict:** the folder is the expected verdict. The observed verdict is the XSD step (core and module schemas in one
  validator) and the Schematron step (all nine rule sets, as the upstream NVDL script attaches them to every document)
  together.
- **Rule sets:** the rule sets declare internal entities in a document type declaration; the runner builds them with
  the DTD processing opt-in (`WithDtdProcessing`).
- **Known failures:** 41 cases, each linked to its issue in `XliffRun.KnownFailures` (#1362, #1363).

## W3C XInclude test suite (`xinclude.json`)

The W3C XInclude test suite (`XIncl20060927.zip`, a static W3C file; W3C test suite licence) is pinned by checksum. The archive
holds CVS folders, which the runner never reads. The runner lives in
`tests/NetEvolve.Schemas.Schematron.Tests.Unit/Loading/XInclude/Suite` and drives the internal XInclude resolver of the Schematron
loader, because the resolver is not public API.

- **Catalog:** `testdescr.xml` lists 174 cases of five contributors (`Imaq`, `FourThought`, `Nist`, `EdUni`, `Harold`). A case has
  the type `success` or `error`, optional `features`, and a reference result under `result/`.
- **Comparison:** the resolver reads every resource through a sandboxed file resolver rooted at the suite. A `success` case passes
  when the merged tree equals the reference result: names compare as expanded names, attributes in ascending order, and
  namespace declarations and the document type are ignored. An `error` case passes when the input is not well formed or the
  resolver reports a problem.
- **Exclusions:** cases with the feature `unexpanded-entities` or
  `unparsed-entities`, and the four cases that read a live http resource, are skipped with their reason. Shorthand pointers and the
  `element()`, `xmlns()` and `xpointer()` schemes are supported and run; a location set is spliced in document order, and a comment, processing instruction, text or document node is included. Included documents and inputs with a document type declaration are read without loading external entities. A shorthand pointer finds an element through an attribute that the internal subset types as `ID`; an external subset is not read. The baseline is empty.
- **Baseline:** `tests/conformance/baselines/xinclude/<contributor>.txt` lists the failed cases of one contributor folder.
  `known-failure-links.tsv` links each entry to its issue and reason, separated by tabs; an entry without a line, or a line
  without an entry, fails the test.
- **Run:** `XIncludeConformanceTests` is explicit and in the `Conformance` category; the baseline guard
  `XIncludeKnownFailureTests` needs no download.

## libxml2 regression corpus (`libxml2.json`)

The libxml2 source archive is pinned by tag (`v2.15.4`, MIT licence): `https://github.com/GNOME/libxml2/archive/refs/tags/v2.15.4.tar.gz`
with the `subPath` `libxml2-2.15.4`. Only three sub-trees whose expectations do not depend on libxml2 output formats are run. Pairs
of input and expectation are matched by path convention, because the corpus has no catalog.

- **Byte stability:** GitHub generates tag archives on request and does not promise byte-identical output over time (two
  downloads on 2026-11-26 had the same SHA-256). If it changes, re-pin as described for QT3.
- **URI (`test/URI/uri.data`, `result/URI/uri.data`):** each line is resolved against `http://foo.com/path/to/index.html?orig#help`
  with the internal reference resolver and compared with the result line; `::ERROR::` expects a refused reference. The parse-only
  files `*.uri` (no base, normalization only) are not run. The runner lives in `tests/NetEvolve.Schemas.Tests.Unit/Resources/Libxml2`.
- **Regexp (`test/regexp/*`, `result/regexp/*`):** every pattern runs on the XSD dialect of the regex engine. A line with `=>` (or the
  first line of a file) is a pattern that must compile or, when the result says `failed to compile`, must not; the lines that follow
  are inputs that must match as a whole (`Ok`) or must not (`Fail`). As in the libxml2 driver, blank lines and `#` lines are skipped
  and a pattern that does not compile ends the file. The case id is `<file>/<pattern>/<input>` (one-based). The runner lives in
  `tests/NetEvolve.Schemas.Xml.Tests.Integration/Libxml2`.
- **Errors (`test/errors/*.xml`):** a document must be rejected by the pipeline reader (DTD processing on, no external access)
  when its message file `result/errors/<name>.err` holds a parser, namespace, or I/O error; a document with warnings only, or
  without a message file, must be accepted. The `.ent` and `.str` result variants, `test/errors10`, and the message texts are not
  compared (libxml2-specific).
- **Baselines:** `tests/conformance/baselines/libxml2-<tree>/<test set>.txt` lists known failures; the URI and regexp trees have none.
  `libxml2-errors/known-failure-links.tsv` gives each entry `#issue` (engine defect) or `leniency` (deliberate difference from
  libxml2) and its reason, separated by tabs; an entry without a line, or a line without an entry, fails the guard
  `Libxml2KnownFailureTests`, which needs no download.
- **Run:** the tests in `Libxml2ConformanceTests` and `Libxml2UriConformanceTests` are explicit and in the `Conformance` category;
  `Baseline_Regenerate` rewrites the baseline files after a deliberate change.
- **Out of scope:** `test/c14n` (Canonical XML is not implemented), `test/xmlid`, SAX dumps, and message files.

## parse-number-fxx test data (`parse-number-fxx.json`)

The parse-number-fxx test data (Apache-2.0, no tags, last push 2022) is pinned by its commit archive, `.../archive/<commit>.zip`,
with the `subPath` of its `data` folder; the archive is about 96 MB. The runner lives in
`tests/NetEvolve.Schemas.Xml.Tests.Unit/Datatypes/Floating` and checks `XsdFloatingPoint.ParseDouble` and `ParseSingle`.

- **Format:** one case per line: the hexadecimal bit patterns of the expected float16, float32 and float64 at the columns 0, 5 and 14,
  then the input string from column 31. The float16 column is not used.
- **Comparison:** an input in the lexical space of finite `xs:double` and `xs:float` values (an `xs:decimal` mantissa with an optional
  integer exponent) must parse with the exact expected bits of float32 and float64. An input outside it (hex floats, `inf`, `nan`) must be
  rejected by both parsers. The XSD 1.0 lexical rules apply.
- **Baseline:** empty. `ParseNumberFxxConformanceTests` runs every data file as one test and fails on any differing line.
- **Run:** the full corpus is read, which takes about one minute. The tests are explicit and in the `Conformance` category; the
  line check `ParseNumberFxxTests` needs no download.

## Generated README figures

The conformance figures of the package READMEs (pass counts, rates, known failures, baseline entries) are never edited
by hand. They sit between the markers `<!-- conformance:ID:begin -->` and `<!-- conformance:ID:end -->` and are
generated by `tests/NetEvolve.Schemas.Conformance.Report` from two inputs: the JSON Lines report of a conformance run
(`SCHEMAS_CONFORMANCE_REPORT`, one line per case; see `ConformanceReportFile`) and the committed baselines. The
figures are those of one target framework leg (`--framework`, default `net10.0`, the leg the Conformance workflow
runs). The tests of the READMEs check only that a block is present and well formed, and the selected case counts are
read from the selection files, so a feature or fix PR that changes a baseline or a selection edits no figure.

| Block     | README                                  | Source suites                                                          |
| --------- | --------------------------------------- | ---------------------------------------------------------------------- |
| `xpath20` | `src/NetEvolve.Schemas.XPath/README.md` | `NetEvolve.Schemas.XPath` and `tests/conformance/baselines/qt3`        |
| `xsd10`   | `src/NetEvolve.Schemas.Xsd/README.md`   | `NetEvolve.Schemas.Xsd XSTS 1.0 schema tests` and `... instance tests` |
| `xsd11`   | `src/NetEvolve.Schemas.Xsd/README.md`   | `NetEvolve.Schemas.Xsd XSTS 1.1 schema tests` and `... instance tests` |
| `xpath3-tiers` | `src/NetEvolve.Schemas.XPath/README.md` | `NetEvolve.Schemas.XPath XPath 3.0 tier` and `... XPath 3.1 tier`, the baselines `qt3-xp30` and `qt3-xp31` |
| `xml-suite`, `xml-reader` | `src/NetEvolve.Schemas.Xml/README.md` | `NetEvolve.Schemas.Xml` and `tests/conformance/baselines/xmlconf` |
| `xml-editions` | `src/NetEvolve.Schemas.Xml/README.md` | `NetEvolve.Schemas.Xml (editions one to four)` |
| `xml-validation` | `src/NetEvolve.Schemas.Xml/README.md` | `NetEvolve.Schemas.Xml (DTD validation)` |
| `schematron-suite`, `schematron-sets` | `src/NetEvolve.Schemas.Schematron/README.md` | `NetEvolve.Schemas.Schematron`, per test set, and `tests/conformance/baselines/schematron-conformance` |
| `schematron-xliff` | `src/NetEvolve.Schemas.Schematron/README.md` | `NetEvolve.Schemas.Schematron (XLIFF 2.1 goldens)` |
| `schematron-stage4` | `src/NetEvolve.Schemas.Schematron/README.md` | `NetEvolve.Schemas.Schematron (stage 4 goldens)` |
| `schematron-en16931`, `schematron-en16931-extended` | `src/NetEvolve.Schemas.Schematron/README.md` | `NetEvolve.Schemas.Schematron (EN 16931 goldens)` and its `edifact` and `ubl-testfiles` test sets |
| `root` | `README.md` | the rate table of all of the suites above (Xml, XPath, XSTS, Schematron, EN 16931) |

Refresh the figures from a real run (run from the repository root; the report folder must be empty before the run, the
runs append):

```powershell
$env:SCHEMAS_CONFORMANCE_REPORT = "$PWD/conformance-report"
$env:GITHUB_STEP_SUMMARY = "$PWD/summary.md"
dotnet test --project tests/NetEvolve.Schemas.XPath.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/Qt3ConformanceTests/*"
dotnet test --project tests/NetEvolve.Schemas.Xsd.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/XstsConformanceTests/*"
dotnet test --project tests/NetEvolve.Schemas.Xml.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/*XmlConfSuiteTests/*"
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*Conformance*/*/*"
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/Stage4GlobalsTests/*"
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/En16931GoldenTests/*"
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/En16931ExtendedGoldenTests/*"
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/XliffGoldenTests/*"
dotnet run --project tests/NetEvolve.Schemas.Conformance.Report --configuration Release -- --report conformance-report
```

`--blocks id,id` renders only the named blocks, so the runs of the other blocks can be left out (the `xpath3-tiers` block
needs the tier runs, which are expensive). The generator is idempotent. `--check` rewrites nothing and exits with 1 when a block differs, printing the committed
and the generated lines of every stale block. The reports are only written while `GITHUB_STEP_SUMMARY` is set, because
the XSD part rows are published through the job summary path. Run the explicit XSTS tests with the class filter
`XstsConformanceTests` and never run a whole `Qt3Xp3ConformanceTests` class: its `Baseline_Regenerate` test deletes the
baselines.

The `Conformance` workflow refreshes the figures itself: after a merge to `main` that changes a file of
`tests/conformance/baselines` or a manifest `tests/conformance/suites/*.json`, and on demand, never on a pull request.
Its job `Refresh README figures` runs the generator on the report of the run and commits the changed blocks to `main` as
`chore(conformance): refresh the conformance figures [skip ci]`. A change that moves a figure without touching these
paths (a selection, a golden case) is picked up by the next such run, or at once by a manual run of the workflow on
`main`. The push uses the deploy key `conformance-figures` (secret `CONFORMANCE_FIGURES_DEPLOY_KEY` of the environment
`conformance-figures`, which only runs on `main` can use); the ruleset of `main` admits deploy keys as bypass actors.
The commands above remain for a local refresh.

Not generated yet: the packaging READMEs (they state no figures) and the remaining Schematron rule-set rows. The test
`Readmes_StateNoConformanceFigureOutsideAGeneratedBlock` fails when a README states a percentage or a pass count outside a block.

## W3C XSLT 3.0 test suite, streaming sets (`xslt30-test.json`)

The W3C XSLT 3.0 test suite (`https://github.com/w3c/xslt30-test`) is pinned by commit (`fddf1cf9`), not by branch. The archive is the
GitHub commit-SHA archive `.../archive/<commit>.zip`; the manifest carries its SHA-256 and the `subPath` `xslt30-test-<commit>`. The same
byte-stability limitation as for `qt3.json` applies: if GitHub changes its archive format, the fetch fails with a checksum mismatch even
though the commit is unchanged; re-pin by downloading the archive for the same commit and updating `sha256`. The harness lives in
`tests/NetEvolve.Schemas.Schematron.Tests.Unit/Conformance/Xslt30` (it needs the internal stylesheet runner), the tests are explicit and in the
`Conformance` category.

- **Selection:** read from `catalog.xml`: every test set whose name starts with `strm` or whose file lies under `tests/strm/`. A case is
  excluded only when a dependency cannot be met: the library reports `system-property('xsl:is-schema-aware')` as `no`, so cases with the
  feature `schema_aware` (160 cases in 15 sets) are excluded, and so would be cases limited to XSLT 1.0 or 2.0 (none in these sets). Every
  exclusion keeps its reason in the selection result. Everything else that does not pass is a known failure, not an exclusion.
- **Engine:** `XsltStylesheetRunner` (the runner behind `fn:transform`) with the default streaming mode (`Fallback`) for every case. A pass under
  `Fallback` proves the result, not that the case streamed; cases that expect `XTSE3430` fail unless the runner raises that code. The stylesheet and
  the documents it loads are served as streams by a resolver that reaches the suite folder and nothing else. The document of a source with the role `.`
  is read to a tree and given as the global context item.
- **Assertions:** `assert-xml` (canonical text, attribute order ignored), `assert` (XPath 3.1 with the result document as the context item and `$result`),
  `assert-string-value`, `error`, `all-of`, and `any-of`. An `error` assertion passes only when the runner names the expected code in its message
  (`; XTSE3430: ...` or `(XTDE0040)`); `code="*"` accepts only a failure that carries a code of the specifications, never a case that did not run, a
  limit, an unexpected exception, or a not-supported diagnostic. Every other assertion kind (`assert-message`, `assert-result-document`, the
  serialization assertions) fails with a reason and is never counted as a pass. A case with a package does not run, and a case without an initial
  template, mode, or source runs the default initial template. Static parameters are passed as `static-params`.
- **Not selected:** the sets `sf-map-new` (12 cases) and `sx-PathExpr` (1 case) lie under `tests/strm` but are not listed in `catalog.xml`, so the
  catalog-driven selection does not take them.
- **Baseline:** `tests/conformance/baselines/xslt30-streaming/<test-set>.txt` lists every included case of one test set that does not pass, as
  `<test-set>/<case-name>`. A case that passes but is still listed fails the run. Regenerate the files with the baseline writer
  (`Xslt30BaselineRegenerationTests.Baseline_Regenerate`, explicit) after a deliberate change; it also prints the most frequent failure reasons.
