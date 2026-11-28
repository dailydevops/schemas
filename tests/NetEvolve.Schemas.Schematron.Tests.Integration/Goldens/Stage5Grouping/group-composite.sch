<?xml version="1.0" encoding="UTF-8"?>
<!-- Stage 5 golden schema: xsl:for-each-group with composite="yes" inside xsl:function; the key of an item is the whole sequence of sku and lot. -->
<sch:schema xmlns:sch="http://purl.oclc.org/dsdl/schematron" xmlns:xsl="http://www.w3.org/1999/XSL/Transform" xmlns:xs="http://www.w3.org/2001/XMLSchema" xmlns:f="urn:f" queryBinding="xslt3">
  <sch:ns prefix="f" uri="urn:f"/>
  <xsl:function name="f:pair-counts" as="xs:integer*">
    <xsl:param name="items" as="element()*"/>
    <xsl:for-each-group select="$items" group-by="@sku, @lot" composite="yes">
      <xsl:sequence select="count(current-group())"/>
    </xsl:for-each-group>
  </xsl:function>
  <xsl:function name="f:run-counts" as="xs:integer*">
    <xsl:param name="items" as="element()*"/>
    <xsl:for-each-group select="$items" group-adjacent="@sku, @lot" composite="yes">
      <xsl:sequence select="count(current-group())"/>
    </xsl:for-each-group>
  </xsl:function>
  <sch:pattern id="batches">
    <sch:rule id="batch-pairs" context="batch">
      <sch:assert id="pair-count" test="max(f:pair-counts(item)) le 2">No pair of sku and lot may appear more than twice in a batch.</sch:assert>
    </sch:rule>
    <sch:rule id="batch-runs" context="shipment">
      <sch:assert id="run-count" test="max(f:run-counts(item)) le 1">No pair of sku and lot may repeat in a row in a shipment.</sch:assert>
    </sch:rule>
  </sch:pattern>
</sch:schema>
