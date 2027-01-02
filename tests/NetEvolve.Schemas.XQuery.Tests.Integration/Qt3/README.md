# QT3 runner for XQuery 1.0, 3.0 and 3.1

Runs the XQuery selections of the three language levels of the pinned QT3 suite (`tests/conformance/suites/qt3.json`) through the XQuery engine and compares it with
the known-failure baselines in `tests/conformance/baselines/qt3-xq10/`, `qt3-xq30/` and `qt3-xq31/`. The type names
say `Xq10` for history; the level is a parameter (`XQueryVersion`).

## Reuse

The runner, the assertion checkers, and the environment reader of the XPath conformance work (`tests/NetEvolve.Schemas.XPath.Tests.Integration/Qt3`)
are linked by name in the project file; no test class is linked, so nothing runs twice. The XQuery runner adds only the selection, the engine,
the links, and the conformance tests.

## Selection

- A case is an XQuery 1.0 case when it carries a `spec` dependency and every `spec` dependency (test set and test case, combined with AND)
  accepts `XQ10` or `XQ10+`. An XQuery 3.0 case is one whose every `spec` dependency accepts `XQ30`, `XQ30+` or `XQ10+`; the exclusions
  are the same, except the two `treat-as` cases and the two deviations of #2933, which XQuery 3.0 does not exclude; `higherOrderFunctions` and `moduleImport` are included. An XQuery 3.1 case is one whose every `spec` dependency accepts `XQ31`, `XQ31+`, `XQ30+` or `XQ10+`, with the same exclusions as XQuery 3.0 (a case marked `XQ30` only is not a 3.1 case). A case without a `spec` dependency, or for another language or version, is not applicable and is not counted.
- `Selection/Qt3Xq10Exclusions.cs` lists the exclusions with a reason each: decision D5 of #2292 (Update, Scripting, Full Text, schema-aware
  features, static typing, serialization, `fn:collection`) and the host limits that the XPath
  runner already excludes (namespace axis, a host collation, XML 1.1, XSD 1.1, a normalization form), and the cases whose query uses the year `25252734927766555`, which has 17 digits and is within the documented year limit of the library (decision of #889), at every level the case `op-subtract-yearMonthDuration-from-dateTime/cbcl-subtract-yearMonthDuration-from-dateTime-002`, whose result year has 17 digits as well (same decision), and the two cases `prod-TreatExpr/treat-as-26` and `-27`, which need the one-argument `fn:string-join` of XPath 3.0 (decision of #2873), and `fn-normalize-unicode-11`, `-11-6-0` and `-11-6-2`, which expect no decomposition for code points unassigned in Unicode 5.2, 6.0 or 6.2, while `fn:normalize-unicode` uses the newer pinned Unicode version (decision of #3292), and, for XQuery 1.0 only, `fn-subsequence-mix-args-025`, which uses the simple map operator of XPath 3.0, and `K2-DirectConElemContent-35`, which expects the construction mode `preserve` as the default, while the implementation-defined default is `strip` (decision of #2933), and, for XQuery 4.0 only, `fn-system-properties-supports-file-library`, which expects the file library outside the file test sets, where the run denies file access (decision of #3574). An excluded case is reported as skipped,
  with its reason.
- A case with `module` entries (in the case or in its environment) is run, not excluded: the engine reads no file itself, so the runner passes a
  resolver that serves exactly the modules the case lists, by target namespace, or by location hint when the import has one
  (`Engine/Qt3Xq10ModuleResolver.cs`). The files come from the pinned suite.
- Update, Scripting and Full Text match no case of the pinned suite today; the entries record the decision.

## Schema awareness

The XQuery 3.0 and 3.1 runs opt in to schema awareness per case (#3521). A query case gets a schema resolver that serves the `schema` elements of its environment by namespace, never a location hint and no file beyond them, and the validator of its environment in the slot of the `validate` expression (not the document validator slot, which the 3.x runs leave unset). A case that expects `XQST0009` or `XQST0075`, or that carries the dependency `schemaImport` or `schemaValidation` with `satisfied="false"`, describes a processor without the feature and runs without the opt-in, so it keeps passing. The assertion expressions, XQuery 1.0 and XQuery 4.0 are unchanged. The exclusions of decision D5 stay, so no case is newly selected.

## Baselines and links

- `tests/conformance/baselines/qt3-xq30/<test set>.txt` lists the failing XQuery 3.0 cases. Its links file is described below. Regenerate it with `Qt3Xq10BaselineRegenerationTests.Baseline_RegenerateXQuery30`. A case shared with XQuery 1.0 is
  recorded in both directories, because the two levels run it with different grammars.
- `tests/conformance/baselines/qt3-xq31/<test set>.txt` lists the failing XQuery 3.1 cases, and is regenerated with `Baseline_RegenerateXQuery31`. The 3.0 slices of #47 and the 3.1 slices of #48 shrink it. A case shared with a lower level is recorded in each directory.
- `tests/conformance/baselines/qt3-xq10/<test set>.txt` lists the included cases that fail, one file per test set that has an included case.
- `known-failure-links.tsv` of each of the three directories links every entry to the open issue that fixes it; a test fails when an
  entry has no link or the issue is not in `known-open-issues.lst`. The test needs no network.
- A slice that makes cases pass removes their ids from the baseline files and their lines from the links file; an unexpected pass fails the run.
- Regenerate with the explicit test `Qt3Xq10BaselineRegenerationTests.Baseline_Regenerate`. It rewrites the files with the baseline writer and
  fails when a case has no issue to link. XQuery 1.0 derives the issue by rule (`Links/Qt3Xq10Links.cs`); XQuery 3.0 and 3.1 keep the links the
  files already have, so a new failure is added to the file by hand first.

## Rate

The conformance tests (category `Conformance`, explicit) add one row to the job summary, `NetEvolve.Schemas.XQuery XQuery 1.0`, one for `XQuery 3.0`, and one for `XQuery 3.1`: the passing and
the applicable cases, the pending (baselined) cases, and the skipped (excluded) cases.

Note: some cases expect a static error such as `XPST0003` and pass today only because the syntax is not implemented yet. They stay passes; a
slice that implements the syntax makes them pass for the right reason or reports them.
