# fn:xsd-validator

`fn:xsd-validator` of XPath and XQuery Functions and Operators 4.0, measured against the draft at `qt4cg/qtspecs` commit
`f0c99407a0db5b0f23fe892f2c6a66602aaece49`. One registration file (`Registration.cs`) stages the function into the default catalog. The function is visible
under `V40` only; XPath 3.1 and lower do not know it.

| Function           | Arity | Result                                                                                       |
| ------------------ | ----- | -------------------------------------------------------------------------------------------- |
| `fn:xsd-validator` | 0..1  | a function item of arity one that returns an `fn:validation-result-record?` (a map) per node |

## Seam

The XPath package does not reference the XSD package. The host assigns the validator of the `NetEvolve.Schemas.Xsd` package to
`XPathHostSlots.DocumentValidator` (`IXsdValidator.ToXPathDocumentValidator()`), as it does for the `xsd-validation` option of `fn:doc`. That validator also
implements the **internal** interface `IXPathSchemaAssemblingValidator`, which the function uses to assemble a schema from the options and to validate with it.
A validator that does not implement it, and a host without a validator, raise FODC0009. There is no public API for this; it becomes public when a second
implementation is requested. The validator itself is the imported schema of the query (`use-imported-schema`).

## Behavior

- The schema is assembled once per call of `fn:xsd-validator`; every call of the returned function item reuses it. There is no cache, so a call inside a loop
  compiles again, and the XSD validator keeps the bytes of its schema documents alive for as long as it lives.
- Options: `trust-external`, `use-imported-schema`, `schema`, `target-namespace`, `schema-location`, `use-xsi-schema-location`, `xsd-version`,
  `validation-mode`, `type`, `return-typed-node`, and `return-error-details`. A key that is not an option is XPTY0004, as is a value of the wrong type, a
  `validation-mode` other than `strict`, `lax`, and `by-type`, and `by-type` without `type`. A key that is an `xs:QName` in a namespace is ignored.
- A schema that cannot be assembled (a compile error, conflicting components, a `type` that the schema does not define, a location that cannot be read) is
  FODC0015. `xsd-version` of 1.0 or 1.1 is accepted (a 1.0 validator compiles its documents as 1.1 when 1.1 is asked for); any other number is FODC0009.
- `schema` takes `element(xs:schema)` nodes, which are serialized with the namespaces in scope and compiled with their base URI. `schema-location` is
  resolved against the static base URI and requested through the resolver of the context, with or without `trust-external`; documents that those schemas
  include or import, and the schema location hints of an instance, are requested only with `trust-external`. Every request counts against
  `MaxExternalResources`, and the resolver can always refuse. The documents of the imported schema keep the resolver of its builder.
- `target-namespace` only names namespaces that the imported schema defines (anything else is FODC0015) and then brings in the imported schema.
- `use-xsi-schema-location` follows the hints of an instance; an unusable hint makes the node invalid (`is-valid` is false), not an error.
- The result map always has the keys `is-valid`, `typed-node`, and `error-details`. `typed-node` is the root of a deep copy with type annotations and
  defaults when the node is valid and `return-typed-node` is true: the document node for a document, a parentless element for an element,
  a parentless attribute for an attribute. The error details
  carry `message`, `rule` (when the schema compiler names a constraint), and `location` (`system-id`, `line-number`, `column-number`); `node` and
  `error-node` are left out, which the draft permits.
- The annotations of the typed node are those of the schema that validated it. A type test that names a user-defined type matches only when the query's
  schema provider is built from the same compiled schema (that is the case with `use-imported-schema` and nothing added).

- An attribute node is assessed on its own, without its element: no schema location hint and no `xsi:type` is read, so it loads nothing. `strict` needs a
  global attribute declaration of its name (a local attribute use does not apply), `lax` leaves an undeclared attribute valid and untyped, and `by-type`
  takes a simple type (a complex type gives `is-valid` false). The typed node is a parentless attribute. IDREF resolution, a constraint of a whole
  document, is not checked; a QName or NOTATION prefix is resolved against the namespaces in scope on the owner element. An
  `xs:ENTITY` value is invalid, because the attribute carries no unparsed entity declarations.

## Limitations

- The result map carries no record label, so a call of `fn:validation-result-record` as a declared record type is checked by the record coercion rules only
  (`xsd-validator-095` of the QT4 suite tests that coercion and stays a known failure).
- `trust-external` together with sandboxed evaluation is not distinguished; the engine has no sandbox mode.
