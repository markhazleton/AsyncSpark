using System.Diagnostics;
using System.IO;

namespace AsyncSpark.Tests.Verification;

[TestClass]
public class CoverageGateTests
{
    [TestMethod]
    [DataRow("", false)]
    [DataRow("<not-xml", false)]
    [DataRow("<coverage lines-valid=\"0\" lines-covered=\"0\"/>", false)]
    [DataRow("<coverage lines-valid=\"100\" lines-covered=\"101\"/>", false)]
    [DataRow("<coverage line-rate=\"1\"/>", false)]
    [DataRow("<coverage lines-valid=\"1000\" lines-covered=\"799\"/>", false)]
    [DataRow("<coverage lines-valid=\"1000\" lines-covered=\"800\"/>", true)]
    [DataRow("<coverage lines-valid=\"1000\" lines-covered=\"950\"/>", true)]
    public async Task Gate_FailsClosedAndUsesUnroundedLineCounters(string xml, bool expectedSuccess)
    {
        var root = FindRoot();
        var directory = Path.Combine(Path.GetTempPath(), "asyncspark-coverage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            if (xml.Length != 0)
                await File.WriteAllTextAsync(Path.Combine(directory, "coverage.cobertura.xml"), xml);
            var info = new ProcessStartInfo("pwsh")
            {
                RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false,
                CreateNoWindow = true
            };
            foreach (var argument in new[] { "-NoProfile", "-File", Path.Combine(root, ".github", "scripts", "check-coverage.ps1"),
                "-ResultsDirectory", directory })
                info.ArgumentList.Add(argument);
            using var process = Process.Start(info);
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            try { await process.WaitForExitAsync(deadline.Token); }
            catch { process.Kill(entireProcessTree: true); throw; }
            Assert.AreEqual(expectedSuccess, process.ExitCode == 0, await output + await error);
        }
        finally { Directory.Delete(directory, recursive: true); }
    }

    private static string FindRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null && !File.Exists(Path.Combine(directory.FullName, "AsyncSpark.sln")))
            directory = directory.Parent;
        return directory?.FullName ?? throw new DirectoryNotFoundException("Solution root not found.");
    }
}
