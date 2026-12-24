using System.Diagnostics;
using UnityPackageImporter.Extractor;
using UnityPackageImporter.Models;

internal static class AssimpDecodeIsolationTests
{
    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("Assimp decode isolation: any Assimp failure tries fallback and skips the model", () =>
        {
            string root = FindRepositoryRoot();
            string source = File.ReadAllText(Path.Combine(root, "UnityPackageImporter", "Models", "FileImportTaskScene.cs"));
            check(!source.Contains("ReportFailureReason.FbxInvalidIdType", StringComparison.Ordinal),
                "Assimp decode fallback must run for every Assimp failure, not only FbxInvalidIdType.");
            check(source.Contains("ModelDecodeFallback.Decode", StringComparison.Ordinal),
                "FileImportTaskScene must decode FBX files through ModelDecodeFallback.");
            check(source.Contains("DecodeSkipped = true", StringComparison.Ordinal) &&
                  source.Contains("ModelDecodeStatus.Skipped", StringComparison.Ordinal),
                "A model that still fails Assimp decode must be skipped so the rest of the import can continue.");
            check(!source.Contains("catch (AssimpException fbxError) when", StringComparison.Ordinal),
                "The sanitizer catch must not stay limited to one Assimp error class.");
        });

        test("Issue 161 fixture: truncated binary FBX 7400 extracts, fails sanitizer recovery, and is not an ID-type error", () =>
        {
            string root = FindRepositoryRoot();
            string work = Path.Combine(Path.GetTempPath(), "assimp-decode-fixture-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(work);
            try
            {
                string fixtureDir = Path.Combine(work, "fixture");
                GenerateFixture(root, fixtureDir);
                string package = Path.Combine(fixtureDir, "issue-161-decode.unitypackage");
                check(File.Exists(package), "Fixture generator must write issue-161-decode.unitypackage.");
                string extracted = Path.Combine(work, "extracted");
                var files = UnityPackageExtractor.Unpack(package, extracted);
                string bad = files.Single(path => path.EndsWith("truncated-7400.fbx", StringComparison.OrdinalIgnoreCase));
                var facts = ReportModelFactsReader.Read(bad);
                check(facts.Format == ReportModelFormat.FbxBinary && facts.Version == 7400,
                    "Issue #161 fixture must be a binary FBX with format version 7400.");
                check(!FbxBinaryConnectionSanitizer.TrySanitizeFile(bad, Path.Combine(work, "sanitized.fbx"), out int removed) && removed == 0,
                    "A truncated FBX 7400 file must not be recoverable by the PO/PP sanitizer.");
                const string assimpMessage = "Error importing file: FBX-Parser unexpected end of file";
                var reason = ReportFailureDetails.Assimp(assimpMessage);
                check(reason != ReportFailureReason.FbxInvalidIdType,
                    "The truncated FBX 7400 Assimp error must not classify as FbxInvalidIdType.");
                string? assimp = FindAssimp();
                if (assimp != null)
                {
                    var decode = RunAssimp(assimp, bad);
                    check(decode.ExitCode != 0, "Assimp must fail to decode the truncated FBX 7400 fixture.");
                    check(decode.Output.Contains("FBX-Parser", StringComparison.Ordinal) ||
                          decode.Output.Contains("FBX-Tokenize", StringComparison.Ordinal) ||
                          decode.Output.Contains("unexpected end of file", StringComparison.OrdinalIgnoreCase),
                        "Assimp must report an FBX parser failure for the truncated fixture. Output: " + decode.Output);
                    string good = files.FirstOrDefault(path => path.EndsWith("triangle.fbx", StringComparison.OrdinalIgnoreCase));
                    if (good != null)
                    {
                        var goodDecode = RunAssimp(assimp, good);
                        check(goodDecode.ExitCode == 0, "The companion triangle FBX must still decode after the bad model fails.");
                    }
                }
            }
            finally
            {
                Directory.Delete(work, true);
            }
        });
    }

    private static void GenerateFixture(string root, string outputDir)
    {
        string script = Path.Combine(root, "scripts", "Generate-AssimpDecodeFixture.py");
        string python = FindPython() ?? throw new InvalidOperationException("Python is required to generate the Assimp decode fixture.");
        var start = new ProcessStartInfo(python, Quote(script) + " " + Quote(outputDir))
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start the fixture generator.");
        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0)
            throw new InvalidOperationException("Fixture generator failed: " + stderr + stdout);
    }

    private static (int ExitCode, string Output) RunAssimp(string assimp, string modelPath)
    {
        var start = new ProcessStartInfo(assimp, "info " + Quote(modelPath))
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start Assimp.");
        string output = process.StandardOutput.ReadToEnd() + process.StandardError.ReadToEnd();
        process.WaitForExit();
        return (process.ExitCode, output);
    }

    private static string? FindAssimp()
    {
        foreach (string name in new[] { "assimp", "assimp.exe" })
        {
            string? found = FindOnPath(name);
            if (found != null) return found;
        }
        return null;
    }

    private static string? FindPython()
    {
        foreach (string name in new[] { "python3", "python" })
        {
            string? found = FindOnPath(name);
            if (found != null) return found;
        }
        return null;
    }

    private static string? FindOnPath(string fileName)
    {
        string? path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrEmpty(path)) return null;
        foreach (string folder in path.Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(folder)) continue;
            string candidate = Path.Combine(folder, fileName);
            if (File.Exists(candidate)) return candidate;
        }
        return null;
    }

    private static string Quote(string value) => "\"" + value.Replace("\"", "\\\"") + "\"";

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Tests", "Importer.RegressionTests.csproj")) &&
                Directory.Exists(Path.Combine(directory.FullName, "UnityPackageImporter")))
                return directory.FullName;
        throw new DirectoryNotFoundException("Cannot find repository root above the regression test executable.");
    }
}
