<?xml version="1.0" encoding="UTF-8"?>
<!-- Own xslt4 test schema: the XSLT 3.0 subset (function, for-each-group, decimal-format) with XPath 4.0 expressions. -->
<sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:f="urn:synthetic:f" queryBinding="xslt4">
  <sch:ns prefix="f" uri="urn:synthetic:f"/>
  <xsl:decimal-format name="plain" decimal-separator="." grouping-separator=","/>
  <xsl:function name="f:group-sizes" as="xs:integer*">
    <xsl:param name="entries" as="element()*"/>
    <xsl:for-each-group select="$entries" group-by="@group">
      <xsl:sequence select="count(current-group())"/>
    </xsl:for-each-group>
  </xsl:function>
  <sch:pattern id="subset">
    <sch:rule id="catalog" context="catalog">
      <sch:assert id="unique-ids" test="count(distinct-values(entry/@id)) = count(entry)">Every id must be unique.</sch:assert>
      <sch:assert id="group-size" test="max(f:group-sizes(entry)) le 2">A group holds at most two entries.</sch:assert>
      <sch:assert id="format" test="format-number(1234.5, '#,##0.00', 'plain') = '1,234.50'">The named format must apply.</sch:assert>
      <sch:report id="piped-count" test="(entry -> count(.)) gt 3">The catalog holds more than three entries.</sch:report>
    </sch:rule>
  </sch:pattern>
</sch:schema>
