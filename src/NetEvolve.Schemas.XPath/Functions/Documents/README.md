# Document, text, and ID functions

The functions that reach documents and text resources (`fn:doc`, `fn:doc-available`, `fn:collection`, `fn:unparsed-binary`, `fn:unparsed-text`,
`fn:unparsed-text-available`, `fn:unparsed-text-lines`) and the ID functions (`fn:id`, `fn:idref`) on top of the function registry
(`Functions/Binding`). One registration file (`Registration.cs`) stages the group into the default catalog. **Every access goes through the
resolver of the evaluation context, which denies by default**: a context without a resolver, and `DenyAllResourceResolver`, refuse every
URI, so nothing is read from a file system or a network.

| Function                      | Arity | Versions                              | Result type                | Notes                                                                                    |
| ----------------------------- | ----- | ------------------------------------- | -------------------------- | ---------------------------------------------------------------------------------------- |
| `fn:doc`                      | 1     | 2.0, 3.0, 3.1                         | `document-node()?`         | pooled per evaluation context; FODC0002, FODC0005                                        |
| `fn:doc`                      | 2     | 4.0                                   | `document-node()?`         | option map (see below); XPTY0004, FODC0002, FODC0005, FODC0008, FODC0009                        |
| `fn:doc-available`            | 1     | 2.0, 3.0, 3.1                         | `xs:boolean`               | `false` for every condition of FODC0002 and for a reference that is no URI               |
| `fn:collection`               | 0..1  | 2.0, 3.0, 3.1                         | `node()*`                  | declared or resolver-listed collections; FODC0002, FODC0004 (DEF-49, #61)                |
| `fn:collection`               | 2     | 4.0                                   | `node()*`                  | option map (see below); XPTY0004, FORX0001, FORX0002, FODC0002                           |
| `fn:uri-collection`           | 0..1  | 3.0, 3.1                              | `xs:anyURI*`               | the member URIs, nothing loaded; FODC0002, FODC0004 (DEF-49, #61)                        |
| `fn:uri-collection`           | 2     | 4.0                                   | `xs:anyURI*`               | option map (see below); XPTY0004, FORX0001, FORX0002, FODC0002                           |
| `fn:unparsed-binary`          | 1     | 4.0                                   | `xs:base64Binary?`         | the octets as loaded, pooled with the text functions; a fragment identifier is refused; FOUT1170 |
| `fn:unparsed-text`            | 1..2  | 3.0, 3.1; 2.0 with the XSLT 2.0 host  | `xs:string?`               | FOUT1170, FOUT1190, FOUT1200                                                             |
| `fn:unparsed-text-available`  | 1..2  | 3.0, 3.1; 2.0 with the XSLT 2.0 host  | `xs:boolean`               | never raises an error                                                                    |
| `fn:unparsed-text-lines`      | 1..2  | 3.0, 3.1                              | `xs:string*`               | a line ends at LF, CR, or CR LF only                                                     |
| `fn:id`                       | 1..2  | 2.0, 3.0, 3.1                         | `element()*`               | attributes of DTD type ID; document order, no duplicates, the first element of a duplicate |
| `fn:idref`                    | 1..2  | 2.0, 3.0, 3.1                         | `node()*`                  | attributes of DTD type IDREF and IDREFS; with annotations also nodes of type `xs:IDREF`  |

- A reference is resolved against the static base URI by RFC 3986, 5.2 (`UriReference` of the core), and the resolver gets a
  `ResourceRequest` of kind `XPathDocument` or `XPathText` with the reference as written, the base URI, and the absolute URI. A reference
  that is relative against no absolute base never reaches the resolver.
- One pool per evaluation context: the same absolute URI yields the identical document node (`is` is true), and the resolver is asked once.
  The decoded text of the text functions is pooled by URI and encoding, so the available function and the function itself agree. A failed
  load is pooled too. All requests of a context count against `ValidationLimits.MaxExternalResources`.
- The text of a resource is decoded strictly (no replacement characters) and must consist of XML characters. Without an encoding a byte order
  mark of UTF-16 decides, and UTF-8 is the default; the mark is dropped.
- Under XPath 4.0 the second argument of the three text functions is an option map or an encoding name (the map `{ "encoding": $name }`), or
  empty: `encoding`, `normalize-newlines` (`fn:unparsed-text` and `fn:unparsed-text-available`; `fn:unparsed-text-lines` always splits at
  CR, LF, and CR LF and rejects the key with XPTY0004), and `fallback`, which replaces each byte sequence that cannot be decoded and each character that is no XML character
  with U+FFFD. An option of the wrong type is XPTY0004 (also for `fn:unparsed-text-available`), an unknown key is ignored, and a resource that
  the resolver denies stays denied with options (FOUT1170, `false`). The XPath 3.1 form and lower keep the encoding string. The media type of the
  resource and `bin:infer-encoding` are not consulted: the byte order mark and the encoding option decide, as before.
- `fn:id` and `fn:idref` read the tree once into an index that is kept with the tree.

## Limitations

- A call reaches the evaluation context only, which carries no static context, so the functions hold the static base URI and the XML reader
  options themselves, as `fn:static-base-uri` does (#752, #806). The functions of the default catalog hold neither: a relative reference
  is unresolvable (FODC0002 and FOUT1170), and a document is loaded with the secure reader defaults, so a document type declaration needs a
  function built over `XmlReaderOptions.Default.WithDtdProcessing(true)`. Binding the functions to the schema base URI is SCH-63.
- The pool lives beside the evaluation context (the context is outside the work package), as long as the context, and survives `Reset`. The
  size of a resource and the number of requests follow `ValidationLimits.Default`, because the evaluation limits carry neither.
- A fragment identifier and a character that no URI may contain make a reference invalid (FODC0005 for `fn:doc`, `false` for `fn:doc-available`, and FOUT1170 for the text functions); the
  fragment is not resolved against the document.
- `fn:collection` and `fn:uri-collection` (DEF-49, #61) know the collections of `XPathEvaluationContext.AvailableCollections` first and an `ICollectionResourceResolver` second, and raise FODC0002 otherwise; the empty argument selects `DefaultCollection`. The members are pooled like `fn:doc` documents, duplicates are dropped. The QT3 collection test sets stay excluded until the catalog environments with collections are wired.
- The text functions know the encodings `UTF-8`, `UTF-16`, `UTF-16LE`, `UTF-16BE`, `ISO-8859-1`, and `US-ASCII` (any case); every other
  name is FOUT1190. `UTF-16` without a byte order mark is big endian. No encoding is inferred from a media type. FOUT1200 is raised for a
  character that is no XML character only; bytes that the encoding does not allow are FOUT1190. Under XPath 4.0 (and `fn:csv-doc`) a
  failure under a given encoding is always FOUT1190, which includes a byte order mark that contradicts the encoding; without an encoding, a
  resource that starts with an invalid byte order mark (`FF FF` or `FE FE`) is FOUT1200, and other undecodable bytes stay FOUT1190.
- IDs are the attributes that the attribute declarations of the document type declaration type as ID, IDREF, or IDREFS. ID typing through
  `xml:id` is DEF-67 (#79). A value is matched as written, so a DTD ID with a colon matches although the data model wants an `xs:NCName`.
  FODC0001 is never raised, because every tree is rooted in a document node.
  `fn:id` and `fn:element-with-id` (XPath 3.x) also read the annotations of the evaluation context (`XPathEvaluationContext.TypedDocument`, for
  example the annotated tree of a schema validation, #2592), by the `is-id` accessor: a node is an ID when its typed value is exactly one
  atomic value of `xs:ID` or a type derived from it. So an attribute of such a type makes its element an ID, an element of such a type is an
  ID itself for `fn:id` and makes its parent the element with that ID for `fn:element-with-id`, a list type of `xs:ID` counts for one item,
  and a union type when its accepting member does. A source that gives no typed value is asked for the type annotation.
  `fn:idref` reads the same annotations by the `is-idrefs` accessor: an attribute or element is an IDREF when its typed value is one or more
  atomic values, each of `xs:IDREF` or a type derived from it (a list type counts per item, a union type by its accepting member; an empty
  or nilled value does not). Without annotations only the DTD attributes of type IDREF and IDREFS are found.
- The XSLT `document()` function is SCH-63; the HTTP resolver is DEF-53 (#65); `fn:json-doc` is DEF-44 (#56).

## Load options (XPath 4.0)

`fn:doc($source, $options)` reads the option map into `XPathDocumentLoadOptions`: `trust-external`, `dtd-validation`, `xinclude`,
`use-xsi-schema-location`, `retain-location`, and `strip-space` (`all`, `none`, `conditional`). `stable` is accepted with either value and
`xsd-validation` takes `skip`, `strict`, `lax`, and `type Q{uri}local` (FODC0008 for any other value, including a type name that is not an EQName and the types `xs:untyped` and `xs:untypedAtomic`). `strict` and `lax` need
`XPathHostSlots.DocumentValidator` (FODC0009 without one). `type Q{uri}local` validates the document element against that simple or complex type and needs a validator that can assess a type, which the validator of the Xsd package is (FODC0009 for any other validator, which never gets the load as a plain strict one; FODC0008 for a type that the schema does not define); a document that is not valid is FODC0014, and the failure is
pooled. The pool keeps the annotated tree, and every context that holds a validator reads its types; `XPathEvaluationContext.TypedDocument`
takes precedence for the nodes it annotates. Schema location hints go through the resolver only under `trust-external`. An unknown key without a namespace or a value of the wrong type is XPTY0004; a key
that is an `xs:QName` in a namespace is ignored. Every option set has its own pooled document, an option never widens what the resolver
serves, and `xinclude` fetches a target only under `trust-external`. Under XPath 4.0 a load that the options make impossible is told apart by its error code, see
below; under XPath 3.1 and lower it is FODC0002. Under the `xslt4` binding of Schematron, `document($uris, $options)` takes the
same map plus `base-uri` and applies it to every reference, and `doc` has the same two-argument form; the other bindings are unchanged.

`retain-location` is accepted and has no effect: element positions are always retained, and `fn:location` reports them.

`use-xsi-schema-location` is accepted and has no effect: it applies only when XSD validation takes place on load, which is not offered
(tracked in [#3145](https://github.com/dailydevops/schemas/issues/3145)).

### `fn:doc` and `fn:doc-available` under XPath 4.0

Checked against qt4cg/qtspecs commit `f0c99407` ([#3356](https://github.com/dailydevops/schemas/issues/3356)). The `V40` forms of both functions
load a document the way `fn:parse-xml` does: a document type declaration is read, and the internal subset serves the entity expansion, which
XPath 3.1 and lower (and `document()`) still refuse. `fn:doc-available` has the same two-argument form as `fn:doc`.

- External resources are secure by default. The external subset, the external parameter entities, and the external general entities are read only
  when the option `trust-external` is `true` **and** the host has set `XPathEvaluationContext.AllowExternalEntities`, so an expression cannot
  widen the policy of the host. A document that needs one of them otherwise is FODC0016 and the resolver is not asked for it. With both set the
  resolver still decides about every URI, and every request counts against `MaxExternalResources`; an exhausted limit is FODC0002.
- `xinclude` needs `trust-external` alone, as for `fn:parse-xml`. Without it an include that needs a fetch is FODC0016 (an include with a fallback, or
  one that needs no fetch, still works), and a failed include is FODC0002.
- `dtd-validation` needs a document type declaration and checks the content against it: FODC0007 for a document without one and for an invalid one.
  The external subset is read only when it is trusted (see above). Whitespace-only text that the DTD marks as ignorable (directly within an element
  with element content) is dropped under `dtd-validation`, whatever `strip-space` says; without `dtd-validation` the DTD does not take part, and
  `strip-space` alone decides.
- `stable` is accepted with either value; every load is stable. `retain-location` is accepted, as before.
- `fn:doc-available` is `false` instead of raising an error whenever `fn:doc` would raise FODC0002, FODC0005, FODC0007, FODC0014, or FODC0016, and
  for FODC0009 (a validation that the host cannot do, a processor limitation). It raises XPTY0004 for an invalid option map and FODC0008 for an
  `xsd-validation` mode that does not exist, as `fn:doc` does.
- A failed load is pooled with its error code, so `fn:doc-available` followed by `fn:doc` gives the same code without a second request. A
  load under `trust-external` while the host allows external entities is pooled apart from one that does not, so turning the switch off never
  returns a tree that was loaded with it, and a switch that is turned on is honored by the next call. A failure of the load of XPath 4.0 is a plain
  retrieval failure (FODC0002) for XPath 3.1 and lower, and a retrieval failure of the load of XPath 3.1 and lower (the members of
  `fn:collection` still load that way) is tried again by `fn:doc` under XPath 4.0.

### Options of `fn:collection` and `fn:uri-collection` (XPath 4.0)

The two-argument forms (`CollectionOptions`) check the type of every option (XPTY0004 for an unknown key, a key that is no string, or a value of the
wrong type) and apply these in the engine, without any change to the resolver interfaces:

- `match` and `match-flags` filter the absolute member URIs with the regular expression dialect of `fn:matches` before a member is loaded (FORX0001 for
  invalid flags, FORX0002 for an invalid pattern); `fn:uri-collection` filters the URIs it returns.
- `ignore-errors` (`fn:collection` only) skips a member that cannot be loaded instead of raising FODC0002.
- `xml-options` (`fn:collection` only) is read like the option map of `fn:doc` and applies to every member load, which then is a load of XPath 4.0.
- `stable`, `form`, `recursive`, `file-extensions`, `json-options`, `text-options`, `html-options`, and `csv-options` are validated and otherwise ignored:
  the members of a collection stay XML documents, and no resolver is told the form or the recursion. `fn:uri-collection` knows `stable`, `form`,
  `recursive`, `match`, and `match-flags` only.

Limitations: `fn:collection` without options still loads its members the way XPath 3.1 does and shares the pool with `fn:doc`. With
`dtd-validation` the content is parsed up to three times (the load, the DTD validator, and the reader of the declarations for the ignorable
whitespace), each of which requests a trusted external subset; every request counts against the limit, and a limit that is reached in any of the
three is FODC0002. Schema validation (`xsd-validation` and its modes) is unchanged: it needs the validator of the host.

### `fn:parse-xml` and `fn:parse-xml-fragment` under XPath 4.0

Checked against qt4cg/qtspecs commit `f0c99407`. The `V40` forms of both functions take an `xs:hexBinary` or `xs:base64Binary` `$value` as well
as a string, and a two-argument form with an option map. The encoding of a binary value of `fn:parse-xml` is detected from a byte order mark or the
XML declaration; the one of `fn:parse-xml-fragment` is a byte order mark of UTF-16, else UTF-8, as for `fn:unparsed-text`, and a text declaration
is ignored. A string ignores a byte order mark and the encoding of its declaration. The one-argument form of XPath 3.1 and its behavior are unchanged.

`fn:parse-xml($value, $options)` reads `base-uri` (also the base against which the parser resolves a relative system identifier; it is
returned as given and defaults to the static base URI), `dtd-validation`, `xinclude`, `trust-external`, `strip-space` (default `none`),
`retain-location` (accepted and ignored, because the tree keeps no location), and the `xsd-validation` and `use-xsi-schema-location`
options, which share the validator seam of `fn:doc`: `xsd-validation` takes `skip`, `strict`, `lax`, and `type …`. `strict` and `lax`
validate the parsed tree with `XPathHostSlots.DocumentValidator`, so the nodes carry the schema defaults and types (FODC0009 without a
validator, FODC0008 for any other value, FODC0014 when the document is not valid). `type Q{uri}local` validates the document element against
that simple or complex type, as for `fn:doc`: it needs a validator that can assess a type (FODC0009 for any other validator, which never gets
the load as a plain strict one) and a type that the schema defines (FODC0008 otherwise, raised before the string is parsed). The option is
additive: a host without a type-capable validator sees the FODC0009 of before. `fn:parse-xml-fragment` has no `xsd-validation` option. `strip-space` is applied before the
validation. Schema location hints (`use-xsi-schema-location`) are never fetched: the validator gets a resolver that denies every request, so
a document that needs a hint is not valid. `dtd-validation` needs a document type declaration and checks the content against it (FODC0007
for a document without one and for an invalid one); the external subset is read only when it is trusted, see below.

`fn:parse-xml-fragment($value, $options)` reads `base-uri`, `strip-space`, and `retain-location` only; every other key is XPTY0004, and a
fragment never reads an external resource.

External resources are secure by default under `V40`. The external subset, the external parameter entities, and the external general
entities of `fn:parse-xml` are read only when the option `trust-external` is `true` **and** the host has set
`XPathEvaluationContext.AllowExternalEntities`, so an expression cannot widen the policy of the host. A document that needs one of them
otherwise is FODC0016, and the resolver is not asked at all. With both set, the resolver still decides about every URI, and every request
counts against `MaxExternalResources`. `xinclude` needs `trust-external` alone; without it a document with an include that needs a fetch is
FODC0016 (an include that has a fallback, or that needs no fetch, still works), and a failed include is FODC0002.

Whitespace-only text that the DTD marks as ignorable is dropped under `dtd-validation`, whatever `strip-space` says, as for `fn:doc`.

Limitations: with `dtd-validation` the content is parsed up to three times (the load, the DTD validator, and the reader of the declarations),
each of which requests a trusted external subset; every request counts against the limit. The result is not pooled; every call validates
its own tree.
