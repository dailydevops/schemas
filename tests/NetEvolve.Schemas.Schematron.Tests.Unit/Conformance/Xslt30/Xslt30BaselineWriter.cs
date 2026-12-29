namespace NetEvolve.Schemas.Schematron.Tests.Unit.Conformance.Xslt30;

using System.Collections.Generic;
using System.IO;
using System.Linq;
using NetEvolve.Schemas.Conformance.Baseline;

/// <summary>The baseline writer: one file per test set listing the cases that do not pass, in stable order; files of earlier runs are removed.</summary>
internal static class Xslt30BaselineWriter
{
    public static void Write(string directory, IEnumerable<(Xslt30Case Case, Xslt30Verdict Verdict)> results)
    {
        if (Directory.Exists(directory))
        {
            foreach (var file in Directory.GetFiles(directory, "*.txt"))
            {
                File.Delete(file);
            }
        }

        foreach (var set in results.GroupBy(r => r.Case.TestSet, System.StringComparer.Ordinal))
        {
            BaselineFiles.Save(directory, set.Key, set.Where(r => !r.Verdict.Passed).Select(r => r.Case.Id));
        }
    }
}
