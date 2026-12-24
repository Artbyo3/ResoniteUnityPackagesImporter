using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using UnityPackageImporter.Extractor;
using UnityPackageImporter.Models;

internal static class FailureReportDiagnosabilityTests
{
    internal const string FixtureGuid = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    internal const string MalformedPrefabYaml = "--- !u!1001 &1\nPrefabInstance: [\n";

    internal static void Register(Action<string, Action> test)
    {
        test("Skin bone mapping failures keep a distinct reason instead of InvalidStructuredData", () =>
        {
            InvalidDataException missing = Catch<InvalidDataException>(() =>
                SkinBoneMapping.Resolve(new[] { "Head" }, new[] { ("Other", new object()) }));
            InvalidDataException ambiguous = Catch<InvalidDataException>(() =>
                SkinBoneMapping.Resolve(new[] { "Head" }, new[] { ("Head", new object()), ("Head", new object()) }));
            Check(ReportFailureDetails.Classify(missing).ToString() == "SkinBoneUnresolved",
                "Missing authored skin bones were not given a distinct reason: " + ReportFailureDetails.Classify(missing));
            Check(ReportFailureDetails.Classify(ambiguous).ToString() == "SkinBoneUnresolved",
                "Ambiguous authored skin bones were not given a distinct reason: " + ReportFailureDetails.Classify(ambiguous));
            string report = Render(missing);
            Check(report.Contains("Reason: SkinBoneUnresolved") && report.Contains("Detail: No authored skin bone matches 'Head'."),
                "Skin-bone report lost its distinct reason or sanitized detail.");
            Check(!report.Contains("Reason: InvalidStructuredData"),
                "Skin-bone failure was still collapsed into InvalidStructuredData.");
        });
        test("ImportResult.Require keeps a distinct reason and sanitized action text", () =>
        {
            var blocked = ImportResult.Evaluate(true, false, NativeAvatarReadiness.MissingIk, 0, 0, 0);
            InvalidOperationException error = Catch<InvalidOperationException>(() => blocked.Require(ImportOutputAction.CreateAvatar));
            Check(ReportFailureDetails.Classify(error).ToString() == "ImportActionNotReady",
                "ImportResult.Require was not given a distinct reason: " + ReportFailureDetails.Classify(error));
            string report = Render(error);
            Check(report.Contains("Reason: ImportActionNotReady") &&
                report.Contains("Detail: This import is not ready for the requested action"),
                "Action-gate report withheld the require failure text.");
        });
        test("IO failures keep a distinct reason and sanitized path detail", () =>
        {
            var error = new IOException(@"Could not read C:\Users\sample-account\AppData\Local\avatar.mat");
            Check(ReportFailureDetails.Classify(error).ToString() == "IoError",
                "IOException was not given a distinct reason: " + ReportFailureDetails.Classify(error));
            string report = ImportFailureReport.Build(StructuredImportReportTests.Sample() with
            {
                Exceptions = ImportFailureReport.CaptureExceptions(error, out _)
            }, new ReportSanitizer("sample-account"));
            Check(report.Contains("Reason: IoError") && report.Contains("Detail: Could not read <local path>"),
                "IO report withheld the sanitized error text.");
            Check(!report.Contains(@"C:\Users\sample-account") && !report.Contains("sample-account"),
                "IO report exposed a local path or username.");
        });
        test("Sanitized Detail strips paths, usernames, GUIDs and long object IDs", () =>
        {
            const string guid = "e9357ac6af6331a4d9538b7fc8745d6d";
            var error = new InvalidDataException(
                @"Transform 8773007775650283060 could not resolve prefab target 6866332237670371181 in " + guid +
                @" at C:\Users\sample-account\avatar.prefab");
            string report = ImportFailureReport.Build(StructuredImportReportTests.Sample() with
            {
                Exceptions = ImportFailureReport.CaptureExceptions(error, out _)
            }, new ReportSanitizer("sample-account"));
            Check(report.Contains("Detail: Transform <id> could not resolve prefab target <id> in <guid> at <local path>"),
                "Sanitized Detail lost its technical wording or retained identifying values.");
            Check(!report.Contains(guid) && !report.Contains("8773007775650283060") &&
                !report.Contains("6866332237670371181") && !report.Contains("sample-account") &&
                !report.Contains(@"C:\Users\"),
                "A GUID, original object ID, username or local path escaped.");
        });
        test("Generated malformed-prefab package reports PrefabYamlMalformed with sanitized path detail", () =>
        {
            string report = RenderFixtureReport();
            Check(report.Contains("Error: InvalidDataException") && report.Contains("Reason: PrefabYamlMalformed"),
                "Fixture report lost the prefab YAML reason.");
            Check(report.Contains("Cause: SemanticErrorException") && report.Contains("Reason: YamlParseFailed"),
                "Fixture report lost the YAML parser cause.");
            Check(report.Contains("Detail: Malformed prefab YAML: <local path>"),
                "Fixture report withheld or unsanitized the prefab YAML path.");
            Check(!report.Contains("Reason: InvalidStructuredData") && !report.Contains(FixtureGuid),
                "Fixture report collapsed the YAML failure or exposed the fixture GUID.");
        });
    }

    internal static string RenderFixtureReport(string? packagePath = null)
    {
        string root = Path.Combine(Path.GetTempPath(), "failure-fixture-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(root);
        try
        {
            string package = packagePath ?? Path.Combine(root, "malformed-prefab.unitypackage");
            if (packagePath == null) WriteFixture(package);
            var files = UnityPackageExtractor.Unpack(package, Path.Combine(root, "cache"));
            var index = UnityPackageAssetIndex.Build(files);
            try { PrefabAssemblySelection.Create(index.Prefabs); }
            catch (InvalidDataException error)
            {
                return ImportFailureReport.Build(new ImportReportData(
                    new("0.0.9", "Unknown", "Unknown", ReportOsFamily.Other, "en"),
                    Guid.Empty, DateTimeOffset.Parse("2026-01-01T00:00:00Z"), ImportReportStage.Models,
                    ImportFailureReport.CaptureExceptions(error, out _),
                    Array.Empty<ReportPackage>(), 1, null,
                    new Dictionary<ReportWarningCategory, int>(), Array.Empty<ReportWarning>(), 0,
                    Array.Empty<ReportObjectFailure>()), new ReportSanitizer());
            }
            throw new Exception("Malformed prefab fixture was accepted.");
        }
        finally { Directory.Delete(root, true); }
    }

    internal static void WriteFixture(string package)
    {
        using var output = File.Create(package);
        using var gzip = new GZipStream(output, CompressionMode.Compress);
        using var writer = new TarWriter(gzip, TarEntryFormat.Ustar);
        WriteEntry(writer, FixtureGuid + "/pathname", "Assets/Broken.prefab\n");
        WriteEntry(writer, FixtureGuid + "/asset", MalformedPrefabYaml);
        WriteEntry(writer, FixtureGuid + "/asset.meta", "fileFormatVersion: 2\nguid: " + FixtureGuid + "\nPrefabImporter: {}\n");
    }

    private static void WriteEntry(TarWriter writer, string name, string content)
    {
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(content));
        writer.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, name) { DataStream = data });
    }

    private static string Render(Exception error) =>
        ImportFailureReport.Build(StructuredImportReportTests.Sample() with
        {
            Exceptions = ImportFailureReport.CaptureExceptions(error, out _)
        }, new ReportSanitizer());

    private static T Catch<T>(Action action) where T : Exception
    {
        try { action(); }
        catch (T error) { return error; }
        throw new Exception("Expected " + typeof(T).Name);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
