#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityPackageImporter.Models;
using YamlDotNet.RepresentationModel;

internal static class RepoHygieneTests
{
    private static readonly HashSet<string> LegalHeaderFiles = new(StringComparer.Ordinal)
    {
        "UnityPackageImporter/Materials/Poiyomi/PoiyomiMaterialConverter.cs",
        "UnityPackageImporter/Materials/Poiyomi/PoiyomiRamp.cs",
        "UnityPackageImporter/Materials/Poiyomi/PoiyomiSettings.cs",
        "UnityPackageImporter/Materials/TexturePixelTransform.cs",
        "UnityPackageImporter/Models/LilToonMaterialConverter.cs",
        "UnityPackageImporter/Models/LilToonSettings.cs",
        "UnityPackageImporter/XXHash.cs"
    };

    private static readonly HashSet<string> ReflectionAllowlist = new(StringComparer.Ordinal)
    {
        "UnityPackageImporter/FrooxInternalBridge.cs",
        "UnityPackageImporter/Models/UnityPropertyPath.cs",
        "UnityPackageImporter/EngineCompatibilityCheck.cs",
        "UnityPackageImporter/Models/ReportFailureDetails.cs",
        "UnityPackageImporter/UI/LocalizationManager.cs",
        "UnityPackageImporter/Models/UnityBuiltinMeshes.cs",
        "UnityPackageImporter/Materials/Poiyomi/PoiyomiMaterialConverter.cs",
        "UnityPackageImporter/Properties/AssemblyInfo.cs"
    };

    private static readonly Dictionary<string, int> EmptyCatchRatchet = new(StringComparer.Ordinal)
    {
        ["UnityPackageImporter/Materials/Poiyomi/PoiyomiRamp.cs"] = 1,
        ["UnityPackageImporter/Models/BoundedTaskScheduler.cs"] = 1,
        ["UnityPackageImporter/Models/HumanoidRigSetup.cs"] = 1,
        ["UnityPackageImporter/Models/LilToonRamp.cs"] = 1,
        ["UnityPackageImporter/Models/MaterialCustomizerController.cs"] = 1,
        ["UnityPackageImporter/Models/PackageMaterialCatalog.cs"] = 1,
        ["UnityPackageImporter/Models/UnityStationBuilder.cs"] = 2,
        ["UnityPackageImporter/UI/LocalizationManager.cs"] = 3,
        ["Tests/AvatarImportSelectionTests.cs"] = 2,
        ["Tests/AvatarStructuralConversionTests.cs"] = 1,
        ["Tests/ClothingFoundationTests.cs"] = 1,
        ["Tests/EngineApiCheck.cs"] = 2,
        ["Tests/ImportResultTests.cs"] = 1,
        ["Tests/MaterialCustomizationTests.cs"] = 2,
        ["Tests/MaterialRecoveryTests.cs"] = 1
    };

    private static readonly Dictionary<string, int> BareNoThrowCatchRatchet = new(StringComparer.Ordinal)
    {
        ["Tests/EngineApiCheck.cs"] = 2,
        ["Tests/MaterialCustomizationTests.cs"] = 1,
        ["Tests/TexturePipelineNativeTests.cs"] = 1
    };

    private static readonly Dictionary<string, int> UnfilteredExceptionCatchRatchet = new(StringComparer.Ordinal)
    {
        ["UnityPackageImporter/FrooxEngineRepresentation/GameObjectTypes/MeshCollider.cs"] = 1,
        ["UnityPackageImporter/FrooxEngineRepresentation/GameObjectTypes/PrefabInstance.cs"] = 5,
        ["UnityPackageImporter/FrooxEngineRepresentation/GameObjectTypes/RotationConstraint.cs"] = 1,
        ["UnityPackageImporter/FrooxEngineRepresentation/GameObjectTypes/SkinnedMeshRenderer.cs"] = 2,
        ["UnityPackageImporter/Models/AvatarVisemeRuntime.cs"] = 1,
        ["UnityPackageImporter/Models/AvatarWardrobeRuntime.cs"] = 3,
        ["UnityPackageImporter/Models/BlendshapeInitialAppearanceAdapter.cs"] = 2,
        ["UnityPackageImporter/Models/BoundedTaskScheduler.cs"] = 1,
        ["UnityPackageImporter/Models/ContextMenuBuilder.cs"] = 1,
        ["UnityPackageImporter/Models/FileImportTaskScene.cs"] = 5,
        ["UnityPackageImporter/Models/HumanoidRigSetup.cs"] = 1,
        ["UnityPackageImporter/Models/ImportReportService.cs"] = 5,
        ["UnityPackageImporter/Models/ImportReportStore.cs"] = 1,
        ["UnityPackageImporter/Models/MaterialCustomizerController.cs"] = 1,
        ["UnityPackageImporter/Models/MaterialThumbnailGenerator.cs"] = 3,
        ["UnityPackageImporter/Models/ModelMetaParser.cs"] = 1,
        ["UnityPackageImporter/Models/ModelScaleHelper.cs"] = 1,
        ["UnityPackageImporter/Models/ModularAvatarAttachmentInstaller.cs"] = 3,
        ["UnityPackageImporter/Models/ModularAvatarInitialAppearance.cs"] = 2,
        ["UnityPackageImporter/Models/OwnedAttachmentTransaction.cs"] = 1,
        ["UnityPackageImporter/Models/PackageImportCoordinator.cs"] = 1,
        ["UnityPackageImporter/Models/PrefabVariantResolver.cs"] = 2,
        ["UnityPackageImporter/Models/SourceImportBatch.cs"] = 1,
        ["UnityPackageImporter/Models/ThumbnailTaskCache.cs"] = 1,
        ["UnityPackageImporter/Models/UnityPrefabImportTask.cs"] = 2,
        ["UnityPackageImporter/Models/UnityProjectImporter.cs"] = 1,
        ["UnityPackageImporter/Models/UnitySceneImportTask.cs"] = 2,
        ["UnityPackageImporter/Models/UnityStationBuilder.cs"] = 8,
        ["UnityPackageImporter/Models/VrcFxRuntime.cs"] = 2,
        ["UnityPackageImporter/UI/ImportErrorReportPanel.cs"] = 2,
        ["UnityPackageImporter/UI/LocalizationManager.cs"] = 8,
        ["UnityPackageImporter/UI/StationTemplateLoader.cs"] = 1,
        ["UnityPackageImporter/UnityPackageImporter.cs"] = 1,
        ["UnityPackageImporter/UniversalImporterPatch.cs"] = 1,
        ["Tests/FailureIsolationAndOwnershipTests.cs"] = 1,
        ["Tests/LocalizationManagerTests.cs"] = 2,
        ["Tests/ModelUnitConversionTests.cs"] = 1,
        ["Tests/PackageAudit.cs"] = 1,
        ["Tests/Program.cs"] = 1,
        ["Tests/SerializedSkinNativeAudit.cs"] = 1,
        ["Tests/UITemplateAudit.cs"] = 1,
        ["Tools/UITemplateTool/NativePackageAudit.cs"] = 2,
        ["Tools/UITemplateTool/NativeProviderRecovery.cs"] = 1,
        ["Tools/UITemplateTool/Program.cs"] = 2
    };

    private static readonly Dictionary<string, int> TypeTextMatchRatchet = new(StringComparer.Ordinal)
    {
        ["UnityPackageImporter/Models/AvatarPackageIndex.cs"] = 3,
        ["UnityPackageImporter/Models/VrcFuryWardrobeCompiler.cs"] = 1
    };

    private static readonly Dictionary<string, int> PlannerClampRatchet = new(StringComparer.Ordinal)
    {
        ["UnityPackageImporter/Models/AvatarPhysBonePlanner.cs"] = 9,
        ["UnityPackageImporter/Models/AvatarConstraintPlanner.cs"] = 1
    };

    private static readonly HashSet<string> EngineOnlyTestFiles = new(StringComparer.Ordinal)
    {
        "Tests/ModelUnitConversionTests.cs",
        "Tests/TexturePipelineNativeTests.cs"
    };

    private static readonly Regex PlannerClampPattern = new(
        @"\bMath\s*\.\s*(Clamp|Max)\s*\(",
        RegexOptions.CultureInvariant);

    private static readonly Regex CSharpTokens = new(""""
        //[^\r\n]*|/\*[\s\S]*?\*/|\$*(?<raw>"{3,})[\s\S]*?\k<raw>|\$?@"(?:""|[^"])*"|@?\$?"(?:\\.|[^"\\])*"|'(?:\\.|[^'\\])*'|[A-Za-z_][A-Za-z_0-9]*|[^\s]
        """", RegexOptions.IgnorePatternWhitespace | RegexOptions.CultureInvariant);

    private static readonly Regex ReflectionMemberCall = new(
        @"\.(GetMethod|GetField|GetProperty|GetNestedType|GetConstructor|GetEvent|GetMember)\s*\(",
        RegexOptions.CultureInvariant);

    private static readonly Regex TypeTextComponentPattern = new(
        @"asm:\s*VRCFury|ns:\s*VF\.|StartsWith\(""vrcfury:""|m_EditorClassIdentifier",
        RegexOptions.CultureInvariant);

    private static string FindRepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            if (File.Exists(Path.Combine(directory.FullName, "Tests", "Importer.RegressionTests.csproj")) &&
                Directory.Exists(Path.Combine(directory.FullName, "UnityPackageImporter")))
                return directory.FullName;
        throw new DirectoryNotFoundException("Cannot find repository root above the regression test executable.");
    }

    private static IEnumerable<(string RelPath, string Content)> EnumerateCSharpFiles(string root, params string[] folders)
    {
        foreach (string folder in folders)
        {
            string fullFolder = Path.Combine(root, folder);
            if (!Directory.Exists(fullFolder)) continue;
            foreach (string path in Directory.EnumerateFiles(fullFolder, "*.cs", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
            {
                string rel = Path.GetRelativePath(root, path).Replace('\\', '/');
                if (rel.Split('/').Any(segment => segment is "bin" or "obj")) continue;
                yield return (rel, File.ReadAllText(path));
            }
        }
    }

    private sealed record Token(string Text, int Line, bool IsComment, bool IsString);

    private static List<Token> Lex(string source)
    {
        var tokens = new List<Token>();
        int line = 1;
        int offset = 0;
        foreach (Match match in CSharpTokens.Matches(source))
        {
            line += source.AsSpan(offset, match.Index - offset).Count('\n');
            string text = match.Value;
            bool isComment = text.StartsWith("//", StringComparison.Ordinal) || text.StartsWith("/*", StringComparison.Ordinal);
            bool isString = !isComment && (text[0] == '"' || text[0] == '\'' || text[0] == '@' && text.Length > 1 && text[1] == '"' || text[0] == '$' && text.Contains('"'));
            tokens.Add(new Token(text, line, isComment, isString));
            line += text.AsSpan().Count('\n');
            offset = match.Index + match.Length;
        }
        return tokens;
    }

    private static void AuditNoComments(IEnumerable<(string RelPath, string Content)> files)
    {
        var errors = new List<string>();
        foreach (var (rel, content) in files)
        {
            var tokens = Lex(content);
            int firstCodeToken = tokens.FindIndex(t => !t.IsComment);
            int headerEnd = firstCodeToken < 0 ? tokens.Count : firstCodeToken;
            string headerText = string.Join("\n", tokens.Take(headerEnd).Where(t => t.IsComment).Select(t => t.Text));
            bool hasLegalHeader = LegalHeaderFiles.Contains(rel) &&
                (headerText.Contains("Copyright", StringComparison.OrdinalIgnoreCase) ||
                 headerText.Contains("MIT", StringComparison.OrdinalIgnoreCase) ||
                 headerText.Contains("Permission is hereby granted", StringComparison.OrdinalIgnoreCase));
            for (int i = 0; i < tokens.Count; i++)
            {
                if (!tokens[i].IsComment) continue;
                if (hasLegalHeader && i < headerEnd) continue;
                errors.Add($"{rel}:{tokens[i].Line}: disallowed source comment");
            }
        }
        if (errors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
    }

    private static void AuditReflectionBoundary(IEnumerable<(string RelPath, string Content)> files)
    {
        var errors = new List<string>();
        foreach (var (rel, content) in files)
        {
            if (ReflectionAllowlist.Contains(rel)) continue;
            var tokens = Lex(content);
            string codeOnly = string.Join(" ", tokens.Where(t => !t.IsComment && !t.IsString).Select(t => t.Text));
            if (Regex.IsMatch(codeOnly, @"\bSystem\s*\.\s*Reflection\b") || Regex.IsMatch(codeOnly, @"\bBindingFlags\b"))
                errors.Add($"{rel}: reflection API outside FrooxInternalBridge.cs");
            foreach (Match m in ReflectionMemberCall.Matches(content))
            {
                int line = content.AsSpan(0, m.Index).Count('\n') + 1;
                string methodName = m.Groups[1].Value;
                if (methodName == "GetProperty")
                {
                    string prefix = content[Math.Max(0, m.Index - 80)..m.Index];
                    if (!prefix.Contains("GetType(", StringComparison.Ordinal) && !prefix.Contains("typeof(", StringComparison.Ordinal))
                        continue;
                }
                errors.Add($"{rel}:{line}: reflection lookup .{methodName}(...) outside FrooxInternalBridge.cs");
            }
        }
        if (errors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
    }

    private static void AuditCatchHygiene(IEnumerable<(string RelPath, string Content)> files)
    {
        var errors = new List<string>();
        foreach (var (rel, content) in files)
        {
            var tokens = Lex(content).Where(t => !t.IsComment).ToList();
            int emptyCount = 0;
            int bareNoThrowCount = 0;
            int unfilteredExCount = 0;

            for (int i = 0; i < tokens.Count; i++)
            {
                if (tokens[i].Text != "catch") continue;
                int j = i + 1;
                bool isBare = true;
                bool hasWhen = false;
                var headerTokens = new List<string>();
                if (j < tokens.Count && tokens[j].Text == "(")
                {
                    isBare = false;
                    int parenDepth = 1;
                    j++;
                    while (j < tokens.Count && parenDepth > 0)
                    {
                        if (tokens[j].Text == "(") parenDepth++;
                        else if (tokens[j].Text == ")") parenDepth--;
                        if (parenDepth > 0) headerTokens.Add(tokens[j].Text);
                        j++;
                    }
                    if (j < tokens.Count && tokens[j].Text == "when")
                    {
                        hasWhen = true;
                        while (j < tokens.Count && tokens[j].Text != "{") j++;
                    }
                }
                if (j >= tokens.Count || tokens[j].Text != "{") continue;
                int braceDepth = 1;
                int bodyStart = j + 1;
                int k = bodyStart;
                while (k < tokens.Count && braceDepth > 0)
                {
                    if (tokens[k].Text == "{") braceDepth++;
                    else if (tokens[k].Text == "}") braceDepth--;
                    k++;
                }
                int bodyEnd = k - 1;
                bool isEmpty = bodyEnd <= bodyStart;
                if (isEmpty) emptyCount++;
                if (isBare)
                {
                    bool hasBareThrow = false;
                    for (int t = bodyStart; t + 1 < bodyEnd; t++)
                        if (tokens[t].Text == "throw" && tokens[t + 1].Text == ";") { hasBareThrow = true; break; }
                    if (!hasBareThrow) bareNoThrowCount++;
                }
                if (!isBare && !hasWhen)
                {
                    bool isUnfilteredException =
                        (headerTokens.Count is 1 or 2 && headerTokens[0] == "Exception") ||
                        (headerTokens.Count is 3 or 4 && headerTokens[0] == "System" && headerTokens[1] == "." && headerTokens[2] == "Exception");
                    if (isUnfilteredException) unfilteredExCount++;
                }
            }

            int allowedEmpty = EmptyCatchRatchet.GetValueOrDefault(rel, 0);
            if (emptyCount > allowedEmpty)
                errors.Add($"{rel}: empty catch count {emptyCount} exceeds ratchet {allowedEmpty}");
            int allowedBare = BareNoThrowCatchRatchet.GetValueOrDefault(rel, 0);
            if (bareNoThrowCount > allowedBare)
                errors.Add($"{rel}: bare catch without throw; count {bareNoThrowCount} exceeds ratchet {allowedBare}");
            int allowedUnfiltered = UnfilteredExceptionCatchRatchet.GetValueOrDefault(rel, 0);
            if (unfilteredExCount > allowedUnfiltered)
                errors.Add($"{rel}: unfiltered catch (Exception) count {unfilteredExCount} exceeds ratchet {allowedUnfiltered}");
        }
        if (errors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
    }

    private static void AuditTypeTextComponentMatching(IEnumerable<(string RelPath, string Content)> files)
    {
        var errors = new List<string>();
        foreach (var (rel, content) in files)
        {
            if (!rel.StartsWith("UnityPackageImporter/Models/", StringComparison.Ordinal) &&
                !rel.StartsWith("UnityPackageImporter/Frameworks/", StringComparison.Ordinal))
                continue;
            int matches = TypeTextComponentPattern.Matches(content).Count;
            int allowed = TypeTextMatchRatchet.GetValueOrDefault(rel, 0);
            if (matches > allowed)
                errors.Add($"{rel}: type-text component matching count {matches} exceeds ratchet {allowed}");
        }
        if (errors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
    }

    private static void AuditTestRegistration(string programSource, IEnumerable<(string RelPath, string Content)> testFiles)
    {
        var errors = new List<string>();
        foreach (var (rel, content) in testFiles)
        {
            if (EngineOnlyTestFiles.Contains(rel) || !rel.EndsWith("Tests.cs", StringComparison.Ordinal)) continue;
            if (!Regex.IsMatch(content, @"\bvoid\s+Register\s*\(")) continue;
            string className = Path.GetFileNameWithoutExtension(rel);
            if (!Regex.IsMatch(programSource, @"\b" + Regex.Escape(className) + @"\s*\.\s*Register\s*\("))
                errors.Add($"{rel}: Register method is not invoked in Tests/Program.cs");
        }
        if (errors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
    }

    private static void AuditNoPlannerClamping(IEnumerable<(string RelPath, string Content)> files)
    {
        var errors = new List<string>();
        foreach (var (rel, content) in files)
        {
            if (!rel.StartsWith("UnityPackageImporter/Models/", StringComparison.Ordinal) ||
                !rel.EndsWith("Planner.cs", StringComparison.Ordinal))
                continue;
            int matches = PlannerClampPattern.Matches(content).Count;
            int allowed = PlannerClampRatchet.GetValueOrDefault(rel, 0);
            if (matches > allowed)
                errors.Add($"{rel}: Math.Clamp/Math.Max count {matches} exceeds ratchet {allowed}");
        }
        if (errors.Count > 0) throw new InvalidDataException(string.Join(Environment.NewLine, errors));
    }

    private static void ExpectRejected(Action action, string expectedSubstring)
    {
        try { action(); }
        catch (InvalidDataException error)
        {
            if (!error.Message.Contains(expectedSubstring, StringComparison.Ordinal))
                throw new Exception($"Expected '{expectedSubstring}' in: {error.Message}");
            return;
        }
        throw new Exception($"Expected InvalidDataException containing '{expectedSubstring}'.");
    }

    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        test("Repo hygiene forbids C# source comments except legal headers", () =>
            AuditNoComments(EnumerateCSharpFiles(FindRepositoryRoot(), "UnityPackageImporter", "Tests", "Tools")));

        test("Repo hygiene forbids engine reflection outside FrooxInternalBridge", () =>
            AuditReflectionBoundary(EnumerateCSharpFiles(FindRepositoryRoot(), "UnityPackageImporter")));

        test("Repo hygiene enforces catch clause ratchets", () =>
            AuditCatchHygiene(EnumerateCSharpFiles(FindRepositoryRoot(), "UnityPackageImporter", "Tests", "Tools")));

        test("Repo hygiene forbids new type-text Unity component matching", () =>
            AuditTypeTextComponentMatching(EnumerateCSharpFiles(FindRepositoryRoot(), "UnityPackageImporter")));

        test("Repo hygiene ensures every Tests/*Tests.cs Register method is invoked in Program.cs", () =>
        {
            string root = FindRepositoryRoot();
            string programSource = File.ReadAllText(Path.Combine(root, "Tests", "Program.cs"));
            AuditTestRegistration(programSource, EnumerateCSharpFiles(root, "Tests"));
        });

        test("Repo hygiene enforces planner Math.Clamp/Math.Max ratchet", () =>
            AuditNoPlannerClamping(EnumerateCSharpFiles(FindRepositoryRoot(), "UnityPackageImporter")));

        test("SourceNumberReader validates non-negative, positive, bounded-int, and binary flag fields", () =>
        {
            var stream = new YamlStream();
            stream.Load(new StringReader("a: 0\nb: -0.1\nc: NaN\nd: 0.001\ne: 1\nf: 2\ng: 0\nh: true\ni: 2\nj: 5\n"));
            var map = (YamlMappingNode)stream.Documents[0].RootNode;
            var reader = new SourceNumberReader();
            check(reader.NonNegativeFloat(map, 1f, "a") == 0f, "0 must be valid non-negative float");
            check(reader.PositiveFloat(map, 1f, "d") == 0.001f, "0.001 must be valid positive float");
            check(reader.BinaryFlag(map, false, "e") && !reader.BinaryFlag(map, true, "g"), "0 and 1 must be valid binary flags");
            check(reader.IntInRange(map, 0, 0, 2, "f") == 2, "2 must be valid in 0..2");
            reader.NonNegativeFloat(map, 1f, "b");
            reader.NonNegativeFloat(map, 1f, "c");
            reader.PositiveFloat(map, 1f, "a");
            reader.BinaryFlag(map, true, "f");
            reader.BinaryFlag(map, true, "h");
            reader.IntInRange(map, 0, 0, 2, "j");
            check(reader.Malformed.SequenceEqual(new[] { "b", "c", "a", "f", "h", "j" }), string.Join(",", reader.Malformed));
        });

        test("Repo hygiene lints reject synthetic violations and accept compliant code", () =>
        {
            ExpectRejected(() => AuditNoComments(new[] { ("Sample.cs", "class C { /* bad */ }") }), "disallowed source comment");
            ExpectRejected(() => AuditNoComments(new[] { ("Sample.cs", "class C { // bad\n}") }), "disallowed source comment");
            AuditNoComments(new[] { ("Sample.cs", "class C { string s = \"// not a comment\"; string r = \"\"\"\n/* also string */\n\"\"\"; }") });
            AuditNoComments(new[] { ("UnityPackageImporter/XXHash.cs", "// Copyright 2020 Example MIT\nnamespace N {}") });

            ExpectRejected(() => AuditReflectionBoundary(new[] { ("UnityPackageImporter/Bad.cs", "using System.Reflection;\nclass Bad {}") }), "FrooxInternalBridge.cs");
            ExpectRejected(() => AuditReflectionBoundary(new[] { ("UnityPackageImporter/Bad.cs", "class Bad { void M() { typeof(int).GetMethod(\"X\"); } }") }), ".GetMethod(...)");
            AuditReflectionBoundary(new[] { ("UnityPackageImporter/Good.cs", "class Good { int M(System.Text.Json.JsonElement e) => e.GetProperty(\"a\").GetInt32(); }") });

            ExpectRejected(() => AuditCatchHygiene(new[] { ("UnityPackageImporter/Bad.cs", "class B { void M() { try {} catch (IOException) {} } }") }), "empty catch");
            ExpectRejected(() => AuditCatchHygiene(new[] { ("UnityPackageImporter/Bad.cs", "class B { void M() { try {} catch { Log(); } } }") }), "bare catch");
            ExpectRejected(() => AuditCatchHygiene(new[] { ("UnityPackageImporter/Bad.cs", "class B { void M() { try {} catch (Exception ex) { Log(ex); } } }") }), "unfiltered catch (Exception)");
            AuditCatchHygiene(new[] { ("UnityPackageImporter/Good.cs", "class G { void M() { try {} catch (Exception ex) when (ex is IOException) { Log(ex); } try {} catch { Rollback(); throw; } } }") });

            ExpectRejected(() => AuditTypeTextComponentMatching(new[] { ("UnityPackageImporter/Models/NewScanner.cs", "class S { bool F(string s) => s.Contains(\"asm: VRCFury\"); }") }), "type-text component matching");
            ExpectRejected(() => AuditTestRegistration("class P {}", new[] { ("Tests/OrphanTests.cs", "internal static class OrphanTests { internal static void Register(Action<string, Action> t) {} }") }), "not invoked in Tests/Program.cs");
            ExpectRejected(() => AuditNoPlannerClamping(new[] { ("UnityPackageImporter/Models/NewPlanner.cs", "class P { float F(float x) => Math.Clamp(x, 0f, 1f); }") }), "exceeds ratchet");
        });
    }
}
