# QT4 runner for XQuery 4.0

Runs the XQuery 4.0 selection of the pinned QT4 suite (`tests/conformance/suites/qt4.json`) through the XQuery engine at the level `XQueryVersion.V40` and compares it with the
known-failure baselines in `tests/conformance/baselines/qt4-xq40/`. It is the XQuery runner of the QT3 slices (`../Qt3`) with one more level, not a third runner: the selector,
the engine, the suite helper, and the baseline writer take the level as a parameter, and only the suite manifest and the baseline directory differ.

## Selection

- A case is an XQuery 4.0 case when it carries a `spec` dependency and every `spec` dependency (test set and test case, combined with AND) accepts `XQ40`, `XQ40+`, `XQ31+`,
  `XQ30+` or `XQ10+`; `satisfied="false"` negates. The values were counted against the catalog of the pinned suite: `XQ40` does not occur today, and the exact
  values `XQ10`, `XQ30` and `XQ31` mean "up to that version" and do not accept 4.0. The QT3 cases that remain valid under 4.0 are the cases of the QT4 suite with
  a lower `XQ*+` value; the QT3 suite is not run a second time at this level. XPath-only, XSLT-only and Update Facility values (`XP*`, `XT*`, `XQUF*`) are not XQuery 4.0 values.
- The exclusions are those of the lower levels (`../Qt3/Selection/Qt3Xq10Exclusions.cs`): decision D5 of #2292 and the host limits of the XPath runner. Update, Scripting and Full Text stay excluded.
- The expressions of the harness (assertions, parameter selects) are compiled at level 4.0 in this run.

## Baselines and rate

- `tests/conformance/baselines/qt4-xq40/<test set>.txt` lists the failing XQuery 4.0 cases, one file per test set with an included case (empty when all pass). The 4.0 slices of #49 shrink it.
  A case shared with a lower level is recorded in each baseline directory, because the levels run it with different grammars.
- Regenerate it with the explicit test `Qt4Xq40BaselineRegenerationTests.Baseline_RegenerateXQuery40`, which uses the baseline writer.
- `known-failure-links.tsv` links every entry to the open issue that fixes it (case id, `#issue`, reason, tab separated), and `known-open-issues.lst` lists those issue numbers; a test
  (`Qt3Xq10LinkTests`, level 4.0) fails when an entry has no link, when a link names an issue outside the list, and when a line of the links file has no baseline entry. The test needs no network.
  The baseline writer keeps the link of every case that still fails and drops the link of a case that passes now; a new failure has no link, so the writer throws until the line is added by hand.
  A slice that makes cases pass removes their ids from the baseline files and their lines from the links file.
- `Qt4Xq40ConformanceTests` (explicit, category `Conformance`) runs one test per test set and fails on a regression and on an unexpected pass. It adds the row
  `NetEvolve.Schemas.XQuery XQuery 4.0` to the job summary, the rate line of XQuery 4.0.
