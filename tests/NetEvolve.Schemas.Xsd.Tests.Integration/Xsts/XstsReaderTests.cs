namespace NetEvolve.Schemas.Xsd.Tests.Integration.Xsts;

public class XstsReaderTests
{
    private const string Suite = """
        <testSuite xmlns="http://www.w3.org/XML/2004/xml-schema-test-suite/" xmlns:xlink="http://www.w3.org/1999/xlink" name="t" releaseDate="2007-06-15" schemaVersion="t">
          <testSetRef xlink:href="m/o.testSet"/>
        </testSuite>
        """;

    private const string TestSet = """
        <testSet xmlns="http://www.w3.org/XML/2004/xml-schema-test-suite/" xmlns:xlink="http://www.w3.org/1999/xlink" contributor="t" name="O" version="1.1">
          <testGroup name="g">
            <schemaTest name="s">
              <schemaDocument xlink:href="../d/over.xsd"/>
              <schemaDocument xlink:href="../d/base.xsd"
                              role="overridden"/>
              <expected validity="valid"/>
            </schemaTest>
            <instanceTest name="i">
              <instanceDocument xlink:href="../d/i.xml"/>
              <expected validity="valid"/>
            </instanceTest>
          </testGroup>
        </testSet>
        """;

    [Test]
    public async Task Read_SchemaDocumentWithRoleOverridden_IsNotARootDocument(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var root = Path.Combine(Path.GetTempPath(), $"xsts-reader-{Guid.NewGuid().ToString("N")}");
        _ = Directory.CreateDirectory(Path.Combine(root, "m"));
        try
        {
            await File.WriteAllTextAsync(Path.Combine(root, "suite.xml"), Suite, cancellationToken);
            await File.WriteAllTextAsync(Path.Combine(root, "m", "o.testSet"), TestSet, cancellationToken);

            var cases = XstsReader.Read(root);

            await Assert.That(cases.Count).IsEqualTo(2);
            foreach (var testCase in cases)
            {
                await Assert.That(testCase.SchemaDocuments).IsEquivalentTo(["d/over.xsd"]);
            }
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
