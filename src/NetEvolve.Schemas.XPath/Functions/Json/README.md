# JSON functions

`fn:parse-json`, `fn:json-doc`, `fn:json-to-xml`, and `fn:xml-to-json` (Functions and Operators 3.1, chapter 17; 4.0 draft pinned on
[#50](https://github.com/dailydevops/schemas/issues/50)). `fn:json-doc` reads its text through the same pool and resolver as
`fn:unparsed-text` (`../Documents`), so a denied resource stays denied.

## XPath 3.1

`fn:json-to-xml` keeps the lexical form of a number, ignores a leading byte order mark, and gives its result the static base URI as base
URI. `fn:xml-to-json` rejects an attribute in the namespace of the functions (FOJS0006), accepts a boolean `escaped` on any element
(it counts for strings only), and compares the keys of a map after their escape sequences are resolved. `fn:parse-json` still rejects a
byte order mark and returns `xs:double` for every number.

## XPath 4.0

The 4.0 forms are separate registrations with the version mask `V40`; XPath 3.1 keeps its rules.

| Function | What changes under `V40` |
| -------- | ------------------------ |
| all four | an empty option argument counts as the empty map |
| `fn:parse-json`, `fn:json-doc` | the options `null` (the value of JSON null, at most one item, XPTY0004 otherwise), `number-format` (`double`, `decimal`, `adaptive`, XPTY0004 otherwise), and `retain-order` (type checked; a map keeps the order of its entries anyway) |
| `fn:parse-json`, `fn:json-doc`, `fn:json-to-xml` | the permitted characters are those of XML 1.1: U+0000, unpaired surrogates, U+FFFE, and U+FFFF go to the `fallback` function (U+FFFD by default), whose atomic result is used as its string value; `escape` keeps only the characters that need it in escaped form (U+0000 to U+001F, U+007F to U+009F, backslash, and the characters that are not permitted), and duplicate keys are compared in that form; `fallback` together with `escape` is FOJS0005; a leading byte order mark is skipped |
| all four | an option that the function does not define is XPTY0004 unless its name is an `xs:QName` in a namespace (the option parameter conventions): `validate` for `fn:parse-json` and `fn:json-doc`, `null` and `number-format` for `fn:json-to-xml`, `number-parser`, and `spec`; `retain-order` is accepted as an option of this implementation |
| `fn:json-to-xml` | a `number` element keeps the lexical form of the input (as in XPath 3.1) |
| `fn:xml-to-json` | the option `escape-solidus`, a number keeps its lexical form adjusted to the JSON grammar (no plus sign, no redundant leading zeros, a digit on both sides of the decimal point), an option other than `indent` and `escape-solidus` is XPTY0004 (a QName in a namespace is ignored), and only XML white space is stripped around the text of a number or boolean (other white space is FOJS0006) |

## Limitations

- The option `validate` of `fn:json-to-xml` exists under `V40` only; under XPath 3.1 and lower it stays FOJS0004. Under `V40` the result is validated against the
  embedded `schema-for-json.xsd` of the pinned draft by the validator of the host (`XPathHostSlots.DocumentValidator`, an `IXsdValidator` of the XSD package
  that supports assembling schemas, as `fn:xsd-validator` needs). A host without one gets FOJS0004. The schema is part of the assembly and is assembled
  without a resolver, so the call never reads or fetches anything, and the imported schema of the host is not used. `duplicates` defaults to `reject`
  under `validate`, and `retain` is FOJS0005. A result that the schema rejects (a number outside the range of `xs:double`, for example `1e400`) is FOJS0001.
  The nodes carry the annotations of the schema (`j:arrayType`, `j:numberType`, ...) and a number has the typed value `xs:double`. Limitations: the
  declarations of the schema are not exposed to the static context, so `schema-element(j:array)` does not match (the QT4 cases `json-to-xml-017`, `-037`,
  and `-038`), and the base types that `fn:node-type-annotation` reports resolve by name through the schema in scope, so they need that schema in the
  static context (`fo-test-fn-node-type-annotation-004`). `fn:json-doc` has no `validate` option under `V40` (XPTY0004).
- The result tree of `fn:json-to-xml` is XML 1.0, except under `V40` when the result holds a control character (U+0001 to U+001F except tab, carriage return, and line feed) that
  `escape=false` keeps: the tree is then read as XML 1.1, which permits it. Under XPath 3.1 such a character goes to the `fallback` function. The base URI of the result document is not set.
- The option `liberal` accepts trailing commas, raw control characters, unknown escape sequences, and leading zeros; it does not accept a plus sign.
- `fn:json-doc` does not look at the media type of the resource. It leaves the characters of the text to the parser instead of applying the check of `fn:unparsed-text` (a control character outside a string is FOJS0001, and a character that XML does not permit inside a string goes to the `fallback` function), and bytes that are no UTF-8 are FOUT1200.
