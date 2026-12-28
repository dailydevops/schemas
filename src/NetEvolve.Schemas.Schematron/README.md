# NetEvolve.Schemas.Schematron

[![NuGet Version](https://img.shields.io/nuget/v/NetEvolve.Schemas.Schematron.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.Schematron/)
[![NuGet Downloads](https://img.shields.io/nuget/dt/NetEvolve.Schemas.Schematron.svg)](https://www.nuget.org/packages/NetEvolve.Schemas.Schematron/)
[![License](https://img.shields.io/github/license/dailydevops/schemas.svg)](https://github.com/dailydevops/schemas/blob/main/LICENSE)

Validates XML documents against ISO Schematron schemas. A schema is compiled once into an immutable, thread-safe validator; a validation reports every failed `assert` and every successful `report` as an issue, and can also write the run as SVRL (Schematron Validation Report Language). The implemented edition is ISO/IEC 19757-3:2025, and a schema without `schematronEdition` keeps the semantics of the earlier edition.

## Features

- ISO Schematron 2025 and 2016 - the edition is detected from `schematronEdition`, see [Edition detection](#edition-detection)
- Compiled, thread-safe validators - build once with `SchemaValidator.ForSchematron`, validate many documents from many threads
- Single document pass - the rule contexts of the active patterns are matched in one pass over a document
- Phases and parameters - select a phase with `WithPhase` and set a `param` with `WithParameter`
- SVRL output - `SvrlReportSink` writes the events of a run as 2016-compatible SVRL plus the 2025 grammar
- Query bindings - `xslt`, `xslt1`, `xslt2`, `xslt3`, `xslt4`, `xpath`, `xpath2`, `xpath3`, `xpath31`, and `xpath4` on the XPath engine of `NetEvolve.Schemas.XPath`, and `stx` as a streaming subset, see [Query bindings](#query-bindings)
- A subset of XSLT 2.0 in a schema - functions, keys, variables, and the instructions of their bodies, see [XSLT constructs](#xslt-constructs)
- Deny-by-default resources - `include`, `extends`, and `xi:include` reach nothing unless a resolver is set, see [Resolvers and security defaults](#resolvers-and-security-defaults)

## Installation

### NuGet Package Manager

```powershell
Install-Package NetEvolve.Schemas.Schematron
```

### .NET CLI

```bash
dotnet add package NetEvolve.Schemas.Schematron
```

### PackageReference

```xml
<PackageReference Include="NetEvolve.Schemas.Schematron" Version="x.y.z" />
```

`x.y.z` stands for a released version; the available versions are listed on the [package page on nuget.org](https://www.nuget.org/packages/NetEvolve.Schemas.Schematron).

## Quick Start

`SchemaValidator.ForSchematron` is a C# 14 extension member of the `SchemaValidator` anchor of the core package. It takes the schema as a `Stream`, `ReadOnlySpan<byte>`, `ReadOnlySpan<char>` (a `string` binds to it), `ReadOnlySequence<byte>`, or `ReadOnlySequence<char>`, and an optional `systemId`, the base URI of the schema that `include` resolves against. Nothing is read or compiled by the call: a stream is read from its current position at `Build` and never disposed, and spans and sequences are copied once. Every problem of the schema surfaces at `Build` or `BuildAsync` as one `SchemaCompilationException` that carries the issues. The builder is not thread-safe; the validator it builds is.

The samples in this readme run in an async method that has a `CancellationToken cancellationToken`. They need these namespaces:

```
using System.Buffers;
using System.Text;
using NetEvolve.Schemas;
using NetEvolve.Schemas.Resources.FileSystem;
using NetEvolve.Schemas.Schematron.Svrl;
```

A failed `assert` is an issue with severity `Error` and the code `NES3400`; a successful `report` is an issue with severity `Warning` and the code `NES3401`, so a document that only fires reports is still valid. The message is the rendered text of the assertion, the constraint is the `id` of the assertion, and the location is the position of the reported node, with the `systemId` of the document as its source.

```csharp
const string schema = """
    <sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt2">
      <sch:pattern id="totals">
        <sch:rule id="order" context="order">
          <sch:assert id="total-limit" test="number(@total) le 100">The total <sch:value-of select="@total"/> exceeds 100.</sch:assert>
          <sch:report test="number(@total) = 0">The total is zero.</sch:report>
        </sch:rule>
      </sch:pattern>
    </sch:schema>
    """;

var validator = await SchemaValidator.ForSchematron(schema).BuildAsync(cancellationToken);
var result = await validator.ValidateAsync(
    """<order total="150"/>""".AsMemory(),
    "file:///orders/1.xml",
    cancellationToken
);
```

Here `result.IsValid` is `false`, and `result.Issues` holds one issue: `NES3400`, severity `Error`, the message `The total 150 exceeds 100.`, the constraint `total-limit`, and the location `file:///orders/1.xml` at line 1, column 1.

## Usage

The builder sets the phase with `WithPhase`, the parameters with `WithParameter`, the limits of the core package with `WithLimits`, and the resolver for external resources with `WithResolver`. The validator is an `ISchematronValidator`, an `ISchemaValidator` of the core package that also exposes the effective model (`Schema`), the `Edition`, the `Phase`, the `EffectivePhase`, and the `Parameters`.

### Phases and parameters

`WithPhase` takes a phase `id`, `#ALL`, or `#DEFAULT` (the default: the `defaultPhase` of the schema, or `#ALL`). An unknown phase fails at `Build` with `NES3013`. `WithParameter` sets the value of a `param` of the schema; the last call per name wins, and an undeclared name fails at `Build` with `NES3112`. A parameter value is a literal string, never an expression. A global `xsl:param` with an `as` type (`xs:string`, `xs:boolean`, `xs:double`, or `xs:integer`) converts the value like an untyped atomic value, and a value that does not convert is `XTTE0590` at the first read; a parameter without `as` keeps the string, so an expression that compares it with a number converts it first. The element `param` belongs to the 2025 edition and needs `schematronEdition="2025"`.

```csharp
const string schema = """
    <sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" schematronEdition="2025" defaultPhase="basic">
      <sch:param name="limit" value="100"/>
      <sch:phase id="basic"><sch:active pattern="totals"/></sch:phase>
      <sch:phase id="strict"><sch:active pattern="totals"/><sch:active pattern="notes"/></sch:phase>
      <sch:pattern id="totals">
        <sch:rule context="order"><sch:assert test="number(@total) le number($limit)">Over <sch:value-of select="$limit"/>.</sch:assert></sch:rule>
      </sch:pattern>
      <sch:pattern id="notes">
        <sch:rule context="order"><sch:assert test="note">An order needs a note.</sch:assert></sch:rule>
      </sch:pattern>
    </sch:schema>
    """;

var validator = await SchemaValidator
    .ForSchematron(schema)
    .WithPhase("strict")
    .WithParameter("limit", "200")
    .BuildAsync(cancellationToken);
var result = await validator.ValidateAsync(
    """<order total="150"/>""".AsMemory(),
    cancellationToken: cancellationToken
);
```

Here the phase `strict` is active and the parameter `limit` is `200`, so the first pattern passes, and the only issue is the failed assertion of the second pattern.

### Entities in a schema

A schema document that starts with a document type declaration, as the OASIS XLIFF rule sets do with literal entities such as `<!ENTITY version "2.1">`, is rejected at `Build` with `NES1201` by default. `WithDtdProcessing(true)` reads the internal subset and expands its entities in titles, attributes, and messages (issue [#1361](https://github.com/dailydevops/schemas/issues/1361)). Only the internal subset is read: an external subset or an external entity is never fetched. The expansion stays bounded by `ValidationLimits.MaxEntityExpansion` and `MaxEntityDepth`, so an entity bomb fails the build. The switch covers the schema and the modules it includes, not the instance document, which still refuses a document type declaration.

### Global pattern-level variables

By default a `let` of a pattern or group is lexical: it is visible only inside its pattern, a `let` with the name of a schema-level `let` shadows it, and a reference from a later pattern or from the body of a stylesheet function fails at `Build` with `NES3300`. This follows the decided rule that an inner declaration shadows an outer one (design [#150](https://github.com/dailydevops/schemas/issues/150), EP-4). `WithGlobalPatternLets(true)` is an opt-in switch for rule sets that declare a variable in one pattern and read it elsewhere, such as the KoSIT XRechnung rules ([#615](https://github.com/dailydevops/schemas/issues/615)). When it is on, the `let` declarations of the patterns that the selected phase activates become schema-level variables, placed after the schema `let` declarations in document order:

- They are visible from every pattern, every rule, the values of global `xsl:variable` declarations, and the bodies of stylesheet functions and keys.
- A value can read the declarations that come before it; a forward reference stays `NES3300`.
- A `let` whose name is already declared as a schema `param`, a schema `let`, a global `xsl:variable` or `xsl:param`, or by another pattern fails at `Build` with `NES3200`.
- A phase `let` and a rule `let` still shadow a hoisted one, and the `let` of a pattern that the phase does not activate is not visible.

The switch is off by default and nothing changes for a schema that does not use it. In the conformance suite, the cases that read a pattern `let` from a later pattern or expect an error for a collision with a schema `let` follow the global reading only with the switch on; the default stays lexical, so they remain recorded deviations.

### SVRL

`SvrlReportSink` is an `ISchematronReportSink` that writes the events of a run as SVRL: 2016-compatible output plus the attributes and elements of the public 2025 grammar. It writes to an `IBufferWriter<byte>` (complete when the run finishes) or to a `Stream` (complete after `CompleteAsync`). `WithReportSink` returns a lightweight view of the validator that delivers the events of each validation to the sink; the view serves one validation at a time, and the validator it came from stays thread-safe. `SvrlWriterOptions` sets the encoding, the indentation, the namespace declarations, and the cap of the buffer of one active pattern (16 MiB by default; on overflow an `error` with `NES3500` replaces the fired rules and findings of that pattern, and the validation result is not affected).

```csharp
var output = new ArrayBufferWriter<byte>();
using var sink = new SvrlReportSink(output);
var schematron = await SchemaValidator.ForSchematron(schema).BuildAsync(cancellationToken);
var validator = schematron.WithReportSink(sink);

var result = await validator.ValidateAsync(
    """<order total="150"/>""".AsMemory(),
    cancellationToken: cancellationToken
);
var svrl = Encoding.UTF8.GetString(output.WrittenSpan);
```

Here `schema` is the schema of the first sample, and `svrl` holds a `svrl:schematron-output` document with the active pattern `totals`, the fired rule `order`, and the `svrl:failed-assert` `total-limit`.

### Query bindings

The `queryBinding` of the schema selects the language of the expressions. Names compare without regard to case, and a schema without `queryBinding` is bound as `xslt`. Any other name fails at `Build` with `NES3010`, which lists the supported names. The table lists every reserved name: supported, planned with its work package, or deferred with its DEF ID.

| Binding | Status | Notes |
| --- | --- | --- |
| `xslt` | supported | The default binding. XPath 1.0 compatibility mode on the XPath 2.0 engine; XSLT elements and the functions of XSLT are available. |
| `xslt1` | supported | As `xslt`. It is XPath 1.0 compatibility mode, not XSLT 1.0: the differences of XSLT 1.0 to XSLT 2.0 are not applied. |
| `xpath` | supported | XPath 1.0 compatibility mode. XSLT elements in the schema are ignored, and the functions of XSLT are not available. |
| `xslt2` | supported | XPath 2.0. XSLT elements and the functions of XSLT are available. |
| `xpath2` | supported | XPath 2.0. XSLT elements in the schema are ignored, and the functions of XSLT are not available. |
| `xslt3` | supported: the XSLT 3.0 instruction set with XPath 3.1 expressions ([#3097](https://github.com/dailydevops/schemas/issues/3097)) | Enabled by SCH-21 ([#378](https://github.com/dailydevops/schemas/issues/378), completed): the instruction registry is the one of `xslt2` and the XSLT 3.0 instructions are available, the expressions are read as XPath 3.1, as `fn:transform` reads them, so `||`, `!`, `let`, maps, arrays, inline functions, dynamic calls, and `function-lookup` are available, the 3.1 rules apply where they differ from 2.0, and `format-number` follows the picture rules of Functions and Operators 3.1. The cases of the suite for this binding are not selected and do not count in the conformance rate. |
| `xpath3` | supported | XPath 3.0 for every expression ([#378](https://github.com/dailydevops/schemas/issues/378)): inline functions and dynamic function calls compile, a map constructor is a static error. XSLT elements in the schema are ignored, and the functions of XSLT are not available. |
| `xpath31` | supported | As `xpath3`, with XPath 3.1: maps, arrays, and the arrow operator compile. |
| `xpath4` | supported: xpath4 (3.1 grammar plus the XPath 4.0 slices listed here) | As `xpath31`, plus every construct and function gated on `V40` on main, each with its pull request: the `otherwise` operator ([#2594](https://github.com/dailydevops/schemas/issues/2594)), the braced conditional `if (C) { T }` ([#2602](https://github.com/dailydevops/schemas/issues/2602)), the mapping arrow `=!>` ([#2606](https://github.com/dailydevops/schemas/issues/2606)), the pipeline operator `->` ([#2720](https://github.com/dailydevops/schemas/issues/2720)), the focus function `fn { E }` and `function { E }` ([#2611](https://github.com/dailydevops/schemas/issues/2611)), `fn` as a synonym of `function` ([#2618](https://github.com/dailydevops/schemas/issues/2618)), the operator synonyms `precedes`, `follows`, `×`, and `÷` ([#2622](https://github.com/dailydevops/schemas/issues/2622)), keyword arguments for inline and selected built-in functions ([#2648](https://github.com/dailydevops/schemas/issues/2648)), simple record types `record(*)`, `record()`, and `record(a as T, b)` in sequence types ([#2819](https://github.com/dailydevops/schemas/issues/2819)), and the functions `fn:replicate`, `fn:all-equal`, `fn:all-different` ([#2649](https://github.com/dailydevops/schemas/issues/2649)), `fn:foot`, `fn:trunk`, and `fn:items-at` ([#2647](https://github.com/dailydevops/schemas/issues/2647)). The ternary `C ?? T !! E` ([#2644](https://github.com/dailydevops/schemas/issues/2644)) is a project extension that is not part of the XPath 4.0 draft; it stays as a documented extension (decision on [#50](https://github.com/dailydevops/schemas/issues/50)). The remaining XPath 4.0 syntax and functions are a static error until the later slices of [#50](https://github.com/dailydevops/schemas/issues/50) land.
| `xquery` | deferred: DEF-34 ([#46](https://github.com/dailydevops/schemas/issues/46)) | |
| `xquery3` | deferred: DEF-35 ([#47](https://github.com/dailydevops/schemas/issues/47)) | |
| `xquery31` | deferred: DEF-36 ([#48](https://github.com/dailydevops/schemas/issues/48)) | |
| `xquery4` | deferred: DEF-37 ([#49](https://github.com/dailydevops/schemas/issues/49)) | |
| `xslt1.1` | supported | As `xslt1`, on the XSLT 1.1 W3C Working Draft of 24 August 2001 (never a Recommendation). The additions that a validator needs are the variable content as a node set (11.2), the parameters of `xsl:apply-imports` (5.6, 11.6), and namespace fixup (3.5); the engine has them under every XSLT binding, and `xml:base` (3.2) is applied where the engine applies it. The constructs for output and foreign code are the unsupported construct error: `xsl:document` with `href` (16.5), `xsl:script` and external objects (14.3, 14.4); the `xsl:output` attributes as attribute value templates (16) have no effect, because nothing is serialized. |
| `xslt4` | supported: the XSLT 3.0 instruction set with XPath 4.0 expressions ([#51](https://github.com/dailydevops/schemas/issues/51)) | The instruction registry and the functions are those of `xslt3`, and the expressions are read as `xpath4` reads them. The XSLT 4.0 draft is not a W3C Recommendation; the [XSLT 4.0 audit](https://github.com/dailydevops/schemas/blob/main/docs/schematron/xslt-40-audit.md) lists what of it is supported. Own test schemas with expected SVRL are the evidence, because no official suite exists for the binding ([#2781](https://github.com/dailydevops/schemas/issues/2781)): they cover the XSLT 3.0 subset (`xsl:function`, `xsl:for-each-group`, `xsl:decimal-format`) and the XPath 4.0 syntax that is merged. Limits: the functions `generate-id`, `unparsed-text`, and `unparsed-text-available` are not available under `xslt4` yet. |
| `exslt` | supported: [#68](https://github.com/dailydevops/schemas/issues/68) | The contract of `xslt1` plus the EXSLT modules. Implemented: Dates and Times (`date-time`, `date`, `time`, `year`, `leap-year`, `month-in-year`, `month-name`, `month-abbreviation`, `week-in-year`, `day-in-year`, `day-in-month`, `day-of-week-in-month`, `day-in-week`, `day-name`, `day-abbreviation`, `hour-in-day`, `minute-in-hour`, `second-in-minute`, `add`, `add-duration`, `difference`, `duration`, `seconds`, `sum`; namespace `http://exslt.org/dates-and-times`; years 0001 to 9999; `format-date`, `parse-date`, `week-in-month`, and `sort` are not implemented), Strings (`str:tokenize` and `str:split` return a sequence of strings instead of `token` elements, `str:replace` returns a string; `str:padding`, `str:align`, `str:concat`, `str:encode-uri`, `str:decode-uri` with UTF-8, ISO-8859-1, and US-ASCII; namespace `http://exslt.org/strings`), Common (`exsl:node-set` returns its argument, as the engine has no result tree fragments; `exsl:object-type`; namespace `http://exslt.org/common`), Sets (`set:difference`, `set:intersection`, `set:distinct`, `set:has-same-node`, `set:leading`, `set:trailing`; namespace `http://exslt.org/sets`), Math (`abs`, `sqrt`, `power`, `constant`, `log`, `exp`, `sin`, `cos`, `tan`, `asin`, `acos`, `atan`, `atan2`, `min`, `max`, `highest`, `lowest`; `random` is not implemented because it is not deterministic; namespace `http://exslt.org/math`, declare the prefix with `ns`), Regular Expressions (`test`, `match`, `replace`; namespace `http://exslt.org/regular-expressions`; the flags `g` and `i`; the expression is read in the XPath regex dialect, not ECMAScript, so ECMAScript-only constructs such as look-ahead raise FORX0002; `match` returns `match` elements of a new tree). Dynamic (`dyn:evaluate`, `dyn:map`, `dyn:sum`, `dyn:min`, `dyn:max`, `dyn:closure`; namespace `http://exslt.org/dynamic`; the functions reuse the machinery and the opt-in switch of `xsl:evaluate`, so each call raises an evaluation error unless `SchematronCompileOptions.AllowDynamicEvaluation` is on; the text compiles with the namespaces of the schema and no variables, `dyn:map` returns the concatenated results, `dyn:sum`, `dyn:min`, and `dyn:max` read the first item of each result as a number, and `dyn:closure` returns the nodes reachable by repeating the expression), Functions (`func:function` and `func:result`, aliases of `xsl:function` and `xsl:sequence` in the `http://exslt.org/functions` namespace; `func:result` takes its value from `select` only; `func:script` is not supported and is ignored). Every other EXSLT function raises XPST0017. |
| `stx` | supported, streaming subset ([#69](https://github.com/dailydevops/schemas/issues/69)) | The instance is streamed through an `XmlReader` and never read into a tree. A rule context and a `test` follow STX 1.0 patterns and expressions as published ([#69](https://github.com/dailydevops/schemas/issues/69)), restricted to the streamable subset. A rule context is a streamable pattern (child and descendant paths, attributes, node tests, one position-free attribute predicate per step) and a `test` a streamable expression over the matched node and its attributes; an attribute name `@p:n` is resolved through the `ns` declarations of the schema and matched by namespace name, not by the prefix of the instance, and an undeclared prefix is a build error. Everything that needs the document model is a build error, with no fallback: `let`, `param`, `value-of`, `copy-of`, `name` with a `path`, `subject`, `visit-each`, `documents`, and the `from` and `when` of a phase. A message holds text, `name`, and inline markup only. A finding carries the location path in the form of the document path, built from the reader events, and its diagnostics and properties carry their static text. No external conformance suite can verify the binding (schematron-conformance v2.0 has no stx cases), so no conformance suite runs against it and the unit tests cover it. |

The expressions run on the XPath engine of `NetEvolve.Schemas.XPath`, so its function library bounds what an expression can call. A rule context keeps XPath 2.0 semantics under every binding ([#838](https://github.com/dailydevops/schemas/issues/838)).

In XPath 2.0 expressions, the prefix `xs` is predeclared and bound to `http://www.w3.org/2001/XMLSchema`, so `xs:decimal(.)` works without an `ns` element, as it does in the reference implementation. A schema that declares its own `xs` through `ns` keeps that binding. No other prefix is predeclared, and expressions in XPath 1.0 compatibility mode are unchanged.

### Edition detection

The edition is read from the `schematronEdition` attribute of the `schema` element: an absent attribute and the value `2016` select the semantics of the earlier edition, the value `2025` selects the semantics of the 2025 edition, and any other value, compared exactly, fails at `Build` with `NES3009`. An element or an attribute that exists only in the 2025 edition, such as `param`, fails with `NES3008` unless the schema declares `schematronEdition="2025"`. The edition of the validator is `ISchematronValidator.Edition`, and the SVRL output carries `schematronEdition` for the 2025 edition only.

### Dependency injection

`AddSchematronValidator` and `AddKeyedSchematronValidator` (package `NetEvolve.Schemas.DependencyInjection`) register a lazily built singleton. `AddKeyedSchematronValidator` also accepts `KeyedService.AnyKey` as the key: the `schema` and `configure` callbacks then run once for each requested key and receive that concrete key, so one registration serves any number of keys, and each validator is cached per key. For example, resolving key `"invoice"` opens the schema for `"invoice"` only.

## XSLT constructs

Schematron lets a schema embed XSLT: stylesheet functions, keys, variables, and the instructions of their bodies. The package ships a subset of XSLT 2.0, delivered in five stages that the rule sets of real schemas need:

1. Stylesheet functions with the flow instructions of their bodies, decimal formats, and `format-number`.
2. Keys.
3. Stylesheet modules (`xsl:include`, `xsl:import`) and access to further documents.
4. Global variables and parameters, temporary trees, and `let` with element content.
5. Grouping, analysis of strings with regular expressions, and numbering.

### What a schema reaches today

The instruction engine (instruction registry, sequence sink, function table, key index, global table, module linker) is part of the package and covered by its unit tests, and the build of a schema hands the XSLT declarations to it. Under the bindings `xslt`, `xslt1`, `xslt2`, and `xslt3` the resolve stage follows `xsl:include` and `xsl:import` through the resolver of the builder, and the compile stage compiles `xsl:function`, `xsl:template` (named and matching), `xsl:key`, `xsl:accumulator`, `xsl:variable`, `xsl:param`, `xsl:decimal-format`, and `xsl:attribute-set` with the import precedence applied; any other `xsl:` element, such as `xsl:evaluate`, fails at `Build` with `NES3204`, the unsupported XSLT construct error. The compiled schema holds the tables; the global variables and parameters take part in a run, and a rule, a variable, or another function body calls a stylesheet function through an XPath expression ([#628](https://github.com/dailydevops/schemas/issues/628)), and the function `key` reads the `xsl:key` declarations of the schema in the XPath of a rule, a variable, or a function body ([#776](https://github.com/dailydevops/schemas/issues/776)); a pattern may start with `key('name', 'value')`, alone or followed by `/` or `//` and a relative pattern, as a rule context and as the `match` of `xsl:key` ([#780](https://github.com/dailydevops/schemas/issues/780)). Each argument is a string literal or a variable reference, and a `key` whose `match` reads the key itself fails with XTDE0640. Problems of a declaration that an included Schematron library holds are located at the principal schema, and without a line. A `let` with element content and a property with `xsl:copy-of`, `xsl:value-of`, `xsl:element`, `xsl:attribute`, `xsl:text`, `xsl:comment`, `xsl:processing-instruction`, `xsl:copy`, `xsl:if`, `xsl:choose`, `xsl:for-each`, `xsl:sequence`, `xsl:variable` (visible to its following siblings inside an enclosing instruction), or a literal result element are built and take part in a run (the Schematron inline elements `name`, `value-of`, `emph`, `dir`, and `span` may nest in these instructions ([#1594](https://github.com/dailydevops/schemas/issues/1594)), and the other instruction classes in a property follow in the slices of [#855](https://github.com/dailydevops/schemas/issues/855)); a `let` with element content binds the sequence of its child nodes, not a document node (maintainer decision of [#877](https://github.com/dailydevops/schemas/issues/877), which supersedes the decision of [#856](https://github.com/dailydevops/schemas/issues/856) for this case; a global `xsl:variable` with content still builds a document node); the suite case for it passes under `xslt1` and fails under `xslt2`, where `contains()` on the two-item sequence is a type error. With an `as` attribute of `xs:string`, `xs:boolean`, `xs:double`, or `xs:integer` the value is instead the single converted item of the content ([#853](https://github.com/dailydevops/schemas/issues/853)); empty content, more than one item, or a value that does not convert is the type error `NES3201`.

What does work are the XSLT functions in the expressions of a schema (`test`, `select`, `value`, `context`) under the bindings `xslt`, `xslt1`, `xslt2`, and `xslt3`: `current`, `system-property`, `function-available`, `element-available`, `type-available`, `format-number`, `generate-id`, and, inside `xsl:for-each-group`, `current-group` and `current-grouping-key`. Under `xslt3` alone, `current-merge-group` (with zero or one argument, the name of a merge source) and `current-merge-key` inside the `xsl:merge-action` of `xsl:merge` (XTDE3480 and XTDE3510 elsewhere, also in a function called from the action), `snapshot` and `copy-of` copy their argument nodes into new trees ([#45](https://github.com/dailydevops/schemas/issues/45)): `copy-of` keeps no ancestor, `snapshot` keeps the ancestors with their attributes and namespaces but not their other children; only the one-argument forms exist, and `copy-of` of an attribute or namespace node is `XTDE0420`. These functions do not exist under `xpath` and `xpath2`. The `xsl:decimal-format` declarations of the schema are handed to the run, so a named format formats as declared and a name without a declaration is XTDE1280 ([#882](https://github.com/dailydevops/schemas/issues/882)).

The functions `document`, `doc`, `doc-available`, `unparsed-text`, and `unparsed-text-available` load further documents and texts in the same expressions, under the bindings `xslt`, `xslt1`, `xslt2`, and `xslt3` (not under `xpath` and `xpath2`). A relative reference resolves against the base URI of the schema document (the system identifier it was read from), never against the instance, and `document` with a base node as second argument resolves against the base URI of that node. Every load goes through the resolver of the builder, which denies by default, and counts against `MaxExternalResources` for the run and `MaxResourceSize` for each resource. A denied, missing, or malformed resource is the error `FODC0002` (`FOUT1170` for `unparsed-text`, `XTRE1160` for `document`), and a reference with a fragment identifier is `FODC0005` (`XTRE1160` for `document`); a breached limit is reported as `NES0006` or `NES0007`. `doc-available` and `unparsed-text-available` return `false` instead of raising. The same URI yields the same node within one run, so `doc` and `document` agree on a node, also inside the body of a stylesheet function, and a run never shares documents with the next run.

Relative references resolve against the base URI of the expression: an `xml:base` on the element that holds it or on an ancestor, composed per RFC 3986 and resolved against the system identifier of the schema document, otherwise that system identifier; `document` with a base node uses the base URI of that node, `xml:base` of a loaded document included. Limitations of these functions: A fragment identifier is refused and not resolved against the document, the documents are read with the secure reader defaults (a document type declaration is refused). Nodes of different documents are ordered by the order in which the documents were loaded, so `<<`, `>>`, and the union of nodes from several documents are consistent. The limits of the validator can only lower the caps of the XPath package (16 resources, 16 MiB each) for these functions, never raise them.

The functions `unparsed-entity-uri` and `unparsed-entity-public-id` (with the optional second argument of XSLT 3.0, a node of the document) return the system or the public identifier of the unparsed entity of that name that the document type of the document of the context node declares, and the empty string for an unknown name ([#44](https://github.com/dailydevops/schemas/issues/44)). The document type is read only when the caller enables document type processing for the document; the secure defaults refuse it, so every name is then unknown. The result is a string, and the system identifier is returned as declared, without a resolution against the base URI of the declaration.

### Matrix of the registered constructs

Every entry of the instruction registry, with the stage that delivered it. The position is where the registry accepts the element: an instruction (in a sequence constructor), a declaration (top level), or a child of a parent instruction.

| Construct | Position | Stage | Notes |
| --- | --- | --- | --- |
| `xsl:function` | declaration | 1 | Overloads by arity. The `as` conversion of arguments and results covers every built-in atomic type. |
| `xsl:param` | child of `xsl:function` and `xsl:template`, or declaration | 1, 4, 5 | Stage 1: parameter of a function. Stage 5: parameter of a named template, read by `xsl:template` itself (see below). Stage 4: global parameter, valued by `WithParameter`, with a `select` default or a sequence constructor ([#1160](https://github.com/dailydevops/schemas/issues/1160)); with `static="yes"` the declaration is also a static parameter that the `use-when` conditions read ([#1524](https://github.com/dailydevops/schemas/issues/1524)). |
| `xsl:variable` | instruction, or declaration | 1, 4 | Stage 1: local variable. Stage 4: global variable with lazy evaluation and circularity detection. The value is the `select` attribute or, for a local variable, a sequence constructor (a temporary tree with a document node, or the converted sequence with `as`); the global form builds the same value lazily, in the scope of the schema level and with no focus ([#1160](https://github.com/dailydevops/schemas/issues/1160)); with `select`, `as` is limited to `xs:string`, `xs:boolean`, `xs:double`, and `xs:integer` (`NES3007`, [#392](https://github.com/dailydevops/schemas/issues/392)); with `static="yes"` the declaration is also a static variable that the `use-when` conditions read ([#1524](https://github.com/dailydevops/schemas/issues/1524)). |
| `xsl:sequence` | instruction | 1 | |
| `xsl:template` | declaration | 5 | The `name` attribute ([#15](https://github.com/dailydevops/schemas/issues/15)), the `match` pattern with `priority` ([#13](https://github.com/dailydevops/schemas/issues/13)), or both, the `xsl:param` children (`select` or a sequence constructor as the default, `as`, `required`, `tunnel`), and a sequence constructor. The pattern is compiled by the shared pattern matcher. For a node, the template of the highest import precedence wins, then the highest priority (the explicit one, or the default priority of the best matching alternative of the pattern), then the last in declaration order; under `xslt4` a union pattern has the lowest default priority of its alternatives, `intersect` and `except` that of the first operand, and `.` the priority -1 ([#2913](https://github.com/dailydevops/schemas/issues/2913)); under `xslt4` the `match` attribute also takes the item patterns of the draft: `atomic(T)`, map patterns (`{...}`, `map {...}`), array patterns (`array(P)`), and JNode patterns (`jnode(S, P)`, with `*` or a constant as the selector), and `.` with predicates matches any item, not only a node; the default priorities follow the draft, and an error while an item pattern is evaluated is a non-match, except the circularity error XTDE0640 and a problem that no code can catch ([#2914](https://github.com/dailydevops/schemas/issues/2914); limitations: `record(N)` is rejected naming it, because the XPath engine can hold labeled record types but the XSLT host has no declaration for one (`xsl:record-type` is not supported); an `xsl:apply-templates` over JNodes needs a rule that matches each one, because the built-in rule for a JNode is not implemented (XTTE0520); an item pattern is rejected naming it outside the `match` attribute of `xsl:template` (`xsl:key`, `xsl:accumulator-rule`, `xsl:for-each-group`, `xsl:number`, rule contexts); an `atomic(T)` that names an `xsl:item-type` or a list or union type of an imported schema has the priority 0; a node pattern that is a pattern of its own, such as `b[error]`, still reports the error); a tie is the recoverable error XTRE0540, reported once per run for the chosen template and the tied one declared just before it, as a warning issue (`NES3301`). An invalid `priority` is `XTSE0530`. The `mode` attribute is a list of mode names, `#default`, or the single token `#all` ([#16](https://github.com/dailydevops/schemas/issues/16)); an invalid list is `XTSE0550`, `XTSE0020`, or `XTSE0280`. The `as` attribute of the template ([#2420](https://github.com/dailydevops/schemas/issues/2420)) is the type of the result: the value of the body is converted to it, and a value that does not match is `XTTE0505`; limitation: a caller that builds only text gets a problem for such a template. Two named templates of one name at one import precedence are `XTSE0660`; the higher precedence wins. |
| `xsl:call-template` | instruction | 5 | Runs the named template in the focus of the caller, into the sink of the caller. Static errors: `XTSE0650` (unknown name), `XTSE0670` (duplicate `xsl:with-param`), `XTSE0680` (a non-tunnel parameter the template does not declare), `XTSE0690` (a required parameter that is not supplied). A required tunnel parameter without a value is `XTDE0700` when the call runs. Recursion is bounded by the limit of nested calls of stylesheet functions. |
| `xsl:apply-imports` | instruction | 5 | Applies the template rules of the modules that the module of the current template rule imports, directly or indirectly, to the context node: the best match by import precedence, priority, and declaration order, else the built-in rule. `xsl:with-param` children are passed on as for `xsl:apply-templates`. Evaluated without a current template rule it is `XTDE0560` ([#17](https://github.com/dailydevops/schemas/issues/17)). The current template rule is set by `xsl:apply-templates` and kept by `xsl:call-template`; limitation: `xsl:for-each` and a stylesheet function do not reset it, where the specification makes it absent. |
| `xsl:mode` | declaration | 5 | Declares a mode (xslt2 and xslt3 bindings, [#16](https://github.com/dailydevops/schemas/issues/16)); without `name` it declares the unnamed mode, and a mode without a declaration behaves as declared with the defaults. `on-no-match` selects the built-in rule set: `text-only-copy` (the default), `deep-copy`, `shallow-copy`, `deep-skip`, `shallow-skip`, or `fail` (`XTDE0555`). `on-multiple-match` is `use-last` (the default) or `fail` (`XTDE0540`); `warning-on-no-match` and `warning-on-multiple-match` switch the warnings. The declaration of the higher import precedence wins; two of one precedence that disagree are `XTSE0545`. `streamable="yes"`, `typed`, `visibility`, and `use-accumulators` raise `NES3204` in the main module; the `visibility` of an `xsl:mode` in a used package is `public`, `final`, or `private` (see packages below, abstract is `NES3204`). Limitation: `xsl:for-each` and a stylesheet function do not reset the current mode, where the specification makes it the unnamed mode. |
| `xsl:next-match` | instruction | 5 | Applies the next template rule that matches the context node after the current template rule: the best match among the rules that rank below it by import precedence, priority, and declaration order (rules of imported modules included), else the built-in rule. `xsl:with-param` children are passed on as for `xsl:apply-templates`. Evaluated without a current template rule it is `XTDE0560` ([#18](https://github.com/dailydevops/schemas/issues/18)). The current template rule is the one of `xsl:apply-imports`, so the same limitation holds: `xsl:for-each` and a stylesheet function do not reset it. |
| `xsl:apply-templates` | instruction | 5 | `select` (default `child::node()`) picks the nodes, and each gets the matching template, or the built-in rule of the default mode (an element or document applies the templates to its children, a text or attribute node copies its string value, a comment or processing instruction produces nothing). An item that is no node is `XTTE0520`. The built-in rule counts against the limit of nested calls. `xsl:sort` children order the nodes first (`position()` and `last()` in the template refer to the sorted sequence), and `xsl:with-param` children (including `tunnel="yes"`) are evaluated once in the focus of the caller and passed to the chosen template; a parameter the template does not declare is ignored, and the built-in rule passes them on to the children. `xsl:sort` must precede `xsl:with-param`. The `mode` attribute is a mode name, `#default`, or `#current`, and the built-in rule follows the rule set of that mode (see `xsl:mode`) and continues in the same mode ([#16](https://github.com/dailydevops/schemas/issues/16)). |
| `xsl:with-param` | child of `xsl:call-template` | 5 | `select` or a sequence constructor, `as`, and `tunnel`; `use-when` on it is not honored. |
| `xsl:value-of` | instruction | 1 | |
| `name`, `value-of`, `emph`, `dir`, `span` (Schematron namespace) | instruction | 5 | Members of the sequence constructor of an XSLT instruction in the content of a property ([#1594](https://github.com/dailydevops/schemas/issues/1594)). `value-of` and `name` with `path` yield the value of the expression; `name` alone yields the name of the context node; `emph`, `dir`, and `span` yield their content without formatting. |
| `xsl:text` | instruction | 1 | |
| `xsl:if` | instruction | 1 | |
| `xsl:choose` | instruction | 1 | |
| `xsl:when` | child of `xsl:choose` | 1 | Under `xslt4`, `select` in place of a sequence constructor; both together are `XTSE3185` ([#3076](https://github.com/dailydevops/schemas/issues/3076)). |
| `xsl:otherwise` | child of `xsl:choose` | 1 | Under `xslt4`, `select` as for `xsl:when`. |
| `xsl:for-each` | instruction | 1 | |
| `xsl:sort` | child of `xsl:for-each` and `xsl:for-each-group` | 1 | `data-type` is `text` or `number` (a QName value is not supported); the collation is limited to the codepoint collation (DEF-43, [#55](https://github.com/dailydevops/schemas/issues/55)). |
| `xsl:message` | instruction | 1 | The output does not reach the validation result ([#683](https://github.com/dailydevops/schemas/issues/683)). |
| `xsl:assert` | instruction | 1 | Off by default, as XSLT 3.0 allows: the instruction does nothing and its `test` is not evaluated. `WithXsltAssertions(true)` (`EnableXsltAssertions`) turns it on; a false `test` then fails the evaluation with its `error-code` (an attribute value template) or `XTMM9001`, and the message is built like the one of `xsl:message` ([#27](https://github.com/dailydevops/schemas/issues/27)). |
| `xsl:perform-sort` | instruction | 5 | The keys are the `xsl:sort` children, as for `xsl:for-each`; the input is the `select` attribute or a sequence constructor. |
| `xsl:where-populated` | instruction | 5 | Drops the items that are deemed empty (an element or document without children, another node with a zero-length string value), XSLT 3.0 section 8.4.1. An `xsl:attribute` or `xsl:namespace` in the body is not supported yet (#814). |
| `xsl:on-empty` | instruction | 5 | Runs only when every other instruction of its sequence constructor yields vacuous items; `select` or content, last and only once (XTSE0010). An attribute or namespace node of the other instructions in such a sequence constructor is not supported ([#814](https://github.com/dailydevops/schemas/issues/814)). |
| `xsl:on-non-empty` | instruction | 5 | Runs, at its position, only when another instruction yields a non-vacuous item; same limits as `xsl:on-empty`. |
| `xsl:fork` | instruction | 5 | Without streaming the branches run in document order and their results are concatenated ([#30](https://github.com/dailydevops/schemas/issues/30)); the content is `xsl:fallback` elements and either `xsl:sequence` branches only or `xsl:for-each-group` branches only, with at least one branch (`XTSE0010`). |
| `xsl:iterate` | instruction | 5 | `select`, the `xsl:param` children (initial value from `select`, `as` limited to `xs:string`, `xs:boolean`, `xs:double`, and `xs:integer`; `required` and `tunnel` are not supported), an optional `xsl:on-completion`, and the body. The loop runs under the `xsl:for-each` item limit ([#20](https://github.com/dailydevops/schemas/issues/20)). |
| `xsl:on-completion` | child of `xsl:iterate` | 5 | Runs without a focus when the items are used up, not after `xsl:break`; `select` or a sequence constructor. |
| `xsl:break` | instruction | 5 | Only in tail position of the body of `xsl:iterate`, also through `xsl:if` and `xsl:choose` (`XTSE3120`); `select` or a sequence constructor. |
| `xsl:next-iteration` | instruction | 5 | Only in tail position (`XTSE3120`); its `xsl:with-param` children name parameters of the loop (`XTSE3130`), take `select` only, and are all evaluated before any is bound; a parameter that is not supplied keeps its value. |
| `xsl:evaluate` | instruction | 5 | Off by default: without `SchematronCompileOptions.AllowDynamicEvaluation` the build fails with `NES3204`, `dynamic evaluation is disabled` ([#22](https://github.com/dailydevops/schemas/issues/22)). When on, the `xpath` expression yields one `xs:string` that is compiled at run time through the XPath binding with a restricted static context: only the `xsl:with-param` variables (`select` only, evaluated in the focus of the instruction), the namespaces of the element that `namespace-context` selects (the namespaces of the schema without it), and no enclosing local variable. `context-item` selects the focus (without it the expression has none), and `as` is limited to `xs:string`, `xs:boolean`, `xs:double`, and `xs:integer`. A text longer than `MaxDynamicExpressionLength`, a compile error, a wrong result type, and an evaluation error are `XTDE3160` at the element; compiled expressions sit in a cache of at most `MaxCompiledExpressionCache` entries per validator (least recently used first). `base-uri`, `schema-aware`, and `xpath-default-namespace` are rejected, and `xsl:fallback` children are ignored. |
| `xsl:map` | instruction | 5 | The content must produce maps only (XTTE3375); the result merges their entries and a shared key is the dynamic error XTDE3365. `on-duplicates` is an expression that evaluates to a function item (XPath 3.1 also under `xslt2`) and is called with the existing and the new value for each shared key ([#1626](https://github.com/dailydevops/schemas/issues/1626)). |
| `xsl:map-entry` | instruction | 5 | `key` is an expression that is atomized (`data`) and must give one atomic item (XPTY0004 otherwise); the value is `select` or the sequence constructor, not both (XTSE3280) ([#38](https://github.com/dailydevops/schemas/issues/38)). |
| `xsl:array` | instruction | 5 | XSLT 4.0 draft only: one member per item of `select` or of the sequence constructor, or with `for-each` one member per item of that sequence, evaluated with that item as the focus; a select and content together are XTSE3185. Under any other binding it is not supported ([#2884](https://github.com/dailydevops/schemas/issues/2884)). |
| `xsl:array-member` | instruction | 5 | XSLT 4.0 draft only: one member of the enclosing `xsl:array`, the value of `select` or of the sequence constructor. No XSLT instruction produces a JNode yet (slice 6 of [#3011](https://github.com/dailydevops/schemas/issues/3011)), so it is only valid below `xsl:array` (through `xsl:if`, `xsl:choose`, `xsl:for-each`, `xsl:for-each-group`, `xsl:iterate`, and `xsl:try`); anywhere else it is XTSE0010 ([#2884](https://github.com/dailydevops/schemas/issues/2884)). |
| `xsl:try` | instruction | 5 | The body or the `select` attribute, then one or more `xsl:catch` ([#21](https://github.com/dailydevops/schemas/issues/21)). The output of the body is held back and dropped when a dynamic error is caught (`rollback-output="no"` writes straight through); `xsl:attribute` and `xsl:namespace` directly in the body need `rollback-output="no"`. Limit violations, denied resources, and cancellation are never caught. |
| `xsl:catch` | child of `xsl:try` | 5 | The `errors` attribute takes name tests (`*`, `p:*`, `*:local`, `Q{uri}local`); the first matching catch runs. `err:code`, `err:description`, `err:module`, `err:line-number`, and `err:column-number` are bound; `err:value` and `err:additional` are always empty. Under `xslt4` `err:stack-trace` (at most 16 frames, innermost first, each a map of `module` and `line-number` of the running function or template; the line is empty when the declaration position is unknown) and `err:map` (all error variables by local name) are bound too. |
| `xsl:decimal-format` | declaration | 1 | Under `xslt4` the `decimal-separator`, `grouping-separator`, `exponent-separator`, `percent`, and `per-mille` values are one character or `m:r` (a one-character marker for the picture and a rendition for the result, `XTSE0020` otherwise), and `minus-sign` is any string that is not empty (XSLT 4.0, qtspecs issue 1048); every other value stays one character, and so does every value under `xslt3`. `exponent-separator` (XSLT 3.0) is accepted under `xslt3` and `xslt4` only; `xslt3` then formats with the Functions and Operators 3.1 picture rules, so a picture may have an exponent ([#836](https://github.com/dailydevops/schemas/issues/836)). |
| `xsl:key` | declaration | 2 | `match` and `use` as attribute or as content. `composite="yes"` needs the `xslt3` binding (below it the attribute is the unsupported construct error); the key value is then the whole sequence, and `key()` looks up a whole sequence as one value; declarations of one name must agree on `composite` (XTSE1222). The collation is limited to the codepoint collation (DEF-43, [#55](https://github.com/dailydevops/schemas/issues/55)). |
| `xsl:accumulator` | declaration | 5 | With its `xsl:accumulator-rule` children (DEF-12, [#24](https://github.com/dailydevops/schemas/issues/24)) and the functions `accumulator-before` and `accumulator-after`, which read the value for the context node. The rules use the shared pattern matcher; of the rules of a phase that match, the last one fires. The values are computed in one pass per document and accumulator on the first call, and every accumulator applies to every document (no modes, no `xsl:use-accumulators`). Attribute and namespace nodes are not visited and no rule matches them; they take the pre-descent value of their parent element (XSLT 3.0, 18.2, [#1955](https://github.com/dailydevops/schemas/issues/1955)). `streamable` is ignored. |
| `xsl:strip-space` | declaration | 5 | Strips the whitespace-only text nodes of the validated instance; see below. |
| `xsl:preserve-space` | declaration | 5 | Overrides `xsl:strip-space` by import precedence, then priority, then position; see below. |
| `xsl:global-context-item` | declaration | 5 | Checks the validated document against `as` (default `item()`) unless `use` is `absent`; see below. |
| `xsl:namespace-alias` | declaration | 4 | Rewrites the namespace and the prefix of literal result elements, their attributes, and their namespace nodes; the declaration of the higher import precedence wins, two at one precedence are `XTSE0810`. `xsl:element`, `xsl:attribute`, and `xsl:namespace` are not aliased. `#default` in the Schematron schema itself designates the namespace of the XSLT element, so use a prefix there. |
| `xsl:output` | declaration | 5 | Checked ([#33](https://github.com/dailydevops/schemas/issues/33)): the attributes `name`, `method` (`XTSE1570`), `use-character-maps`, and the boolean parameters and the empty content are static checks. A schema validation run does not apply it: the SVRL output is not serialized through it. A `fn:transform` run applies the unnamed declarations to the principal result and the named ones to the `xsl:result-document` that selects them by `format`, for the delivery format `serialized` (see the `fn:transform` results below); declarations of included and imported modules count by import precedence, and two declarations of one definition and one precedence with different values are `XTSE1560`. Under `xslt4` the serialization parameters of the XSLT 4.0 draft (not a W3C Recommendation, qtspecs f0c99407) `escape-solidus`, `json-lines`, `indent-unit`, `indent-attributes`, `line-ending`, `csv-separator`, `csv-quote-character`, and `csv-header` and the method `csv` are accepted: the booleans are checked (`XTSE0020`) and the values reach the parameter map of the definition, which the shared serializer reads under the 4.0 profile ([#2989](https://github.com/dailydevops/schemas/issues/2989)). Limits: `canonical` is deferred and still rejected under `xslt4`; `fn:transform` runs the stylesheet under `xslt3`, so a run does not yet use the 4.0 parameters or defaults (how `fn:transform` selects XSLT 4.0 is not decided); under `xslt3` the attributes are ignored as before and `method="csv"` is `XTSE1570`. |
| `xsl:character-map` | declaration | 5 | Checked ([#33](https://github.com/dailydevops/schemas/issues/33)): the required QName `name`, `use-character-maps`, and the `xsl:output-character` children (`character` one character, unique per map `XTSE1520`, plus `string`; empty, `XTSE0260`) are static checks. A schema validation run does not apply the map (the SVRL output is not changed), and does not check the references among maps. A `fn:transform` run with the delivery format `serialized` applies the maps that `use-character-maps` of `xsl:output` or `xsl:result-document` names, and reports a reference to an undeclared map (`XTSE1590`), a map that references itself (`XTSE1600`), and two maps of one name and one import precedence (`XTSE1580`). `xsl:output-character` outside `xsl:character-map` is `NES3204`. |
| `xsl:element` | instruction | 4 | |
| `xsl:attribute` | instruction | 4 | |
| `xsl:attribute-set` | declaration | 4 | The sets of one name merge by import precedence and document order; `use-attribute-sets` on `xsl:element`, `xsl:copy`, and literal result elements and on a set expands nested sets first. A set reached through several paths (a diamond) applies at every path, so the later application overrides attributes set in between. The sets see the global variables only; `visibility` and `streamable` are not supported. |
| `xsl:copy` | instruction | 4 | |
| `xsl:copy-of` | instruction | 4 | |
| `xsl:comment` | instruction | 4 | |
| `xsl:processing-instruction` | instruction | 4 | |
| `xsl:namespace` | instruction | 4 | |
| `xsl:document` | instruction | 4 | |
| literal result element | instruction | 4 | Has no XSLT name; the registry holds one entry for it. |
| text node | instruction | 4 | Character data of a sequence constructor; the registry holds one entry for it. |
| `xsl:for-each-group` | instruction | 5 | `group-by`, `group-adjacent`, `group-starting-with`, and `group-ending-with`. Under `xslt4` also `split-when` (the variables `$group` and `$next`; no grouping key) and `merge-when` (the variables `$group-a` and `$group-b`; the grouping key is the sequence of the positions of the items), XSLT 4.0 draft, exactly one of the six (`XTSE1080`). The focus of `merge-when` has no context item; `position()` is the index of the first group of the pair and `last()` the number of groups. `composite="yes"` with `group-by` and `group-adjacent` needs the `xslt3` binding and groups by the whole key sequence (below `xslt3` it is the unsupported construct error); the collation is limited to the codepoint collation (DEF-43, [#55](https://github.com/dailydevops/schemas/issues/55)). `collation` and `composite` are attribute value templates that are resolved once per execution ([#1578](https://github.com/dailydevops/schemas/issues/1578)). |
| `xsl:merge` | instruction | 5 | Needs the `xslt3` binding (below it the unsupported construct error). One or more `xsl:merge-source` with `select`, `name`, `for-each-item` (every item is an input of its own), `for-each-source` (every URI is loaded as a document through the resolver, relative to the schema base URI, and is an input of its own; not together with `for-each-item`), `streamable` (accepted and ignored: the merge is not streamed), and `sort-before-merge`; each has the same number of `xsl:merge-key` with `select`, `order`, `data-type` (`text` or `number`), and the same `order` and `data-type` in every source. An input out of key order is XTDE2220 unless it is sorted first. Items with equal keys form one group in source, input, and position order. Not supported: `use-accumulators`, `validation`, `type`, a sequence constructor as merge key, collations other than codepoint, and attribute value templates ([#1549](https://github.com/dailydevops/schemas/issues/1549)). |
| `xsl:merge-source` | child of `xsl:merge` | 5 | |
| `xsl:merge-key` | child of `xsl:merge-source` | 5 | |
| `xsl:merge-action` | child of `xsl:merge` | 5 | |
| `xsl:source-document` | instruction | 5 | Needs the `xslt3` binding (below it the unsupported construct error). `href` is an attribute value template; the document is loaded through the resolver like `document()` (relative to the schema base URI, one document pool) and is the context item of the sequence constructor. `streamable` is accepted and ignored: the document is loaded as a tree, there is no streaming and no streamability analysis ([#31](https://github.com/dailydevops/schemas/issues/31)). Not supported: `use-accumulators`, `validation`, and `type`. |
| `xsl:analyze-string` | instruction | 5 | `regex` and `flags` are attribute value templates; `xsl:fallback` inside it is ignored. A regex that is invalid, has invalid flags, or matches the zero-length string is a dynamic error when the instruction runs (XTDE1140, XTDE1145, XTDE1150). `regex-group()` reads the groups of the current matching substring, also inside `xsl:function`; a function body starts with no groups. |
| `xsl:matching-substring` | child of `xsl:analyze-string` | 5 | |
| `xsl:non-matching-substring` | child of `xsl:analyze-string` | 5 | |
| `xsl:number` | instruction | 5 | `value`, or counting at the levels `single`, `multiple`, and `any` with `count` and `from`; the numbers are formatted by the integer formatter of `format-integer` (`format`, `grouping-separator`, `grouping-size`, `ordinal`). The attributes are constants, not attribute value templates ([#681](https://github.com/dailydevops/schemas/issues/681)); `lang` and `letter-value` are read and have no effect; `start-at` (XSLT 3.0) is the unsupported construct error. Nothing is counted at the levels `single` and `multiple` when `from` matches no ancestor, and at the level `any` when it matches no node before the node. |

The module linker (stage 3) is not an entry of the registry: it handles `xsl:include`, `xsl:import`, and the root elements `xsl:stylesheet` and `xsl:transform` of a module, with import precedence and cycle detection, and loads modules through the resolver of the builder. The build runs it in the resolve stage, with the loader of the Schematron `include`, so the resource limits are shared ([#832](https://github.com/dailydevops/schemas/issues/832)).

### Packages: `xsl:use-package`, `xsl:accept`, and `xsl:expose`

A schema with an XSLT `queryBinding` can use a package ([#25](https://github.com/dailydevops/schemas/issues/25)). The host registers a locator with `SchematronValidatorBuilder.WithPackageResolver(IXsltPackageResolver)`; without one, every `xsl:use-package` is a build error (`NES0102`). The locator only lists the available versions of a package name (`GetCandidates`, a version and a location each). The library selects the highest version that matches the `package-version` pattern of `xsl:use-package` (exact `1.2`, prefix `1.*` or `*`, from `1.2+`, range `1.2 to 1.5` or `to 1.5.*`, or a comma-separated list; the default is `*`) and fetches the document through the resolver of `WithResolver`, so the deny-by-default policy and the resource limits apply to a package as to every other module.

- A package is a document whose root is `xsl:package` with the `name` that the locator was asked for. It can declare `xsl:function`, `xsl:template` (named, matching, or both `name` and `match`), `xsl:variable`, `xsl:param`, `xsl:attribute-set`, `xsl:accumulator`, `xsl:mode`, `xsl:key`, `xsl:decimal-format`, `xsl:character-map`, `xsl:output`, `xsl:strip-space`, `xsl:preserve-space`, `xsl:use-package`, and `xsl:expose`. Keys, decimal formats, character maps, and whitespace declarations are private to the package, and so is a matching `xsl:template` of a package: `xsl:apply-templates` in a component of the package chooses among the templates of the package only, and the stylesheet among its own, so a mode of the same name in both is two modes, unless the package declares the mode `public` or `final`: a using module that accepts it merges the matching templates of the package into its own mode of that name ([#2598](https://github.com/dailydevops/schemas/issues/2598)). A required `xsl:param` of a package takes the run parameter of the same name ([#2605](https://github.com/dailydevops/schemas/issues/2605)). The `xsl:output` and `xsl:character-map` declarations of a package form output definitions of their own: an `xsl:result-document` inside a component of the package uses those, never the ones of the using module, and the other way round ([#2767](https://github.com/dailydevops/schemas/issues/2767)).
- A package may `xsl:include` and `xsl:import` stylesheet modules ([#3096](https://github.com/dailydevops/schemas/issues/3096)). They are fetched through the resolver of `WithResolver` (deny by default), a relative `href` resolves against the module that holds it, and the declarations belong to the package with the import precedence applied: of the declarations of one component the one of the highest precedence counts, with its visibility. `xsl:expose` is only allowed in the `xsl:package` element itself.
- The visibility attribute of a component is `public`, `private` (the default), or `final`. A used package exports its public and final components. `xsl:accept` (a child of `xsl:use-package`) narrows what the using module accepts to `public`, `final`, `private`, or `hidden`, for components selected by `component` and `names` (`*`, `prefix:*`, `*:local`, a QName, `Q{uri}local`, and `name#arity` for functions); accepting with a higher visibility, or naming no component, is an error. `xsl:expose` (a child of `xsl:package`) sets the visibility of a package's own components, and of the components it accepted, in the interface of the package; a used component is not re-exported without it.
- Every package sees its own components and what it accepted, and a private component is unreachable from outside: the registry resolves a name through the view of the module that calls it, and each component records the package that owns it, so two packages (or a package and the principal module) may declare the same name.
- `xsl:override` (a child of `xsl:use-package`) replaces a public function, named template, global variable or parameter, or attribute set of the package, for the package's own calls too, and `xsl:original` in the override reaches the replaced body. A template rule (`match`, alone or together with a `name` that also overrides the named template) is added to every public mode it names, at a higher precedence than the rules of the package; the modes must all belong to one package. A final, private, unknown, or twice overridden component is an error, and the body sees the components of the package, not of the using module ([#2344](https://github.com/dailydevops/schemas/issues/2344)). A component with `visibility="abstract"` (a function, named template, variable, parameter, or attribute set; a mode and an accumulator cannot be abstract) has no body and must be overridden by every `xsl:use-package` of its package (`XTSE3040`); a package that accepts an abstract component without overriding it re-exports it with `xsl:expose visibility="abstract"`. An `xsl:accumulator` is not a package component (XSLT 3.0, 18.2.8): it stays private to the package that declares it, a using module cannot read it with `accumulator-before` or `accumulator-after`, and `component="accumulator"` on `xsl:accept` or `xsl:expose` is `NES3006` ([#2617](https://github.com/dailydevops/schemas/issues/2617)).
- A use with `xsl:override` or `xsl:with-param` gets a package instance of its own, together with every package it uses, so two packages can use one package with different overrides or parameter values ([#2597](https://github.com/dailydevops/schemas/issues/2597)). A package used without them has one instance per build. Two uses in one module that both make a component of the same name visible are a duplicate (`NES3200`, XTSE3050). Each specialized use compiles the package again.
- Not supported yet, each reported as `NES3204` at the element: `xsl:override` of an `xsl:accumulator`, which XSLT 3.0 does not allow (18.2.8); a named template with a match pattern in an override whose modes come from another package than the template; and a public or final unnamed mode ([#2344](https://github.com/dailydevops/schemas/issues/2344)). An `xsl:mode` is never overridden and cannot be abstract (XSLT 3.0 section 3.5.4). `xsl:package` as the root of a principal stylesheet is accepted by `fn:transform` (see below), not as a root of a schema. A package that uses itself, directly or through others, is `NES3100`. Version patterns that do not follow the XSLT 3.0 package-version syntax are `NES3006`.
- Under `xslt4`, `xsl:use-package` may have `xsl:package-location` children that tell where the package is ([#2889](https://github.com/dailydevops/schemas/issues/2889), XSLT 4.0 draft, not a W3C Recommendation). The locations with `is-priority` absent or true are tried in document order, then the locator of `WithPackageResolver`, then the ones with `is-priority="false"`; the first resource that is found is the only one checked, against the `name` and the `package-version` of `xsl:use-package` (`NES0102` when none is found, with the reason of every refused or missing location). A location is fetched through the resolver of `WithResolver`, so the deny-by-default policy and the limits apply, and no `WithPackageResolver` is needed when every package has a location. `use-when` is evaluated without static parameters, as on `xsl:include`. With `path-in-archive` the location is a ZIP archive (`archive-type` is optional, only `zip`; `XTSE3004` otherwise) and the package is that entry ([#3078](https://github.com/dailydevops/schemas/issues/3078)). The archive is fetched through the same resolver, a missing entry counts as not found, and nothing is written to disk. A resource that is no ZIP (`XTSE3002`), an unsafe or duplicate entry name, an entry that is encrypted or neither stored nor deflated, and a breach of `MaxResourceSize` (inflated size), `MaxInputSize` (total), `MaxArchiveCompressionRatio` (entries above 1 MiB), or `MaxArchiveEntries` fail the build without a fallback. A relative `xsl:include` or `xsl:import` inside an archived package is resolved inside the same archive, against the folder of the including entry, and never above the archive root (a `..` that leaves it, a leading `/`, a backslash, an empty segment, or a nested `!/` fails the build); the entry is read under the same limits and counts as one external resource, and the host resolver never receives that reference. An absolute reference goes to the resolver as usual. A relative `xsl:package-location` inside an archived package still fails the build. Not supported, each reported as `NES3204` naming the attribute: a `format` other than `xslt`, and a shadow attribute such as `_href`. Under `xslt3` the element is still rejected.
- Under `xslt4`, `xsl:use-package` may have `xsl:with-param` children that give a value to a stylesheet parameter of the used package ([#2900](https://github.com/dailydevops/schemas/issues/2900), XSLT 4.0 draft, not a W3C Recommendation). The `select` value replaces the default of the parameter and is evaluated like a global variable of the using module; for a static parameter it is a static expression that reads the static values declared before it, and `use-when` in the package sees it; a name the package does not declare as a parameter is ignored, and a package that gets a value is used by exactly one `xsl:use-package`. A value from `WithParameter` for the same parameter is `XTSE3013`. Stylesheet parameters are always private under `xslt4`: a name in `xsl:accept` or `xsl:override` is an error. The value may also be a sequence constructor; for a static parameter `select` is required and a sequence constructor is not allowed (`XTSE3012`). Under `xslt3` the element is still rejected and parameters keep their visibility.
- Under `xslt4`, a duplicate `xsl:include` within one stylesheet level is ignored, and so is an `xsl:include` of the module that opens the level; an include at another level (another import precedence) is kept. An included module whose root is not `xsl:stylesheet` or `xsl:transform` is a simplified stylesheet: its root may be any instruction or literal result element, `xsl:version` is optional, and it is one template rule with `match="."` and `expand-text="yes"` unless the root says otherwise ([#2908](https://github.com/dailydevops/schemas/issues/2908), XSLT 4.0 draft, not a W3C Recommendation). `fn:transform` runs under `xslt3` and keeps its rules. Under `xslt4`, the `fixed-namespaces` attribute of the root of a module (`xsl:stylesheet`, `xsl:transform`, `xsl:package`) is the whole set of namespace bindings of the expressions, patterns, QName attributes, and types of that module: the namespace declarations of the elements and the `ns` prefixes of the schema do not add to it, and a local redeclaration of a listed prefix has no effect. The tokens are `#standard`, an in-scope prefix of the root, a conventional prefix (`xsl`, `xs`, `xsi`, `fn`, `math`, `map`, `array`, `err`), `prefix=uri`, and a URI reference to a document whose root element supplies the bindings; a later token wins, and an invalid token or a document that cannot be loaded is `XTSE0122`. Prefixes in element and attribute names, `exclude-result-prefixes`, `extension-element-prefixes`, and `xsl:namespace-alias` still use the native bindings. The shadow attribute `_fixed-namespaces` ([#3035](https://github.com/dailydevops/schemas/issues/3035)) is a static value template that is evaluated when the module is read, with the bindings in scope at the root and no static parameter or variable (the root has no preceding declaration); its value then acts as the attribute `fixed-namespaces`, and both on one root are `XTSE0020`. The value `##any` of `xpath-default-namespace` makes an unprefixed element name of an expression or a pattern match in any namespace or none (a pattern such as `match="title"` is `*:title` and has its default priority, -0.25), and puts an unprefixed type name in the XML Schema namespace; attribute names are unaffected. Under `xslt3`, `##any` stays an ordinary namespace name and `fixed-namespaces` is ignored.
- Under `xslt4`, a global `xsl:variable` or `xsl:param` may read itself inside the body of an inline function in its `select` attribute, so the value can be a recursive function ([#2911](https://github.com/dailydevops/schemas/issues/2911), XSLT 4.0 draft, qtspecs issue 1540). A read that is needed to compute the value, such as `$g + 1` or a call of the function while the value is built, stays the circularity error XTDE0640, as does mutual recursion between two globals and a self-reference in a sequence constructor. Under `xslt3` every self-reference is XTDE0640.

### Importing schema types

`xsl:import-schema` with a `schema-location` makes the named simple types of an XSD usable in `cast as`, `castable as`, `instance of`, and the `as` of a stylesheet function, parameter, or variable ([#23](https://github.com/dailydevops/schemas/issues/23), first slice). The host registers an `ISchematronSchemaImporter` with `SchematronValidatorBuilder.WithSchemaImporter`; the Xsd package ships `XsdSchemaImporter`, and the interface lives in the XPath package so that the two siblings stay independent. The `schema-location` is fetched through the resolver of `WithResolver`, which is deny by default, and the importer turns the bytes into an `IXPathSchemaProvider`. Without a registered importer the element stays the unsupported construct error. Not part of this slice: an inline `xs:schema` child, an import with a `namespace` only, `schema-element()` and `schema-attribute()` tests, validation attributes of constructed nodes, an `xs:include` or `xs:import` inside the imported document, and the conversion of an untyped value to a user-defined type by the function conversion rules (cast the argument explicitly).

To register the importer, call `WithSchemaImporter` on the builder that `SchemaValidator.ForSchematron` returns, together with `WithResolver`, because the schema document is fetched through the resolver and the default denies it. The Xsd adapter is `new XsdSchemaImporter()` from the package `NetEvolve.Schemas.Xsd`. The schema must use a query binding that supports `xsl:import-schema` declarations, such as `queryBinding="xslt3"`, and declare for example `<xsl:import-schema namespace="urn:types" schema-location="types.xsd"/>`. A relative `schema-location` needs the `systemId` of the schema, as an `include` does (see [Resolvers and security defaults](#resolvers-and-security-defaults)).

Without a `WithSchemaImporter` call, an `xsl:import-schema` element is the unsupported construct error `NES3204`, exactly as before. `ISchematronSchemaImporter` and `SchematronSchemaImportRequest` live in the `NetEvolve.Schemas.XPath.Abstractions` namespace of the `NetEvolve.Schemas.XPath` package, not in this one, so a schema package can implement the interface without referencing the Schematron package. The library fetches the document through the resolver and calls `Import` once per declaration at build time; an implementation must be thread-safe and may throw to fail the build.

Under `xslt4`, schemas have roles ([#2907](https://github.com/dailydevops/schemas/issues/2907), XSLT 4.0 draft, section "Multiple Schemas", not a W3C Recommendation). A `role` on `xsl:import-schema` puts the schema into that role; an import without `role` belongs to the unnamed role. The standard attribute `schema-role` (`xsl:schema-role` on an element that is not an XSLT element) selects the role of an element and of everything below it, and a descendant can override it; the innermost ancestor-or-self decides. Inside the scope of a role, `schema-element()`, `schema-attribute()`, and schema type names in expressions and in `as` resolve against the schemas of that role only, and the unnamed role does not see the schemas of a named role. The library groups the declarations per role itself and calls the importer once per declaration as before, so the importer never sees the role and no API changed. Two imports of one role answer as one: the first schema that defines a name answers. A `schema-role` whose value is not the `role` of an `xsl:import-schema` declaration of the same package is the static error `XTSE4045` (`NES3006`), also when no importer is registered. Under `xslt3` both attributes are still ignored.

Following the draft, a `schema-role` on the `schema` element of a Schematron document has no effect, because standard attributes on the ancestors of an embedded stylesheet module do not count; put it on a declaration or on an `xsl:stylesheet` module, whose roles never extend to the modules that it includes. The `schema-role` of an XSLT element inside a `property` is applied and checked as well.

The role also applies to the `select` of a global `xsl:variable` or `xsl:param` and to the children that their parent instruction compiles, such as `xsl:when`, `xsl:sort`, `xsl:with-param`, or `xsl:merge-key` ([#3079](https://github.com/dailydevops/schemas/issues/3079)). `schema-element()` in a template `match` pattern is not supported with or without a role. A `schema-role` below an element that `use-when` excludes still counts for `XTSE4045`. The compatibility of the schemas of different packages and the validation attributes of constructed nodes are not covered, as before.

With dependency injection, register the importer by hand: the `configure` callback of `AddSchematronValidator` (or `AddKeyedSchematronValidator`) receives the same `SchematronValidatorBuilder`, so call `WithResolver` and `WithSchemaImporter` there. The DependencyInjection package has no Schematron-specific wiring for the importer.

### fn:transform

The Schematron package ships the XSLT processor behind `fn:transform` of Functions and Operators 3.1: `AddXPathTransformProvider` registers it as the `IXPathTransformProvider` that fills the `Transform` slot of the XPath host. Without a provider, a call is `FOXT0001`. The runner uses the `xslt3` binding, loads a stylesheet only through the resource resolver of the evaluation context (deny by default), and ignores `vendor-options` ([#2347](https://github.com/dailydevops/schemas/issues/2347), [#2348](https://github.com/dailydevops/schemas/issues/2348)).

- Sources: `stylesheet-location`, `stylesheet-node`, `stylesheet-text`, `package-location`, `package-node`, `package-text`, and `package-name` with `package-version`. A package name is served by the `IXsltPackageResolver` of the host (the highest matching version wins); a package that none matches is `FOXT0003`, and a `package-version` that is no pattern of the package-version syntax, or without `package-name`, is `FOXT0002` ([#2557](https://github.com/dailydevops/schemas/issues/2557)).
- Entry points: `source-node`, `global-context-item`, `initial-mode`, `initial-template`, `initial-match-selection` (the items that the template rules of the initial mode are applied to; not together with `initial-template`), `initial-function` with `function-params`, `template-params`, `tunnel-params`, and `stylesheet-params` (a map, else `XPTY0004`; a key that is no `xs:QName` is `FOXT0002`).
- `xslt-version` must be a decimal (`XPTY0004` otherwise). The runner always processes as XSLT 3.0; a version below 3.0 only makes `global-context-item` ignored.
- Results: `delivery-format` `document` (default), `serialized`, or `raw`, under the key `output` (the `base-output-uri` when given); each `xsl:result-document` is a secondary result keyed by its `href` against `base-output-uri` (a relative one without a base is `FOXT0002`, the same URI twice `FOXT0003`). For the delivery format `serialized`, the unnamed `xsl:output` of the principal module and of the modules it includes or imports (import precedence, `XTSE1560` on a conflict) controls the principal result; `xsl:result-document` selects a named `xsl:output` with `format` (an unknown name is `XTDE1460`), and its `method`, `indent`, `omit-xml-declaration`, `item-separator`, `version`, `standalone`, `doctype-public`, `doctype-system`, and `use-character-maps` override or supplement it; `serialization-params` overrides all of them. `method`, `indent`, `omit-xml-declaration`, `item-separator`, `cdata-section-elements`, `suppress-indentation`, `use-character-maps`, `version`, `standalone`, and `doctype-system` with `doctype-public` (a document type declaration for a result of one element; the public identifier alone is ignored) take effect. The `parameter-document` of an `xsl:output` is resolved against the module that declares it and loaded through the resource resolver (denied by default); the attributes of the declaration override its parameters, and a document that cannot be loaded, is not an `output:serialization-parameters` element, or has an invalid parameter is `SEPM0017` ([#2768](https://github.com/dailydevops/schemas/issues/2768)). `encoding` (written in the XML declaration; a character it cannot represent becomes a character reference in text and attribute values, and is `SERE0008` in a comment, a processing instruction, a name, or the text method), `normalization-form` (`NFC`, `NFD`, `NFKC`, `NFKD`, `none`), and `byte-order-mark` take effect or are checked; the result is a string, so `byte-order-mark` has no observable effect. For the methods `html` and `xhtml`, `doctype-public` and `doctype-system` (the html method takes a public identifier alone), `html-version` (`<!DOCTYPE html>` for an `html` root element of HTML 5, the default), `include-content-type` with `media-type` (a `meta` element as first child of `head`; a `meta` child of `head` that names a content type is replaced), and `escape-uri-attributes` (percent-encoding of the URI attributes beyond printable ASCII) take effect, for a result of one element where a document type declaration is written. `xsl:character-map` substitutions (`xsl:output-character`) are applied to the characters of the result as for `fn:serialize`; later references win, a map that references itself is `XTSE1600`, and a reference to an undeclared map is `XTSE1590`. Declarations are not applied to the delivery formats `document` and `raw`, not to the SVRL output. Inside a template of a used package, the declarations of that package apply. `requested-properties` must each equal `system-property` (else `FOXT0001`). `static-params`, `stylesheet-base-uri`, and `cache` are read; no stylesheet is kept.
- QT3: the cases of the test set `fn-transform` that apply run and pass, apart from the cases that expect a processor without XSLT or XSLT 3.0 (not applicable). `fn:transform` passes the `DefaultLanguage` of the calling `XPathEvaluationContext` on to the stylesheet. The remaining exclusions are listed in the XPath package.

### The unsupported XSLT construct error

Every other element of the XSLT namespace is not registered. Compiling one raises `NES3204`, `The XSLT element 'xsl:name' is not supported.`, with the location of the element. The elements that are left out on purpose are deferred, each with its DEF ID:

| Element | Deferral |
| --- | --- |
| `xsl:import-schema` with its inline-schema and namespace-only forms (with a `schema-location` it is supported when an importer is registered, see [Importing schema types](#importing-schema-types); without a registered importer every form is `NES3204`) | DEF-11 ([#23](https://github.com/dailydevops/schemas/issues/23)) |
| `xsl:override` of an `xsl:accumulator` (not allowed by XSLT 3.0, 18.2.8), an abstract `xsl:mode`, and a public unnamed mode of a package | DEF-13 ([#25](https://github.com/dailydevops/schemas/issues/25), follow-up [#2344](https://github.com/dailydevops/schemas/issues/2344), on hold: [#2617](https://github.com/dailydevops/schemas/issues/2617)); `xsl:use-package`, `xsl:accept`, `xsl:expose`, `xsl:override`, and `xsl:original` are supported, see above |
| `xsl:result-document` outside `fn:transform` without `WithResultDocumentWriter` (see [Writing result documents](#writing-result-documents)) | DEF-20 ([#32](https://github.com/dailydevops/schemas/issues/32), [#2717](https://github.com/dailydevops/schemas/issues/2717)) |
| `xsl:context-item` | DEF-29 ([#1546](https://github.com/dailydevops/schemas/issues/1546)) |

An XSLT element that neither XSLT 2.0 nor 3.0 defines, and an extension instruction (an element in a namespace that `extension-element-prefixes` designates; the engine implements no extension namespace, [#1576](https://github.com/dailydevops/schemas/issues/1576)), run their `xsl:fallback` children in their place ([#39](https://github.com/dailydevops/schemas/issues/39)); without a fallback it raises `NES3204`, and a defined but deferred element above raises `NES3204` even with a fallback child.

`xsl:strip-space` and `xsl:preserve-space` follow XSLT 2.0 section 4.3 for the validated instance: the `elements` attribute takes `*`, `prefix:*`, `*:local`, a QName, and `Q{uri}local` and `Q{uri}*`; an unprefixed name is in no namespace; the declaration with the higher import precedence wins, then the higher priority (QName 0, a namespace or local name wildcard -0.25, `*` -0.5), then the one that occurs last; `xml:space="preserve"` on an ancestor keeps the whitespace until a closer `xml:space="default"`. The rules and `xsl:key` then see the tree without the stripped whitespace-only text nodes, so a rule context on `text()` or a position of a text node counts the remaining nodes only. The stripped copy keeps the positions of the elements but no attribute type facts of a document type declaration. Documents that `document()` and `doc()` load are not stripped yet ([#1531](https://github.com/dailydevops/schemas/issues/1531)).

`xsl:global-context-item` follows XSLT 3.0 section 6.6.3 for the validated document: `use` is `required`, `optional` (the default), or `absent`, and a document that does not match `as` ends the run with one error issue, `NES3301` with the constraint XTTE3090. `as` together with `use="absent"` is XTSE3089, an invalid `use` is XTSE0020, and a second declaration in the modules is XTSE3087. A Schematron run always has the validated document, so `use="absent"` is accepted without a check and the document stays the context item of the globals ([#41](https://github.com/dailydevops/schemas/issues/41)).

The module elements of stage 3 (`xsl:include`, `xsl:import`, `xsl:stylesheet`, `xsl:transform`) are not registry entries either, see above; the build handles them in the linker ([#832](https://github.com/dailydevops/schemas/issues/832)). Further, a registered construct raises `NES3204` for an attribute or form that is left out:

| Attribute or form | Tracking |
| --- | --- |
| `as` on `xsl:template` | [#15](https://github.com/dailydevops/schemas/issues/15) |
| `type` and `validation` on the construction instructions and on literal result elements | DEF-11 ([#23](https://github.com/dailydevops/schemas/issues/23)) |
| A collation other than the codepoint collation named by the `collation` attribute of `xsl:sort`, `xsl:for-each-group`, `xsl:merge-source`, and `xsl:key`; the default collation applies to `xsl:sort` without a `collation` attribute only | DEF-43 ([#55](https://github.com/dailydevops/schemas/issues/55)) |
| Extension instructions in a namespace named by `extension-element-prefixes` | [#1712](https://github.com/dailydevops/schemas/issues/1712) |

The attribute `default-collation` ([#1576](https://github.com/dailydevops/schemas/issues/1576)) is read on every XSLT element and every literal result element (`xsl:default-collation`) and on their ancestors; the nearest element that has it decides. The binding takes the first URI of the list that its static context knows and compiles the expressions below the element with it as the default collation of the XPath static context, so the string comparison operators, the collation-aware functions without a collation argument, and `xsl:sort` without a `collation` attribute use it. A list with no supported URI is the unsupported construct error `NES3204` (XTSE0125). The built-in binding knows the codepoint collation and the HTML ASCII case-insensitive collation (`http://www.w3.org/2005/xpath-functions/collation/html-ascii-case-insensitive`); the Unicode Collation Algorithm collations are tracked in DEF-43 ([#55](https://github.com/dailydevops/schemas/issues/55)), so only a host that registers further collations on the static context of the binding (an internal extension point; the public Schematron API has no collation registration) can select another one.

The attribute `use-when` ([#40](https://github.com/dailydevops/schemas/issues/40)) removes an element and its subtree when its static condition is false: the unprefixed attribute on XSLT elements, `xsl:use-when` on literal result elements. It is honored on top-level declarations, on instructions in a sequence constructor, on the branches of `xsl:choose`, on the `xsl:param` children of a function, on `xsl:sort`, and on the children of `xsl:analyze-string`. The condition sees no context item and no variable except the static parameters and variables declared before it (`static="yes"` on a top-level `xsl:param` or `xsl:variable`, [#1524](https://github.com/dailydevops/schemas/issues/1524)); reading any other variable is an error. A static parameter takes the value of `WithParameter` (an untyped string, converted to its `as` type) or its `select` default, a required one without a value fails the build with `NES3111`; a static variable needs a `select` and sees the earlier static values only. Both stay ordinary globals for the rest of the stylesheet. The condition may call `system-property`, `function-available`, `element-available`, and `type-available`. A top-level `xsl:include` or `xsl:import` with a false `use-when` ([#1637](https://github.com/dailydevops/schemas/issues/1637)) is not loaded at all: the module linker evaluates the condition on the binding of the schema before it loads the reference, so its document is not resolved and an excluded import does not count for the placement rule XTSE0200. Shadow attributes ([#1636](https://github.com/dailydevops/schemas/issues/1636)) are supported: `_name="{expr}"` on an XSLT element, or `xsl:_name` on a literal result element, is a static value template that takes the place of the attribute `name`. Each expression sees the static parameters and variables declared before the element, the items of its result are joined by one space, and `{{` and `}}` are the escapes. It works for every attribute the subset reads, including `_use-when` and `_name` on a declaration, and the subtree of an element with a false `use-when` is not evaluated. An element that has both `name` and `_name` fails the build, and the shadow `use-attribute-sets` of a literal result element is not supported. The attribute `expand-text` ([#26](https://github.com/dailydevops/schemas/issues/26)) turns the curly brackets of the text nodes of a sequence constructor into text value templates: unprefixed on XSLT elements, `xsl:expand-text` on literal result elements, inherited from the nearest ancestor, with `{{` and `}}` as escapes. The content of `xsl:text` and the elements of the Schematron namespace are never expanded. The pattern matcher for rule contexts and `xsl:key` covers a subset of the XSLT 2.0 patterns: patterns that start with a variable reference such as `$v/a` or `$v//a` ([#1091](https://github.com/dailydevops/schemas/issues/1091)) are accepted under the bindings `xslt`, `xslt2`, and `xslt3`: the variable is evaluated as a node set, and the first step must be a child (after `//` a descendant) of one of its nodes; the `xpath` bindings reject them with `NES3203`. The same start may carry predicates (`$v[@k]/a`, `$v[1]//a`) or be a function call other than `id()` and `key()` (`doc('x.xml')//a`, `root(.)/a`; [#1641](https://github.com/dailydevops/schemas/issues/1641)): the start is evaluated as a whole with the candidate node as the context item, so a positional predicate counts within the sequence of the variable or call. An `xsl:key` match pattern may start at a global variable as well ([#1535](https://github.com/dailydevops/schemas/issues/1535)): the keys compile after the global variables are planned, the index holds only the nodes below the variable nodes, and a variable that calls the key it is read by is the circularity error XTDE0640. The pattern forms of XSLT 3.0 (DEF-60, [#72](https://github.com/dailydevops/schemas/issues/72)) are supported in part: predicates on a parenthesized pattern such as `(/a:Invoice | /a:CreditNote)[$flag]`, a parenthesized pattern as the prefix of a path such as `(a | b)/c` or `(a | b)[@x]//c` ([#1285](https://github.com/dailydevops/schemas/issues/1285)), predicate patterns such as `.[@k]` and `.[self::a or self::b]` (any node for which the predicates hold; a predicate must not read a position or the size), `intersect`, and `except` are accepted under the bindings `xslt`, `xslt2`, and `xslt3`. This is a superset on purpose: the `xslt` and `xslt2` bindings accept the forms although the XSLT versions they name do not have them, because rule sets that declare `xslt2` use them. The `xpath` bindings keep rejecting the forms with `NES3203`. A predicate on a parenthesized pattern must not read a position or the size.

## Configuration

The builder that `ForSchematron` returns takes the options of a build:

| Method | Effect |
| --- | --- |
| `WithPhase` | Selects the phase: an `id`, `#ALL`, or `#DEFAULT` (the default). |
| `WithParameter` | Sets the value of a `param` of the schema. |
| `WithXsltAssertions` | Evaluates `xsl:assert` in the embedded XSLT (off by default, `EnableXsltAssertions` reads it), see the XSLT instruction table. |
| `WithGlobalPatternLets` | Makes the `let` declarations of the active patterns schema-level variables (off by default), see [Global pattern-level variables](#global-pattern-level-variables). |
| `WithDtdProcessing` | Lets a schema document start with a document type declaration whose internal subset declares entities (off by default: `NES1201`), see [Entities in a schema](#entities-in-a-schema). |
| `WithSeverityFilter` | Keeps only the findings whose `severity` is in an allow-list (off by default), see [Severity filter](#severity-filter). |
| `WithLimits` | Sets the `ValidationLimits` of the core package that bound the documents and the schema. |
| `WithResolver` | Sets the `IResourceResolver` for external resources; the default is `DenyAllResourceResolver`. |

`WithReportSink` is a method of the built validator, not of the builder: it returns the view that delivers the events of a validation to an `ISchematronReportSink`, see [SVRL](#svrl).

### Writing result documents

`xsl:result-document` in a validation run is off by default and fails the build (`NES3204`). `WithResultDocumentWriter(writer, limits)` enables it in the content of a `property` ([#2717](https://github.com/dailydevops/schemas/issues/2717)). Properties are built when a finding that references them is reported, so a document is produced only when an assertion or report fires. The resolver of `WithResolver` never grants write access.

The package ships `SandboxedFileSystemResultDocumentWriter(outputDirectory)`; any other target implements `ISchematronResultDocumentWriter`.

- The library serializes with `xsl:output`, `format`, and `use-character-maps` as `fn:transform` does; the writer only stores bytes.
- `href` must be a plain relative path: no scheme, authority, leading slash, backslash, colon, percent sign, query, fragment, control character, or `.`, `..`, or empty segment. It is rejected, never normalized.
- The same path twice in one run (ignoring case) is `XTDE1490`; `xsl:result-document` in temporary output state (variables, functions, keys, accumulators, attribute, comment, or message content) is `XTDE1480`. `SchematronResultDocumentLimits` bounds the count (64) and the total size (16 MiB) of one run.
- The documents are handed to the writer only after the run completed without a dynamic error, a limit, or cancellation. A writer failure is the error issue `NES3504`; the remaining documents are not written and written ones stay. A read of a written path in the same run sees the previous state (`XTDE1500` is not detected).
- `SandboxedFileSystemResultDocumentWriter` writes only below its root, refuses every symbolic link or junction below it and names that Windows would change, writes through a temporary file, and does not overwrite unless `allowOverwrite` is set.

### Compile options and `xsl:evaluate`

The overloads `ForSchematron(schema, systemId, options)` take a `SchematronCompileOptions` (issue [#22](https://github.com/dailydevops/schemas/issues/22)); the overloads without it keep the defaults.

| Option | Default | Effect |
| --- | --- | --- |
| `AllowDynamicEvaluation` | `false` | Compiles `xsl:evaluate` at run time. The expression text is data-driven input, so the switch is off: a schema that uses the element then fails the build with the message that dynamic evaluation is disabled. There is no allow-list or callback. |
| `MaxDynamicExpressionLength` | 4096 | The longest expression text in characters; a longer one fails the evaluation. |
| `MaxCompiledExpressionCache` | 64 | The most compiled expressions that one validator keeps; the least recently used entry goes first. |

```csharp
var options = new SchematronCompileOptions(allowDynamicEvaluation: true);
var validator = await SchemaValidator.ForSchematron(schema, systemId, options).BuildAsync(cancellationToken);
```

### Severity filter

`WithSeverityFilter(severities, comparison)` is an allow-list of `severity` values (issue [#384](https://github.com/dailydevops/schemas/issues/384)). A failed `assert` or a successful `report` whose `severity` is not in the list is dropped from the `ValidationResult` and from the SVRL output alike; a finding without a `severity` is always kept. The `severity` is an opaque token without a vocabulary or an order, so the filter compares text only: by default ignoring case, or with the `StringComparison` you pass. The list must not be null or empty and must not contain a null or empty entry; the last call wins, and without a call every finding is kept. For example, `WithSeverityFilter(["fatal", "error"])` keeps the findings with the severity `fatal` or `error` in any letter case, plus those without a severity.

### Resolvers and security defaults

External resources are deny by default. Unless a resolver is set, the builder uses `DenyAllResourceResolver`, which never opens anything, and a schema that reaches a resource fails at `Build`: an `include`, an `extends` with `href`, or an `xi:include` is refused with `NES0100` at the reference. A relative reference needs an absolute base URI, so pass the `systemId` of the schema to `ForSchematron`; without one the reference fails with `NES0101`.

To opt in, pass an `IResourceResolver` to `WithResolver`. The core package ships `SandboxedFileSystemResourceResolver`, which serves `file` URIs below one root directory and refuses everything else; any other resolver implements `IResourceResolver`. The limits `MaxExternalResources` and `MaxResourceSize` of `ValidationLimits` bound the resources of one build and the size of each. `MaxInputSize` also bounds the summed size of all modules that one build loads through `include`, `xsl:include`, and `xsl:import` together: the build reports `NES0007` at the reference whose module takes the sum above it. A stylesheet module that several modules reference (a diamond) counts once, because it is loaded once; a Schematron `include` counts at every load. The bytes of all resources that one build loads through `xi:include` may not exceed a quarter of `MaxResourceSize` in total (derived, not an option, nothing is cached so a resource included twice counts twice): the resource that takes the sum above it is reported as `NES0007` at the `xi:include`, also when a fallback is present.

In the sample, `schema` holds a schema with `<sch:include href="rules.sch"/>`, `systemId` is the file URI of the schema, and `schemaDirectory` is the folder that holds both files.

```csharp
var validator = await SchemaValidator
    .ForSchematron(schema, systemId)
    .WithResolver(new SandboxedFileSystemResourceResolver(schemaDirectory))
    .BuildAsync(cancellationToken);
```

No other path reaches a resource. A document type declaration in the schema or in a document is rejected unless `WithDtdProcessing(true)` admits the internal subset of the schema (see [Entities in a schema](#entities-in-a-schema)), so no external entity or subset is read, and the expressions of a schema open a resource only through `document`, `doc`, and `unparsed-text` under an XSLT binding, which load through the resolver of the builder, so the default resolver denies them. The documents and the schema are read under `ValidationLimits` (size, depth, attributes, and entity expansion), and a schema is bounded by `MaxResourceSize`.

## Conformance

The package is measured against the official Schematron conformance suite, release 2.0, pinned by checksum in [`tests/conformance/suites/schematron-conformance.json`](https://github.com/dailydevops/schemas/blob/main/tests/conformance/suites/schematron-conformance.json); no part of the suite is committed. The run selects the cases of the suite bindings `xslt-1` and `xslt-2` and runs each case once per selected binding through `SchemaValidator.ForSchematron` and the SVRL report sink, with the `queryBinding` of the schema set to that binding (`xslt1` and `xslt2`); the test sets are named `<binding>.<case folder>`. The rate is passed / (passed + failed), truncated to one decimal, as the [Conformance workflow](https://github.com/dailydevops/schemas/blob/main/.github/workflows/conformance.yml) publishes it in its job summary.

### Schematron conformance suite

<!-- conformance:schematron-suite:begin -->
**165 of 166 applicable cases pass, a rate of 99.3%** on `net10.0`, the leg that runs the suites. The other cases are the 1 known failures below, and the excluded cases listed below do not count. Every known failure is a case of the committed baseline in `tests/conformance/baselines/schematron-conformance/` (1 baseline entries in 5 files, one file per test set), linked to an issue; a regression and an unexpected pass fail the run.
<!-- conformance:schematron-suite:end -->

The selected cases run once per selected binding, so a case that fails under both bindings counts twice and the lists below name it once.

Reproduce the numbers on a clone: set `GITHUB_STEP_SUMMARY` to a file and run the conformance tests; one line per suite with its counts and its rate is appended to that file, and a failed case is listed below its line.

```bash
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/*/*[Category=Conformance]"
```

<!-- conformance:schematron-sets:begin -->
| Test set | Applicable | Passed | Rate |
| --- | --- | --- | --- |
| `xslt-1.iso-instance-document-selection` | 2 | 2 | 100.0% |
| `xslt-1.iso-pattern-templating` | 12 | 12 | 100.0% |
| `xslt-1.iso-reporting` | 45 | 45 | 100.0% |
| `xslt-1.iso-rule-based-validation` | 12 | 12 | 100.0% |
| `xslt-1.iso-schema-composition` | 11 | 11 | 100.0% |
| `xslt-2.iso-instance-document-selection` | 2 | 2 | 100.0% |
| `xslt-2.iso-pattern-templating` | 12 | 12 | 100.0% |
| `xslt-2.iso-reporting` | 45 | 45 | 100.0% |
| `xslt-2.iso-rule-based-validation` | 14 | 13 | 92.8% |
| `xslt-2.iso-schema-composition` | 11 | 11 | 100.0% |
<!-- conformance:schematron-sets:end -->

The acceptance of XSLT stage 4 (own test schemas and four cases of the suite, which also run once per binding, `xslt1` and `xslt2`) publishes its own row in the job summary, `NetEvolve.Schemas.Schematron (stage 4 goldens)`:

<!-- conformance:schematron-stage4:begin -->
**20 of 21 cases pass, a rate of 95.2%**
<!-- conformance:schematron-stage4:end -->

The failing case is a documented limitation ([#877](https://github.com/dailydevops/schemas/issues/877)) (under the `xslt2` binding only, see the known failures below).

#### Excluded cases

The suite file of the binding `xslt-3-2025` lists three cases that no selected binding lists. The bindings `xslt-3` and `xslt-3-2025` are not selected, because the `xslt3` binding is owned by SCH-21 ([#378](https://github.com/dailydevops/schemas/issues/378)), so these cases are skipped and do not count:

- `iso-schema-composition/schema-phase-from.xml`
- `iso-pattern-templating/pattern-abstract-default-values.xml`
- `iso-rule-based-validation/rule-visit-each.xml`

#### Known failures

**[#877](https://github.com/dailydevops/schemas/issues/877)** (1 case): Documented limitation: the let binds the sequence of its child nodes, which is correct; the second schema of the case calls contains($foobar, ...) with a two-item sequence (an xsl:message element and a text node), the type error NES3301 under XPath 2.0, and the engine has no XPath 1.0 compatibility mode, so the case needs XPath 1.0 semantics.

- `iso-rule-based-validation/let-value-element-content.xml`

**[#2259](https://github.com/dailydevops/schemas/issues/2259)** (2 cases): The svrl:fired-rule/@document and svrl:active-pattern/@documents attributes do not name the primary document.

- `iso-reporting/svrl-active-pattern-documents-primary.xml`
- `iso-reporting/svrl-fired-rule-document-primary.xml`

### EN 16931 golden tests

The CEN EN 16931 validation artefacts, release 1.3.17, are a real rule set. The archive is pinned by checksum in [`tests/conformance/suites/cen-en16931.json`](https://github.com/dailydevops/schemas/blob/main/tests/conformance/suites/cen-en16931.json) and is fetched, never committed. The cases are every `test` of the unit-test corpus and every official example of the UBL and CII syntaxes, and each case compares the rules that fire with the expected ones.

<!-- conformance:schematron-en16931:begin -->
**1,174 of 1,174 cases pass, a rate of 100.0%** on `net10.0`.
<!-- conformance:schematron-en16931:end -->

No case is baselined or excluded. The job summary publishes the row `NetEvolve.Schemas.Schematron (EN 16931 goldens)`.

```bash
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/En16931GoldenTests/*"
```

The archive ships each rule set as multi-file source and as a flattened single file. The explicit conformance test `En16931PreprocessedTests` validates every UBL and CII case with both and requires the same set of fired rule ids, which checks the include and abstract-pattern expansion without expectation data. Both rule sets agree on every case, so no case is excluded.

The same archive adds two test sets of positive cases, each with its own rate row. The EDIFACT binding (`edifact/schematron/EN16931-EDIFACT-validation.sch`) validates the ISO 20625 XML form of an invoice; the XML examples of `edifact/examples` run against it, and the `.TXT` interchange files next to them are not read, because no EDIFACT parser is involved. The complete UBL invoices and credit notes of `test/testfiles` run against the UBL rule set. Every document must be valid.

<!-- conformance:schematron-en16931-extended:begin -->
**9 of 9 EDIFACT examples and 29 of 29 UBL test files pass, a rate of 100.0%** on `net10.0`.
<!-- conformance:schematron-en16931-extended:end -->

No case is baselined or excluded.

```bash
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/En16931ExtendedGoldenTests/*"
```

### XLIFF 2.1 golden tests

The OASIS XLIFF 2.1 advanced validation rule sets and the test suite of the XLIFF TC are pinned by checksum in [`tests/conformance/suites/xliff.json`](https://github.com/dailydevops/schemas/blob/main/tests/conformance/suites/xliff.json) and are fetched, never committed. The cases are every `.xlf` file of the `valid` and `invalid` folders of `test-suite/core` and `test-suite/modules`. The folder is the expected verdict; the observed verdict is the XSD step and the Schematron step together, with all nine rule sets attached to every instance as the upstream NVDL script does, and an attribute in the `fs` or `itsm` namespace that the module XSD does not declare reported as the NVDL attribute sections do.

<!-- conformance:schematron-xliff:begin -->
**181 of 221 applicable cases pass, a rate of 81.9%** on `net10.0`. The other cases are the 40 known failures below.
<!-- conformance:schematron-xliff:end -->

None of them is an engine defect found so far; the causes were checked against the rule files of the pinned archive. Every known failure is an entry of `XliffRun.KnownFailures`, linked to an issue; a regression and an unexpected pass fail the run. Re-check the cases when the pin moves. The job summary publishes the row `NetEvolve.Schemas.Schematron (XLIFF 2.1 goldens)`.

```bash
dotnet test --project tests/NetEvolve.Schemas.Schematron.Tests.Integration --configuration Release --framework net10.0 --treenode-filter "/*/*/XliffGoldenTests/*"
```

**[#1363](https://github.com/dailydevops/schemas/issues/1363)** (40 cases): The pinned rule sets do not decide the instance as stated.

- 34 invalid instances that no rule detects: `xml:space` consistency, `xml:lang` on `file`, `group`, `unit`, `source`, and `target`, the form of `srcLang`, the ids of extension elements, the fragment identifier syntax, the change tracking module (no rule set in the archive), and attribute values that the XSD types as `xs:string` (`Bad-slr_*`, `Bad-mtc_*`).
- 6 valid instances that a rule rejects: `fs.sch` tests `@isolate` instead of `isolated` (`allExtensions`, `withModulesAttributesInEc`), `matches.sch` and `glossary.sch` do not accept a `ref` of the form `#t=id` (`withMatches`, `withGlossary`), `xliff_core_2.1.sch` resolves a comment `ref` only in the form `#n=id` (`withReferences`), and `resource_data.sch` rejects a `resourceItemRef` without `resourceItem` when the language of `res:target` differs from `trgLang` (`Good-res_source-has-no-content-and-href`).

## Limitations

- **Compilers older than C# 14.** `SchemaValidator.ForSchematron(...)` is a C# 14 extension member. A compiler without extension member syntax calls the public static extension class directly, named `SchematronSchemaValidatorExtensions` and declared in the namespace `NetEvolve.Schemas`. It has the same overloads and returns the same builder:

  ```csharp
  var builder = SchematronSchemaValidatorExtensions.ForSchematron(schema);
  ```

- **No `ReadOnlyMemory<T>` overload.** With one, a `byte[]` or `char[]` argument is ambiguous for compilers older than C# 14; pass `memory.Span` instead.
- **Pattern-level `let`.** A `let` of a pattern is lexical unless `WithGlobalPatternLets(true)` is set, see [Global pattern-level variables](#global-pattern-level-variables) ([#615](https://github.com/dailydevops/schemas/issues/615)). With the switch on, a pattern `let` with the name of a schema-level name is an error, so a schema that relies on shadowing needs the default.
- **`as` on `let`.** The `as` attribute of a `let` takes any built-in XPath 2.0 sequence type (item types, kind tests, and occurrence indicators): the value is converted by the function conversion rules and matched at run time (`NES3201`, XPTY0004). A type that cannot be bound, such as an unknown name or a schema-aware type, fails at `Build` with `NES3007`. The `as` of `xsl:variable` with `select` and of `xsl:iterate` parameters is still limited to `xs:string`, `xs:boolean`, `xs:double`, and `xs:integer`.
- **XSLT in a schema.** Declarations of XSLT build, and stylesheet functions and keys are callable from XPath, but one suite case, a `let` with element content, stays a baselined known failure under the `xslt2` binding (a documented limitation; the issue [#877](https://github.com/dailydevops/schemas/issues/877) is closed). The `let` binds the sequence of its child nodes, which is correct; the second schema of the case calls `contains($foobar, ...)` with a two-item sequence, the type error `NES3301` under XPath 2.0, and the engine has no XPath 1.0 compatibility mode, so the case needs XPath 1.0 semantics; see [XSLT constructs](#xslt-constructs).
- **Subordinate documents (`documents`).** The `documents` attribute of a pattern or group ([#388](https://github.com/dailydevops/schemas/issues/388)) is an expression that is evaluated once per run and pattern with the instance document node as the context item, in the scope of the pattern, so the variables of the schema and the pattern are visible. Every item is a reference: a node contributes its string value and is resolved against its own base URI (the system identifier of the instance, `xml:base` included), a string against the base URI of the instance. Each distinct absolute URI is requested once per run through the resolver of the builder (with `doc()`, which shares its limits), read under the `ValidationLimits`, and the rules of the pattern run over its document node instead of over the instance; the instance itself is not walked by that pattern. `svrl:active-pattern/@documents` lists the resolved URIs separated by a space, and `svrl:fired-rule/@document` names the document the rule fired in (so `SchematronPatternEvent.Documents` and `SchematronRuleEvent.Document` carry those URIs). The default resolver denies every document, so a schema with `documents` fails at `Build` with `SCH-DOC-DENIED`; with another resolver a refused document is `SCH-DOC-DENIED`, a missing, oversized, or malformed document carries its own code, each as an error of the run, and the next document is still evaluated. `phase/@from` scopes the nodes of the instance only. The primary document is not yet named by `svrl:fired-rule/@document` and `svrl:active-pattern/@documents` ([#2259](https://github.com/dailydevops/schemas/issues/2259)). Design choice: the free sources do not fix these semantics.
- **`visit-each`.** The expression of the `visit-each` attribute of a rule is evaluated with each node matched by the rule context as the context item, and the rule fires once per selected node: its `let` elements, asserts, and reports run with the visited node as the context item, and findings are located at the visited node. Only the context nodes count as matched, so later rules of the same pattern skip only those nodes. Design choice: the free sources do not fix these semantics ([#387](https://github.com/dailydevops/schemas/issues/387)).
- **Phase attributes.** The `from` attribute of the selected phase ([#385](https://github.com/dailydevops/schemas/issues/385)) is a path expression evaluated once per document relative to the document root; the active patterns fire only on nodes that are descendant-or-self of a selected node, an empty selection is silent, and an expression that fails to compile or to evaluate is an error. When a phase carries both `from` and `when`, both have to hold. The `when` attribute of the selected phase ([#386](https://github.com/dailydevops/schemas/issues/386)) is an XPath condition evaluated once per document, with the document node as the context item and the schema, parameter, and phase variables in scope; a false result activates no pattern, so the document is valid and no rule fires, and an expression that fails to compile or to evaluate is an error. Design choice: the free sources do not fix these semantics.
- **Include and extends.** An `extends` with `href` and no fragment identifier accepts a `library` or any `rule` root (abstract or not; the `extends` of that rule are followed, and a cycle is `NES3110`), while one with a fragment identifier must select an abstract rule. An `href` with a fragment identifier selects the element with that `id` or `xml:id` in the target document; a fragment that matches no element is `ModuleInvalid`. The selected fragment keeps the `ns` declarations of its source document, so the same prefix may map to different namespaces in different fragments of one schema.
- **SVRL.** An SVRL `id` is written only for an author id, and a `svrl:error` in the output is not a failure of the run.
- **Messages.** White space only text around `value-of` is kept in a message ([#920](https://github.com/dailydevops/schemas/issues/920)).
- **Locations.** A problem of an expression is located by the base URI of the schema and by the line and column within the text of the expression, and a dynamic problem has no line and column ([#881](https://github.com/dailydevops/schemas/issues/881)). `last()` in a predicate without a known size equals `position()` ([#883](https://github.com/dailydevops/schemas/issues/883)).
- **Thread safety.** A validator is immutable and thread-safe; a `WithReportSink` view and a builder are not.
- **Compile cost.** Every `Build` compiles the schema once; a validation compiles nothing.

## Requirements

- .NET 10 or higher, or any runtime that implements .NET Standard 2.0 (the package targets `netstandard2.0`, `net10.0`, and `net11.0`; the tests run on `net9.0`, `net10.0`, and `net11.0`, and `net9.0` runs the `netstandard2.0` build)
- `NetEvolve.Schemas.XPath`, `NetEvolve.Schemas.Xml`, `NetEvolve.Schemas`, and `NetEvolve.Arguments` as dependencies; on `netstandard2.0` also `Microsoft.Bcl.AsyncInterfaces`, `System.Memory`, and `System.Threading.Tasks.Extensions`
- The call `SchemaValidator.ForSchematron(...)` needs C# 14; older compilers use the named class, see [Limitations](#limitations)

## Related Packages

- [**NetEvolve.Schemas**](https://www.nuget.org/packages/NetEvolve.Schemas/) - Core abstractions: validation limits, resource resolvers, and the validator anchor
- [**NetEvolve.Schemas.Xml**](https://www.nuget.org/packages/NetEvolve.Schemas.Xml/) - XML 1.0 reader and the document tree that the documents are read into
- [**NetEvolve.Schemas.XPath**](https://www.nuget.org/packages/NetEvolve.Schemas.XPath/) - The XPath engine that runs the expressions of a schema
- [**NetEvolve.Schemas.Xsd**](https://www.nuget.org/packages/NetEvolve.Schemas.Xsd/) - XML Schema (XSD) validation
- [**NetEvolve.Schemas.DependencyInjection**](https://www.nuget.org/packages/NetEvolve.Schemas.DependencyInjection/) - Registration of the validators with `Microsoft.Extensions.DependencyInjection`

## Documentation

For complete documentation, please visit the [official documentation](https://github.com/dailydevops/schemas/blob/main/README.md).

## Contributing

Contributions are welcome! Please read the [Contributing Guidelines](https://github.com/dailydevops/schemas/blob/main/CONTRIBUTING.md) before submitting a pull request.

## Support

- **Issues**: Report bugs or request features on [GitHub Issues](https://github.com/dailydevops/schemas/issues)
- **Documentation**: Read the full documentation at [https://github.com/dailydevops/schemas](https://github.com/dailydevops/schemas)

## License

This project is licensed under the MIT License - see the [LICENSE](https://github.com/dailydevops/schemas/blob/main/LICENSE) file for details.

---

> [!NOTE]
> **Made with ❤️ by the NetEvolve Team**
> Visit us at [https://www.daily-devops.net](https://www.daily-devops.net) for more information about our services and solutions.
