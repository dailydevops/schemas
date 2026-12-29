# XSLT 4.0 instruction audit

Result of the review of the `xslt4` query binding against the XSLT 4.0 draft ([#2780](https://github.com/dailydevops/schemas/issues/2780)).

- **Baseline:** `main` of [qt4cg/qtspecs](https://github.com/qt4cg/qtspecs) at commit `f0c99407a0db5b0f23fe892f2c6a66602aaece49` (2026-12-15), `specifications/xslt-40/src/xslt.xml` and `element-catalog.xml`. The draft is not final.
- **Reviewed:** 2026-12-23. **Status updated:** 2026-12-27, `main` at `255ef67b`. Open pull requests are not counted.
- **Method:** New elements come from the element references of the draft and the known-element list of the registry. Changes come from the change markers of the draft and the attribute lists of the element catalog. The draft has no 3.0 catalog to diff, so a new attribute that is not marked as a change can be missing.

Status: **supported**; **partial** (the rest is named in the same row); **rejected** (build error that names it); **3.0 rules** (compiles and follows XSLT 3.0); **out of scope**. Under `xslt3` and older bindings the 4.0 additions stay unsupported or ignored.

## New elements

All elements that only XSLT 4.0 has are implemented under `xslt4`. Under `xslt3` each is rejected with an error that names it, unless it has an `xsl:fallback` child in instruction position.

| Element | Status | Issue |
|---|---|---|
| `xsl:switch` | supported | [#2882](https://github.com/dailydevops/schemas/issues/2882) |
| `xsl:select` | supported | [#2883](https://github.com/dailydevops/schemas/issues/2883) |
| `xsl:array`, `xsl:array-member` | supported; `xsl:array-member` returns a root JNode and is only valid below `xsl:array` | [#2884](https://github.com/dailydevops/schemas/issues/2884), [#3011](https://github.com/dailydevops/schemas/issues/3011) |
| `xsl:record` | partial: built-in named record types of the function library are not resolved | [#2885](https://github.com/dailydevops/schemas/issues/2885) |
| `xsl:record-type`, `xsl:field` | partial: `visibility` does not limit use of the name; constructor calls take no keyword arguments | [#2886](https://github.com/dailydevops/schemas/issues/2886), [#2901](https://github.com/dailydevops/schemas/issues/2901) |
| `xsl:item-type` | partial: `visibility` does not limit use of the name | [#2887](https://github.com/dailydevops/schemas/issues/2887), [#2901](https://github.com/dailydevops/schemas/issues/2901) |
| `xsl:note` | supported | [#2888](https://github.com/dailydevops/schemas/issues/2888) |
| `xsl:package-location` | partial: `path-in-archive`, `archive-type`, `format` other than `xslt`, and shadow attributes are rejected | [#2889](https://github.com/dailydevops/schemas/issues/2889) |

## Changes to existing constructs

| XSLT 4.0 change | Status | Issue |
|---|---|---|
| `xsl:if` `then`, `else` | supported | [#2890](https://github.com/dailydevops/schemas/issues/2890) |
| `select` on `xsl:when` and `xsl:otherwise` of `xsl:choose` | rejected | [#2890](https://github.com/dailydevops/schemas/issues/2890) (closed) |
| `separator` on `xsl:for-each`, `xsl:apply-templates` | supported | [#2891](https://github.com/dailydevops/schemas/issues/2891) |
| `xsl:text` `select` and content; `cdata` on `xsl:text`, `xsl:value-of` | supported; `cdata` has no effect without serialization | [#2892](https://github.com/dailydevops/schemas/issues/2892), [#33](https://github.com/dailydevops/schemas/issues/33) |
| `xsl:for-each-group` `split-when`, `merge-when` | partial: `position()` and `last()` in `merge-when` raise `XPDY0002` | [#2893](https://github.com/dailydevops/schemas/issues/2893) |
| `xsl:analyze-string` `compiled-regex`; `select` on its children | supported | [#2894](https://github.com/dailydevops/schemas/issues/2894) |
| `xsl:map` `select`, `duplicates` | supported | [#2895](https://github.com/dailydevops/schemas/issues/2895) |
| `xsl:sequence` `as` | supported | [#2896](https://github.com/dailydevops/schemas/issues/2896) |
| `xsl:evaluate` `trusted` (default `no`) | supported | [#2897](https://github.com/dailydevops/schemas/issues/2897) |
| `xsl:function` optional parameters, no-namespace names, `cache` | partial: calls take no keyword arguments; `variadic` is not in the pinned draft and is rejected | [#2898](https://github.com/dailydevops/schemas/issues/2898) |
| `xsl:mode` enclosing mode, `as`, `copy-namespaces`, `typed` | supported | [#2899](https://github.com/dailydevops/schemas/issues/2899) |
| `xsl:mode` `on-no-match="shallow-copy-all"` | rejected: the draft names it but defines no rules | [#2899](https://github.com/dailydevops/schemas/issues/2899) (closed) |
| `xsl:use-package` `xsl:with-param`; private parameters | partial: a sequence constructor in `xsl:with-param` is rejected | [#2900](https://github.com/dailydevops/schemas/issues/2900) |
| `xsl:accept`, `xsl:expose` for item and record types | rejected, deferred until the draft says more | [#2901](https://github.com/dailydevops/schemas/issues/2901) |
| `xsl:catch` variables `err:stack-trace`, `err:additional`, `err:map` | supported | [#2902](https://github.com/dailydevops/schemas/issues/2902) |
| `xsl:source-document`, `xsl:merge-source` options | supported; `use-xsi-schema-location` is accepted and has no effect | [#2903](https://github.com/dailydevops/schemas/issues/2903), [#2986](https://github.com/dailydevops/schemas/issues/2986), [#3145](https://github.com/dailydevops/schemas/issues/3145) |
| `xsl:merge-source` `validation` | supported: `strict` and `lax` under `xslt4` with one imported schema, the documents of `for-each-source`; `type` is not supported | [#3231](https://github.com/dailydevops/schemas/issues/3231) |
| `xsl:source-document` `stable` | supported: every load is stable | [#3115](https://github.com/dailydevops/schemas/issues/3115) |
| `xsl:source-document` `type` | supported under `xslt4` with one imported schema, also as `type Q{uri}local` of the `xsd-validation` option; `xs:untypedAtomic` is not supported | [#3230](https://github.com/dailydevops/schemas/issues/3230) |
| Composite keys in `xsl:sort`, `xsl:merge-key` | supported | [#2904](https://github.com/dailydevops/schemas/issues/2904) |
| `xsl:decimal-format` multi-character symbols | supported | [#2905](https://github.com/dailydevops/schemas/issues/2905) |
| New serialization parameters and the `csv` method on `xsl:output` | accepted under `xslt4` except `canonical` (deferred, still rejected); `xsl:output` itself has no effect on validation, and `fn:transform` runs under `xslt3` | [#2906](https://github.com/dailydevops/schemas/issues/2906), [#2989](https://github.com/dailydevops/schemas/issues/2989), [#33](https://github.com/dailydevops/schemas/issues/33) |
| `schema-role`, `xsl:import-schema` `role` | partial: rejected on global variable and parameter values and on children that the parent compiles | [#2907](https://github.com/dailydevops/schemas/issues/2907) |
| `fixed-namespaces`, `xpath-default-namespace="##any"`, duplicate `xsl:include`, simplified stylesheets | supported | [#2908](https://github.com/dailydevops/schemas/issues/2908) |
| Shadow attribute `_fixed-namespaces` | rejected | [#3035](https://github.com/dailydevops/schemas/issues/3035) |
| Capturing accumulators (`capture`) | supported; streaming is separate | [#2909](https://github.com/dailydevops/schemas/issues/2909), [#2509](https://github.com/dailydevops/schemas/issues/2509) |
| Named template called by an element name | supported | [#2910](https://github.com/dailydevops/schemas/issues/2910) |
| Self-referencing global variables | supported for inline functions; other self-references stay `XTDE0640` | [#2911](https://github.com/dailydevops/schemas/issues/2911) |
| `xsl:apply-imports`, `xsl:next-match` pass parameters on | supported | [#2912](https://github.com/dailydevops/schemas/issues/2912) |
| Default priorities (union patterns, `.[P]`, `intersect`, `except`) | supported | [#2913](https://github.com/dailydevops/schemas/issues/2913) |
| Item-type, map, array, record, JNode patterns | partial: item-type, map, and array patterns are supported; record and JNode patterns are rejected | [#2914](https://github.com/dailydevops/schemas/issues/2914) |
| Value comparison of `xsl:key`, `xsl:for-each-group` | supported; codepoint collation only | [#2915](https://github.com/dailydevops/schemas/issues/2915), [#55](https://github.com/dailydevops/schemas/issues/55) |
| JNodes in `xsl:copy` and `shallow-copy` | 3.0 rules | [#2916](https://github.com/dailydevops/schemas/issues/2916), [#3011](https://github.com/dailydevops/schemas/issues/3011) |
| 4.0 element with `xsl:fallback` | rejected or supported, never replaced by the fallback | [#2881](https://github.com/dailydevops/schemas/issues/2881) |
| 4.0 attribute that no instruction reads | rejected | [#2880](https://github.com/dailydevops/schemas/issues/2880) |

## Out of scope

| XSLT 4.0 change | Reason |
|---|---|
| `main-module` on `xsl:stylesheet` | Information for development tools, no effect on a result. |
| Binary and file module functions in static expressions and `xsl:evaluate` | EXPath modules, not part of the instruction registry. |
| `fn:apply-templates`, the `character-map` function, `xs:QName` arguments of `key` and `function-available`, zero-arity atomic constructors, `trusted-external`, ordered maps, `fn:atomic-equal` | XPath and function library, tracked with [#50](https://github.com/dailydevops/schemas/issues/50). |
| Validation text moved to the functions specification, the term "atomic item", removed feature names, the removed `??`/`!!` conditional | Editorial or conformance wording, no instruction change. |

Instructions and attributes of XSLT 3.0 that did not change are covered by the [instruction table of the package README](../../src/NetEvolve.Schemas.Schematron/README.md).
