<?xml version="1.0" encoding="UTF-8"?>
<!-- Own xslt4 test schema: the XPath 4.0 syntax that is merged, read inside a Schematron rule set. -->
<sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" queryBinding="xslt4">
  <sch:pattern id="syntax">
    <sch:rule id="inventory" context="inventory">
      <sch:assert id="otherwise" test="(item[@kind = 'none'] otherwise item[1])/@id = 'i1'">The fallback must select the first item.</sch:assert>
      <sch:assert id="braced-if" test="empty(if (count(item) gt 2) { 'many' })">An inventory holds at most two items.</sch:assert>
      <sch:assert id="pipeline" test="(item/@id => string-join(',') -> upper-case(.)) = 'I1,I2'">The ids must read I1,I2 after the pipeline.</sch:assert>
      <sch:assert id="mapping-arrow" test="every $n in (item/@qty =!> number()) satisfies $n gt 0">Every quantity must be positive.</sch:assert>
      <sch:assert id="focus-function" test="fn { . * 2 }(21) = 42">The focus function doubles its context item.</sch:assert>
      <sch:assert id="replicate" test="string-join(replicate('ab', 2), '') = 'abab'">Replicate repeats its input.</sch:assert>
      <sch:assert id="operator-synonyms" test="item[1] precedes item[2] and 6 × 7 = 42 and 6 ÷ 3 = 2">The operator synonyms must read as their symbols.</sch:assert>
      <sch:assert id="new-functions" test="all-equal(replicate(7, 3)) and foot((1, 2, 3)) = 3 and count(trunk((1, 2, 3))) = 2">The sequence functions must agree.</sch:assert>
    </sch:rule>
  </sch:pattern>
</sch:schema>
