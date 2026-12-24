using UnityPackageImporter.Models;

internal static class ImportFailureReportTests
{
    internal static void Register(Action<string, Action> test)
    {
        test("Failure report preserves typed stage, causes and sanitized error detail", () =>
        {
            var cause = new IOException(@"Could not read C:\Users\TestUser\AppData\Local\avatar.mat");
            var error = new InvalidOperationException("Material conversion failed", cause);
            var report = ImportFailureReport.Build("Clothing install", error, DateTimeOffset.Parse("2026-10-13T08:30:00Z"));

            Check(report.Contains("Stage: InstallOutfit", StringComparison.Ordinal), "The failed stage must be recorded.");
            Check(report.Contains("Error: InvalidOperationException", StringComparison.Ordinal), "The outer failure type must be recorded.");
            Check(report.Contains("Cause: IOException", StringComparison.Ordinal), "The inner failure type must be recorded.");
            Check(report.Contains("Reason: IoError", StringComparison.Ordinal), "IO failures must keep a distinct reason code.");
            Check(report.Contains("Detail: Material conversion failed", StringComparison.Ordinal), "The outer sanitized error text must be recorded.");
            Check(report.Contains("Detail: Could not read <local path>", StringComparison.Ordinal), "The IO error text must keep its technical wording after path sanitization.");
            Check(!report.Contains(@"C:\Users\TestUser", StringComparison.OrdinalIgnoreCase), "The report must not include local account paths.");

            var forwardSlash = ImportFailureReport.Sanitize("Error at C:/Users/TestUser/AppData/Local/mesh.fbx");
            Check(forwardSlash == "Error at <local path>", "Forward slash Windows path must be sanitized.");

            var unixPath = ImportFailureReport.Sanitize("Failed opening /home/testuser/project/model.fbx");
            Check(unixPath == "Failed opening <local path>", "Unix home path must be sanitized.");

            var fileUri = ImportFailureReport.Sanitize("Loaded file:///C:/Users/testuser/package.unitypackage");
            Check(fileUri == "Loaded <local path>", "File URI path must be sanitized.");

            var trailing = ImportFailureReport.Sanitize(@"Could not read C:\Users\TestUser\avatar.mat; parser rejected data");
            Check(trailing == "Could not read <local path>; parser rejected data",
                "Path sanitization must keep diagnostic text that follows the path.");
        });
        test("Failure report maps all material customizer stages to MaterialCustomization", () =>
        {
            foreach (string stage in new[]
            {
                "Change material preset",
                "Open material customizer",
                "Browse package materials",
                "Replace mesh material",
                "Restore original mesh material"
            })
                Check(ImportFailureReport.Stage(stage) == ImportReportStage.MaterialCustomization,
                    "Unexpected stage mapping for: " + stage);
        });
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
