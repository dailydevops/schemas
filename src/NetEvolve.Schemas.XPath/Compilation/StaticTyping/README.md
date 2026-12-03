# Static typing (DEF-41, #53) - smallest opt-in slice

The Static Typing Feature of XPath 2.0 (section 2.2.3.1) is optional. The engine type-checks at run time; this folder holds the first
slice of a compile-time check, behind an **internal** switch (`ExpressionCompiler.TryCompile(..., staticTyping: true)`,
`XPathEngine.TryCompile(..., staticTyping: true)`). No public member exposes it; the default stays off.

## What the slice does

For an arithmetic operation (`+ - * div idiv mod`, unary `+` and `-`) whose operands are single atomic literals (after constant
folding, so `(1 + 2) + 'a'` counts too), the operator table is asked for the pair of static types. A pair without an entry is **XPTY0004
while the expression is compiled**, located at the operation, also in a branch that is never evaluated (`if (false()) then 1 + 'a' else 2`).
The check uses the table that the evaluation uses, so it is exact: it never rejects what the evaluation would accept.

Everything else keeps the dynamic check: paths, variables, function calls, conditionals, comparisons, `xs:untypedAtomic` operands,
the XPath 1.0 compatibility mode.

## Remaining work if the feature is wanted (see the PR for the cost estimate)

1. A static type lattice (sequence type = item type + occurrence) and an inference pass over every node kind (about 60 lowerings).
2. Static function signatures from the function registry (XP-53) for the argument and result types of calls.
3. Pessimistic inference for paths, predicates, `if`, `for`, `let`, quantified expressions, typeswitch-free XPath 2.0 constructs.
4. A public builder option (a public API decision), and the QT3 `staticTyping` cases as evidence (the suite is not reachable from CI sandboxes without the download).
