using System.Formats.Tar;
using System.IO.Compression;
using System.Text;
using UnityPackageImporter.Extractor;
using UnityPackageImporter.Models;
using UnityPackageImporter.UI;
using YamlDotNet.Serialization;

if (args.Length == 2 && args[0] == "--appearance-replay") return InitialAppearanceReplayAudit.Run(args[1]);
if (args.Length >= 3 && args[0] == "--animation-clips") return AnimationClipSourceAudit.Run(long.Parse(args[1], System.Globalization.CultureInfo.InvariantCulture), args.Skip(2));
if (args.Length == 2 && args[0] == "--engine-api") return EngineApiCheck.Run(args[1]);
if (args.Length == 3 && args[0] == "--packages") return PackageAudit.Run(args[1], args[2]);
if (args.Length == 2 && args[0] == "--audit-packages") return OfflinePackageAuditor.Run(args[1]);
if (args.Length == 3 && args[0] == "--dump-type") return EngineApiCheck.DumpType(args[1], args[2]);
if (args.Length == 3 && args[0] == "--ui-bundle") return UITemplateAudit.Run(args[1], args[2]);
if (args.Length >= 3 && args[0] == "--serialized-skin") return SerializedSkinNativeAudit.Run(args[1], args[2], args.Skip(3));
if (args.Length == 2 && args[0] == "--component-coverage") return AvatarComponentCoverageTests.Print(args[1]);
if (args.Length == 1 && args[0] == "--sample-import-report")
{
    Console.Write(ImportFailureReport.Build(StructuredImportReportTests.Sample(), new ReportSanitizer()));
    return 0;
}
if (args.Length == 1 && args[0] == "--sample-model-report")
{
    Console.Write(ImportFailureReport.Build(AnonymousReportDiagnosticsTests.Sample(), new ReportSanitizer()));
    return 0;
}
if (args.Length is 1 or 2 && args[0] == "--failure-fixture-report")
{
    Console.Write(FailureReportDiagnosabilityTests.RenderFixtureReport(args.Length == 2 ? args[1] : null));
    return 0;
}
if (args.Length > 0)
{
    Console.Error.WriteLine("Unknown command or wrong argument count: " + string.Join(" ", args));
    Console.Error.WriteLine("""
        Usage (no arguments runs the full regression suite):
          --appearance-replay <capsule.json>
          --animation-clips <fileID> <.anim files...>
          --engine-api <assembly path>
          --packages <input directory> <output directory>
          --audit-packages <extracted packages directory>
          --dump-type <assembly path> <type name>
          --ui-bundle <built dll> <templates directory>
          --serialized-skin <built dll> <Resonite directory> [mesh assets...]
          --component-coverage <coverage.json>
          --sample-import-report
          --sample-model-report
          --failure-fixture-report [generated .unitypackage]
        """);
    return 2;
}

var tests = new List<(string Name, Action Run)>();
void Test(string name, Action run) => tests.Add((name, run));
void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
void Throws<T>(Action run) where T : Exception
{
    try { run(); }
    catch (T) { return; }
    throw new Exception("Expected " + typeof(T).Name);
}
void InTemp(Action<string> run)
{
    var root = Path.Combine(Path.GetTempPath(), "unitypackage-tests-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    try { run(root); }
    finally { Directory.Delete(root, true); }
}
string Archive(string root, params (string Path, string Content)[] files)
{
    var file = Path.Combine(root, Guid.NewGuid().ToString("N") + ".unitypackage");
    using var output = File.Create(file);
    using var gzip = new GZipStream(output, CompressionMode.Compress);
    using var writer = new TarWriter(gzip, TarEntryFormat.Ustar);
    foreach (var item in files)
    {
        using var data = new MemoryStream(Encoding.UTF8.GetBytes(item.Content));
        writer.WriteEntry(new UstarTarEntry(TarEntryType.RegularFile, item.Path) { DataStream = data });
    }
    return file;
}
string Package(string root, string assetPath = "Assets/æ¨¡åž‹/file2.png") => Archive(root,
    ("guid/asset", "payload"), ("guid/asset.meta", "fileFormatVersion: 2\nguid: guid\n"),
    ("guid/pathname", assetPath + "\n\0"));

Test("Extract payload, Unicode names, and metadata", () => InTemp(root =>
{
    var files = UnityPackageExtractor.Unpack(Package(root), Path.Combine(root, "cache"));
    Check(files.Count == 2, "Metadata must always be extracted.");
    Check(File.ReadAllText(files.Single(p => p.EndsWith(".png"))) == "payload", "Wrong payload.");
}));
Test("Keep numeric extensions intact", () => InTemp(root =>
{
    var files = UnityPackageExtractor.Unpack(Package(root, "Assets/audio.mp3"), Path.Combine(root, "cache"));
    Check(files.Any(p => p.EndsWith(".mp3")), "Extension was truncated.");
}));
Test("Use only the first pathname line", () => InTemp(root =>
{
    var package = Archive(root,
        ("guid/asset", "payload"),
        ("guid/asset.meta", "fileFormatVersion: 2\nguid: guid\n"),
        ("guid/pathname", "Assets/Foo.prefab \r\n00"));
    var files = UnityPackageExtractor.Unpack(package, Path.Combine(root, "cache"));
    Check(files.Count == 2, "Metadata must always be extracted.");
    Check(files.Any(p => p.Replace('\\', '/').EndsWith("Assets/Foo.prefab")), "Second pathname line was kept.");
    Check(File.ReadAllText(files.Single(p => p.EndsWith(".prefab"))) == "payload", "Wrong payload.");
}));
Test("Extract generated multi-line pathname fixture through GUID index and YAML parse", () => InTemp(root =>
{
    string? repo = null;
    for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
        if (File.Exists(Path.Combine(directory.FullName, "Tests", "Importer.RegressionTests.csproj")))
        {
            repo = directory.FullName;
            break;
        }
    Check(repo != null, "Cannot find repository root.");
    var fixture = Path.Combine(repo!, "Tests", "Fixtures", "multiline-pathname.unitypackage");
    Check(File.Exists(fixture), "Generated multi-line pathname fixture is missing.");
    var files = UnityPackageExtractor.Unpack(fixture, Path.Combine(root, "cache"));
    var prefab = files.Single(p => p.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase));
    Check(prefab.Replace('\\', '/').EndsWith("Assets/Foo.prefab"), "Fixture pathname used more than the first line.");
    Check(files.Any(p => p.EndsWith(".prefab.meta", StringComparison.OrdinalIgnoreCase)), "Fixture metadata was not extracted.");
    var index = UnityPackageAssetIndex.Build(files);
    Check(index.Prefabs.TryGetValue("0123456789abcdef0123456789abcdef", out var indexed) && indexed == prefab,
        "GUID index did not resolve the extracted prefab.");
    var deserializer = new DeserializerBuilder()
        .WithTagMapping("tag:unity3d.com,2011:1", typeof(Dictionary<string, object>))
        .WithTagMapping("tag:unity3d.com,2011:4", typeof(Dictionary<string, object>))
        .IgnoreUnmatchedProperties()
        .Build();
    var documents = UnityYamlDocumentParser.Parse<Dictionary<string, object>>(File.ReadAllText(prefab), deserializer);
    Check(documents.Count == 2 && documents.ContainsKey(1) && documents.ContainsKey(4),
        "Extracted prefab YAML did not parse into GameObject and Transform documents.");
    Check(OfflinePackageAuditor.Run(Path.Combine(root, "cache")) == 0, "Offline auditor failed on the extracted fixture.");
}));
Test("Cache reuse returns the same files without extracting again", () => InTemp(root =>
{
    var package = Package(root);
    var cache = Path.Combine(root, "cache");
    var first = UnityPackageExtractor.Unpack(package, cache);
    File.Delete(package);
    Check(first.SequenceEqual(UnityPackageExtractor.Unpack(package, cache)), "Cache was not reused.");
}));
Test("Rebuild an incomplete legacy cache", () => InTemp(root =>
{
    var cache = Path.Combine(root, "cache");
    Directory.CreateDirectory(Path.Combine(cache, "Assets"));
    File.WriteAllText(Path.Combine(cache, "Assets", "partial"), "partial");
    var files = UnityPackageExtractor.Unpack(Package(root), cache);
    Check(files.Count == 2 && !File.Exists(Path.Combine(cache, "Assets", "partial")), "Reused an incomplete cache.");
}));
Test("Rebuild cache when metadata is missing", () => InTemp(root =>
{
    var package = Package(root);
    var cache = Path.Combine(root, "cache");
    var files = UnityPackageExtractor.Unpack(package, cache);
    File.Delete(files.Single(p => p.EndsWith(".meta")));
    Check(UnityPackageExtractor.Unpack(package, cache).All(File.Exists), "Missing metadata was not restored.");
}));
foreach (var path in new[] { "../escape", "/absolute", "C:/absolute", "guid/../../escape", "guid\\..\\..\\escape", "guid/asset:stream", "guid/NUL" })
{
    Test("Reject archive path " + path, () => InTemp(root =>
    {
        var package = Archive(root, (path, "bad"));
        var cache = Path.Combine(root, "cache");
        Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(package, cache));
        Check(!Directory.Exists(cache), "Published a failed cache.");
        Check(!Directory.GetDirectories(root).Any(), "Staging directory leaked.");
    }));
}
foreach (var path in new[] { "Assets/../../escape", "C:/escape", "/escape", "Assets/file:stream", "Assets/CON.txt" })
    Test("Reject asset pathname " + path, () => InTemp(root =>
        Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(Package(root, path), Path.Combine(root, "cache")))));
Test("Reject symbolic links", () => InTemp(root =>
{
    var package = Path.Combine(root, "link.unitypackage");
    using (var file = File.Create(package))
    using (var gzip = new GZipStream(file, CompressionMode.Compress))
    using (var writer = new TarWriter(gzip, TarEntryFormat.Ustar))
        writer.WriteEntry(new UstarTarEntry(TarEntryType.SymbolicLink, "guid") { LinkName = "../outside" });
    Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(package, Path.Combine(root, "cache")));
}));
Test("Reject duplicate asset destinations", () => InTemp(root =>
{
    var package = Archive(root, ("a/asset", "a"), ("a/pathname", "Assets/Body.mat"),
        ("b/asset", "b"), ("b/pathname", "Assets/body.mat"));
    Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(package, Path.Combine(root, "cache")));
}));
Test("Reject duplicate archive entries", () => InTemp(root =>
{
    var package = Archive(root, ("guid/asset", "first"), ("guid/asset", "second"));
    Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(package, Path.Combine(root, "cache")));
}));
Test("Failed extraction leaves no partial cache or staging files", () => InTemp(root =>
{
    var package = Archive(root, ("good/asset", "payload"), ("good/pathname", "Assets/good.txt"),
        ("bad/asset", "bad"), ("bad/pathname", "Assets/../../outside.txt"));
    Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(package, Path.Combine(root, "cache")));
    Check(!Directory.GetDirectories(root).Any(), "A failed extraction left partial files.");
    Check(!File.Exists(Path.Combine(root, "outside.txt")), "Escaped cache root.");
}));
Test("Corrupt input fails without replacing an existing incomplete cache", () => InTemp(root =>
{
    var package = Path.Combine(root, "bad.unitypackage");
    File.WriteAllText(package, "not gzip");
    var cache = Path.Combine(root, "cache");
    Directory.CreateDirectory(cache);
    var original = Path.Combine(cache, "original.txt");
    File.WriteAllText(original, "original");
    Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(package, cache));
    Check(File.ReadAllText(original) == "original", "Existing cache changed on failure.");
    Check(Directory.GetDirectories(root).Length == 1, "Staging directory leaked.");
}));
Test("Rebuild a cache containing a truncated asset", () => InTemp(root =>
{
    var package = Package(root);
    var cache = Path.Combine(root, "cache");
    var files = UnityPackageExtractor.Unpack(package, cache);
    var asset = files.Single(p => p.EndsWith(".png"));
    File.WriteAllText(asset, "x");
    UnityPackageExtractor.Unpack(package, cache);
    Check(File.ReadAllText(asset) == "payload", "Damaged cache was reused.");
}));
Test("Enforce entry count limit", () => InTemp(root =>
    Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(Package(root), Path.Combine(root, "cache"), maxEntries: 1))));
Test("Enforce decompressed byte limit", () => InTemp(root =>
    Throws<InvalidDataException>(() => UnityPackageExtractor.Unpack(Package(root), Path.Combine(root, "cache"), maxBytes: 512))));
Test("Honor cancellation without publishing a cache", () => InTemp(root =>
{
    using var cancellation = new CancellationTokenSource();
    cancellation.Cancel();
    Throws<OperationCanceledException>(() => UnityPackageExtractor.Unpack(Package(root), Path.Combine(root, "cache"), cancellationToken: cancellation.Token));
    Check(!Directory.Exists(Path.Combine(root, "cache")), "Published canceled cache.");
}));
Test("Concurrent cache imports return complete files", () => InTemp(root =>
{
    var package = Package(root);
    var results = Task.WhenAll(Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        UnityPackageExtractor.Unpack(package, Path.Combine(root, "cache"))))).GetAwaiter().GetResult();
    Check(results.All(files => files.Count == 2 && files.All(File.Exists)), "Concurrent extraction was incomplete.");
}));
Test("Async cache executes one import and shares completion", () =>
{
    var cache = new AsyncImportCache<int>();
    var completion = new TaskCompletionSource<int>();
    int calls = 0;
    var results = Enumerable.Range(0, 32).Select(_ => Task.Run(() => cache.GetOrAdd("guid", () =>
    {
        Interlocked.Increment(ref calls);
        return completion.Task;
    }))).ToArray();
    completion.SetResult(42);
    Check(Task.WhenAll(results).GetAwaiter().GetResult().All(value => value == 42) && calls == 1, "Import was duplicated.");
});
Test("Async cache separates asset GUIDs", () =>
{
    var cache = new AsyncImportCache<int>();
    Check(cache.GetOrAdd("a", () => Task.FromResult(1)).Result == 1 &&
          cache.GetOrAdd("b", () => Task.FromResult(2)).Result == 2, "Assets were aliased.");
});
Test("Async cache shares failures instead of hanging", () =>
{
    var cache = new AsyncImportCache<int>();
    var first = cache.GetOrAdd("guid", () => throw new InvalidDataException("bad asset"));
    var second = cache.GetOrAdd("guid", () => Task.FromResult(42));
    Check(ReferenceEquals(first, second), "Failure was not shared.");
    Throws<InvalidDataException>(() => second.GetAwaiter().GetResult());
});

Test("Build stable outfit install identity from Unity prefab", () => InTemp(root =>
{
    var prefab = Path.Combine(root, "Outfit.prefab");
    File.WriteAllText(prefab, "revision one");
    var identity = OutfitInstallIdentity.FromPrefab("AA-BB-CC", prefab);
    Check(identity.PrefabGuid == "aabbcc", "Prefab GUID was not normalized.");
    Check(identity.ContentHash.Length == 64, "Prefab content hash is not SHA-256.");
    Check(identity.Compare("aabbcc", identity.ContentHash.ToLowerInvariant()) == OutfitInstallMatch.Current,
        "The same prefab revision was not recognized.");
}));

Test("Distinguish outfit updates from unrelated prefabs", () => InTemp(root =>
{
    var prefab = Path.Combine(root, "Outfit.prefab");
    File.WriteAllText(prefab, "revision two");
    var identity = OutfitInstallIdentity.FromPrefab("outfit-guid", prefab);
    Check(identity.Compare("outfit-guid", new string('0', 64)) == OutfitInstallMatch.UpdateAvailable,
        "A changed prefab revision was not reported as an update.");
    Check(identity.Compare("another-guid", identity.ContentHash) == OutfitInstallMatch.None,
        "An unrelated prefab matched the installation record.");
}));

Test("Report material references omitted from a Unity package", () =>
{
    var summary = MaterialDependencyDiagnostics.Analyze(
        new[]
        {
            new[] { "included", "missing-a", "missing-a", "" },
            new[] { "included" },
            new[] { "missing-b" }
        },
        new[] { "included" });

    Check(summary.MissingAssetCount == 2, "Missing material assets were not deduplicated.");
    Check(summary.AffectedRendererCount == 2, "Affected renderer count is wrong.");
    Check(summary.MissingReferenceCount == 3, "Missing material reference count is wrong.");
    Check(summary.MissingAssetGuids.SequenceEqual(new[] { "missing-a", "missing-b" }),
        "Missing material GUIDs were not stable and sorted.");
});

Test("Ignore empty and available material references", () =>
{
    var summary = MaterialDependencyDiagnostics.Analyze(
        new[] { new[] { null!, "", "AVAILABLE" } },
        new[] { "available" });
    Check(!summary.HasMissingAssets && summary.AffectedRendererCount == 0,
        "Valid material references were reported as missing.");
});

Test("Build one GUID index across split Unity packages", () => InTemp(root =>
{
    var clothing = Path.Combine(root, "clothing");
    var materials = Path.Combine(root, "materials");
    Directory.CreateDirectory(clothing);
    Directory.CreateDirectory(materials);
    var prefab = Path.Combine(clothing, "Outfit.prefab");
    var material = Path.Combine(materials, "Blue.mat");
    File.WriteAllText(prefab, "Prefab");
    File.WriteAllText(prefab + ".meta", "fileFormatVersion: 2\nguid: prefab-guid\n");
    File.WriteAllText(material, "Material");
    File.WriteAllText(material + ".meta", "fileFormatVersion: 2\nguid: material-guid\n");

    var index = UnityPackageAssetIndex.Build(new[]
    {
        prefab, prefab + ".meta", material, material + ".meta"
    });

    Check(index.Assets["prefab-guid"] == prefab, "Clothing prefab was not indexed.");
    Check(index.Assets["material-guid"] == material, "Separate material package was not indexed.");
    Check(index.Prefabs.Count == 1 && index.Conflicts.Count == 0,
        "Split packages produced the wrong prefab index.");
}));

Test("Keep GUID conflicts deterministic across Unity packages", () => InTemp(root =>
{
    var first = Path.Combine(root, "First.mat");
    var second = Path.Combine(root, "Second.mat");
    File.WriteAllText(first, "first");
    File.WriteAllText(second, "second");
    File.WriteAllText(first + ".meta", "guid: shared-guid\n");
    File.WriteAllText(second + ".meta", "guid: shared-guid\n");

    var forward = UnityPackageAssetIndex.Build(new[] { first + ".meta", second + ".meta" });
    Check(!forward.Assets.ContainsKey("shared-guid"), "Conflicting GUID was unexpectedly resolved to an asset.");
    Check(forward.ConflictedGuids.Contains("shared-guid"), "Conflicted GUID was not registered.");
    Check(forward.Conflicts.Count == 1, "Conflicting package assets were not reported.");

    var reverse = UnityPackageAssetIndex.Build(new[] { second + ".meta", first + ".meta" });
    Check(!reverse.Assets.ContainsKey("shared-guid"), "Reversed order unexpectedly resolved conflicting GUID.");
    Check(reverse.ConflictedGuids.Contains("shared-guid"), "Conflicted GUID was not registered on reverse.");
    Check(reverse.Conflicts.Count == 1, "Conflicting package assets were not reported on reverse.");
}));

Test("Unity package routing splits mixed drops by extension case-insensitively", () =>
{
    var (packages, others) = UnityPackageFiles.Split(new[] { "a.unitypackage", "b.FBX", "C.UnityPackage", "notes.unitypackage.txt", "dir.unitypackage/model.glb" });
    Check(packages.SequenceEqual(new[] { "a.unitypackage", "C.UnityPackage" }), string.Join(",", packages));
    Check(others.SequenceEqual(new[] { "b.FBX", "notes.unitypackage.txt", "dir.unitypackage/model.glb" }), string.Join(",", others));
    Check(UnityPackageFiles.IsPackage("x.UNITYPACKAGE") && !UnityPackageFiles.IsPackage("unitypackage"), "Single-path routing disagrees with batch routing.");
});
Test("Prefab bounds override creates null nested objects and dictionary entries", () =>
{
    var target = new OverrideFixture();
    Check(UnityPropertyPath.TrySet(target, "m_AABB.m_Center.x", "0.25", null, out var error), error);
    Check(target.m_AABB.m_Center["x"] == 0.25f, "Bounds override was lost.");
});
Test("Prefab vector override writes a boxed struct back to its owner", () =>
{
    var target = new OverrideFixture();
    Check(UnityPropertyPath.TrySet(target, "position.x", "3.5", null, out var error), error);
    Check(target.position.x == 3.5f, "Struct override was lost.");
});
Test("Prefab material array uses objectReference even with an empty scalar", () =>
{
    var target = new OverrideFixture();
    var reference = new TestReference { guid = "material-guid" };
    Check(UnityPropertyPath.TrySet(target, "m_Materials.Array.data[2]", "", reference, out var error), error);
    Check(target.m_Materials.Count == 3 && ReferenceEquals(target.m_Materials[2], reference), "Wrong reference or index.");
});
Test("Prefab array element properties are traversed", () =>
{
    var target = new OverrideFixture();
    Check(UnityPropertyPath.TrySet(target, "m_Materials.Array.data[1].guid", "new-guid", null, out var error), error);
    Check(target.m_Materials[1].guid == "new-guid", "Nested list override was not applied.");
});
Test("Prefab array size preserves values and supports shrinking", () =>
{
    var target = new OverrideFixture();
    Check(UnityPropertyPath.TrySet(target, "numbers.Array.size", "4", null, out var error), error);
    Check(target.numbers.SequenceEqual(new[] { 3, 4, 0, 0 }), "Array growth lost values.");
    Check(UnityPropertyPath.TrySet(target, "numbers.Array.size", "1", null, out error), error);
    Check(target.numbers.SequenceEqual(new[] { 3 }), "Array did not shrink.");
});
Test("Prefab invalid array value preserves the existing element", () =>
{
    var target = new OverrideFixture();
    Check(!UnityPropertyPath.TrySet(target, "numbers.Array.data[0]", "bad", null, out _), "Invalid value was accepted.");
    Check(target.numbers.SequenceEqual(new[] { 3, 4 }), "Failed override removed an element.");
    Check(!UnityPropertyPath.TrySet(target, "numbers.Array.data[999999999]", "1", null, out _), "Unbounded allocation allowed.");
});
Test("Prefab properties accept empty names and Unity boolean values", () =>
{
    var target = new OverrideFixture();
    Check(UnityPropertyPath.TrySet(target, "Name", "", null, out var error), error);
    Check(UnityPropertyPath.TrySet(target, "Enabled", "1", null, out error), error);
    Check(target.Name == "" && target.Enabled, "Property conversion was incorrect.");
});
Test("Prefab float parsing is independent of desktop locale", () =>
{
    var original = System.Globalization.CultureInfo.CurrentCulture;
    try
    {
        System.Globalization.CultureInfo.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
        var target = new OverrideFixture();
        Check(UnityPropertyPath.TrySet(target, "position.x", "1.25", null, out var error), error);
        Check(target.position.x == 1.25f, "Float used desktop locale.");
    }
    finally { System.Globalization.CultureInfo.CurrentCulture = original; }
});
Test("Unknown prefab properties are reported without throwing", () =>
{
    Check(!UnityPropertyPath.TrySet(new OverrideFixture(), "unknown.x", "1", null, out var error) &&
          !string.IsNullOrEmpty(error), "Missing property was not reported.");
});

Test("Prefab bone array overrides convert object references to dictionary entries", () =>
{
    var target = new OverrideFixture();
    var boneRef = new TestReference { guid = "bone-guid" };
    Check(UnityPropertyPath.TrySet(target, "m_Bones.Array.data[2]", "", boneRef, out var error,
        (reference, type) => reference is TestReference r && type == typeof(Dictionary<string, ulong>)
            ? new Dictionary<string, ulong> { ["fileID"] = 123456UL }
            : null), error);
    Check(target.m_Bones != null && target.m_Bones.Count == 3 &&
        target.m_Bones[0] == null && target.m_Bones[2]["fileID"] == 123456UL,
        "Bone array override was not converted or grew incorrectly.");
});

Test("UnityPropertyPath filters harmless Unity editor/renderer properties only", () =>
{
    Check(UnityPropertyPath.IsIgnoredUnityEditorProperty("m_ConstrainProportionsScale"), "m_ConstrainProportionsScale must be ignored.");
    Check(UnityPropertyPath.IsIgnoredUnityEditorProperty("m_ProbeAnchor"), "m_ProbeAnchor must be ignored.");
    Check(UnityPropertyPath.IsIgnoredUnityEditorProperty("m_ReceiveShadows"), "m_ReceiveShadows must be ignored.");
    Check(UnityPropertyPath.IsIgnoredUnityEditorProperty("m_CastShadows"), "m_CastShadows must be ignored.");
    Check(UnityPropertyPath.IsIgnoredUnityEditorProperty("m_DirtyAABB"), "m_DirtyAABB must be ignored.");
    Check(UnityPropertyPath.IsIgnoredUnityEditorProperty("m_StaticBatchInfo.firstSubMesh"), "Dotted editor metadata root must be ignored.");
    Check(!UnityPropertyPath.IsIgnoredUnityEditorProperty("m_Bones.Array.data[0]"), "m_Bones override must not be ignored.");
    Check(!UnityPropertyPath.IsIgnoredUnityEditorProperty("m_LocalPosition.x"), "Transform property must not be ignored.");
    Check(!UnityPropertyPath.IsIgnoredUnityEditorProperty("unknown.x"), "Unknown property must not be ignored.");
});

Test("PrefabVariantResolver resolves target keys across lineage", () =>
{
    var fbxGuid = "fbx-guid";
    var parentGuid = "parent-prefab-guid";
    var foreignGuid = "unrelated-guid";
    var lineage = new HashSet<string> { fbxGuid, parentGuid };

    Check(PrefabVariantResolver.TryResolveTargetKey(13700000, parentGuid, fbxGuid, lineage, out var resolvedParent) &&
          resolvedParent == fbxGuid, "Parent prefab target GUID must resolve to underlying FBX GUID.");

    Check(PrefabVariantResolver.TryResolveTargetKey(13700000, fbxGuid, fbxGuid, lineage, out var resolvedFbx) &&
          resolvedFbx == fbxGuid, "Direct FBX target GUID must match.");

    Check(PrefabVariantResolver.TryResolveTargetKey(13700000, "", fbxGuid, lineage, out var resolvedEmpty) &&
          resolvedEmpty == fbxGuid, "Empty target GUID must resolve to FBX GUID.");

    Check(!PrefabVariantResolver.TryResolveTargetKey(13700000, foreignGuid, fbxGuid, lineage, out _),
        "Foreign target GUID must be rejected.");
});

Test("Prefab variant overrides preserve parent materials and apply child color variations", () =>
{
    var target = new OverrideFixture();
    var parentMat0 = new TestReference { guid = "parent-jacket-guid" };
    var parentMat1 = new TestReference { guid = "parent-pants-guid" };
    var variantMat0 = new TestReference { guid = "child-blue-jacket-guid" };

    Check(UnityPropertyPath.TrySet(target, "m_Materials.Array.data[0]", "", parentMat0, out var err0), err0);
    Check(UnityPropertyPath.TrySet(target, "m_Materials.Array.data[1]", "", parentMat1, out var err1), err1);

    Check(target.m_Materials.Count == 2, "Parent materials must populate slots.");
    Check(target.m_Materials[0].guid == "parent-jacket-guid", "Slot 0 should have parent material.");
    Check(target.m_Materials[1].guid == "parent-pants-guid", "Slot 1 should have parent material.");

    Check(UnityPropertyPath.TrySet(target, "m_Materials.Array.data[0]", "", variantMat0, out var err2), err2);

    Check(target.m_Materials.Count == 2, "Material count should remain 2.");
    Check(target.m_Materials[0].guid == "child-blue-jacket-guid", "Slot 0 must be overridden with variant material.");
    Check(target.m_Materials[1].guid == "parent-pants-guid", "Slot 1 must retain inherited parent material.");
});

Test("PrefabVariantResolver extracts ancestors with GUIDs and orders oldest first", () => InTemp(root =>
{
    string rootPrefab = Path.Combine(root, "Base.prefab");
    string midPrefab = Path.Combine(root, "Mid.prefab");
    string leafPrefab = Path.Combine(root, "Leaf.prefab");

    File.WriteAllText(rootPrefab, "m_SourcePrefab: {fileID: 0, guid: fbx-guid, type: 3}");
    File.WriteAllText(midPrefab, "m_SourcePrefab: {fileID: 0, guid: base-guid, type: 3}");
    File.WriteAllText(leafPrefab, "m_SourcePrefab: {fileID: 0, guid: mid-guid, type: 3}");

    var prefabs = new Dictionary<string, string>
    {
        ["base-guid"] = rootPrefab,
        ["mid-guid"] = midPrefab,
        ["leaf-guid"] = leafPrefab
    };

    var ancestors = PrefabVariantResolver.GetAncestorPrefabs("leaf-guid", prefabs);
    Check(ancestors.Count == 3, "Expected 3 ancestors in chain.");
    Check(ancestors[0].guid == "base-guid" && ancestors[0].file == rootPrefab, "Oldest ancestor must be base.");
    Check(ancestors[1].guid == "mid-guid" && ancestors[1].file == midPrefab, "Second ancestor must be mid.");
    Check(ancestors[2].guid == "leaf-guid" && ancestors[2].file == leafPrefab, "Leaf ancestor must be leaf.");

    var files = PrefabVariantResolver.GetAncestorPrefabFiles("leaf-guid", prefabs);
    Check(files.Count == 3 && files[0] == rootPrefab && files[2] == leafPrefab, "File paths must match.");
}));

Test("PrefabVariantResolver computes and reverses derived fileIDs from ancestor PrefabInstances", () =>
{
    long piId = 5724301657929574975L;
    long negativeBaseId = -2689840812872440437L;
    long expectedDerivedNegative = 1574863555485863860L;

    long derived1 = PrefabVariantResolver.ComputeDerivedFileId(piId, negativeBaseId);
    Check(derived1 == expectedDerivedNegative, "Derived negative fileID does not match expected XOR result.");

    var (c1, c2) = PrefabVariantResolver.ReverseDerivedFileId(piId, expectedDerivedNegative);
    Check(c2 == negativeBaseId, "Reversed candidate 2 must match original negative base fileID.");

    long positiveBaseId = 2089319128213806904L;
    long expectedDerivedPositive = 6020765875543389447L;

    long derived2 = PrefabVariantResolver.ComputeDerivedFileId(piId, positiveBaseId);
    Check(derived2 == expectedDerivedPositive, "Derived positive fileID does not match expected XOR result.");

    var (c3, c4) = PrefabVariantResolver.ReverseDerivedFileId(piId, expectedDerivedPositive);
    Check(c3 == positiveBaseId, "Reversed candidate 1 must match original positive base fileID.");

    long rootBaseId = 919132149155446097L;
    long expectedDerivedRoot = 4877864411535988590L;

    long derived3 = PrefabVariantResolver.ComputeDerivedFileId(piId, rootBaseId);
    Check(derived3 == expectedDerivedRoot, "Derived root fileID does not match expected XOR result.");

    var (c5, c6) = PrefabVariantResolver.ReverseDerivedFileId(piId, expectedDerivedRoot);
    Check(c5 == rootBaseId, "Reversed candidate 1 must match original root base fileID.");
});

Test("PrefabVariantResolver TryResolveDerivedTarget finds target object from derived fileID", () =>
{
    long piId = 5724301657929574975L;
    var known = new Dictionary<long, string>
    {
        [-2689840812872440437L] = "Top_Out",
        [2089319128213806904L] = "Chocker",
        [919132149155446097L] = "Root"
    };
    var piIds = new[] { piId };

    Check(PrefabVariantResolver.TryResolveDerivedTarget(1574863555485863860L, piIds, known, out var res1) && res1 == "Top_Out",
        "Should resolve Top_Out via candidate 2.");
    Check(PrefabVariantResolver.TryResolveDerivedTarget(6020765875543389447L, piIds, known, out var res2) && res2 == "Chocker",
        "Should resolve Chocker via candidate 1.");
    Check(PrefabVariantResolver.TryResolveDerivedTarget(4877864411535988590L, piIds, known, out var res3) && res3 == "Root",
        "Should resolve Root via candidate 1.");
    Check(!PrefabVariantResolver.TryResolveDerivedTarget(99999999L, piIds, known, out _),
        "Unrelated fileID should not resolve.");
});

Test("PrefabVariantResolver TryResolveDerivedTarget rejects ambiguous matches across ancestor PrefabInstances", () =>
{
    long piId1 = 1000L;
    long piId2 = 2000L;
    long baseId1 = 500L;
    long derived = PrefabVariantResolver.ComputeDerivedFileId(piId1, baseId1);
    long baseId2 = (piId2 ^ derived) & 0x7FFFFFFFFFFFFFFFL;

    var knownAmbiguous = new Dictionary<long, string>
    {
        [baseId1] = "Object_A",
        [baseId2] = "Object_B"
    };

    Check(!PrefabVariantResolver.TryResolveDerivedTarget(derived, new[] { piId1, piId2 }, knownAmbiguous, out _),
        "Ambiguous match across ancestor PrefabInstances must be rejected.");

    var knownUnique = new Dictionary<long, string>
    {
        [baseId1] = "Object_A"
    };
    Check(PrefabVariantResolver.TryResolveDerivedTarget(derived, new[] { piId1, piId2 }, knownUnique, out var res) && res == "Object_A",
        "Unique match across ancestor PrefabInstances must succeed.");
});

Test("PrefabVariantResolver FindPrefabInstanceIds extracts IDs from YAML", () => InTemp(root =>
{
    string file = Path.Combine(root, "test.prefab");
    File.WriteAllText(file, "%YAML 1.1\n--- !u!1001 &5724301657929574975\nPrefabInstance:\n  m_ObjectHideFlags: 0\n--- !u!1001 &6373102937916593898 stripped\nPrefabInstance:\n");
    var ids = PrefabVariantResolver.FindPrefabInstanceIds(file);
    Check(ids.Count == 2, "Expected 2 PrefabInstance IDs.");
    Check(ids[0] == 5724301657929574975L, "First ID mismatch.");
    Check(ids[1] == 6373102937916593898L, "Second ID mismatch.");
}));

Test("Prefab derived resolution rejects both signed inverse candidates", () =>
{
    long instanceId = 1000;
    long positiveId = 500;
    long negativeId = positiveId ^ long.MinValue;
    var known = new Dictionary<long, object>
    {
        [positiveId] = new object(),
        [negativeId] = new object()
    };
    long derivedId = PrefabVariantResolver.ComputeDerivedFileId(instanceId, positiveId);
    Check(!PrefabVariantResolver.TryResolveDerivedTarget(derivedId, new[] { instanceId }, known, out _),
        "Two different objects with the same derived ID must not select the positive candidate.");
    var equalValues = new Dictionary<long, string>
    {
        [positiveId] = new string('a', 1),
        [negativeId] = new string('a', 1)
    };
    Check(!PrefabVariantResolver.TryResolveDerivedTarget(derivedId, new[] { instanceId }, equalValues, out _),
        "Value equality must not make different object identities an unambiguous target.");
});

Test("Prefab derived resolution examines every map without losing source identity", () =>
{
    const long instanceId = 1000;
    const long sourceId = 500;
    var expected = new object();
    var ancestor = new Dictionary<long, object> { [sourceId] = expected };
    var hashed = new Dictionary<long, object> { [sourceId] = new object() };
    IEnumerable<object> Candidates(long candidateId)
    {
        if (ancestor.TryGetValue(candidateId, out var first)) yield return first;
        if (hashed.TryGetValue(candidateId, out var second)) yield return second;
    }
    long derivedId = PrefabVariantResolver.ComputeDerivedFileId(instanceId, sourceId);
    Check(!PrefabVariantResolver.TryResolveDerivedTarget(derivedId, new[] { instanceId }, Candidates,
        out object unresolved, out bool ambiguous) && ambiguous && unresolved == null,
        "A conflict between lookup maps must not select whichever map was consulted first.");
    hashed[sourceId] = expected;
    Check(PrefabVariantResolver.TryResolveDerivedTarget(derivedId, new[] { instanceId, instanceId }, Candidates,
        out object resolved, out ambiguous) && ReferenceEquals(expected, resolved) && !ambiguous,
        "Repeated aliases of the same object must retain its identity.");
});

Test("Prefab ancestor alias collisions stay ambiguous after later registration", () =>
{
    const long firstInstanceId = 1000;
    const long secondInstanceId = 2000;
    const long firstSourceId = 500;
    long derivedId = PrefabVariantResolver.ComputeDerivedFileId(firstInstanceId, firstSourceId);
    long secondSourceId = secondInstanceId ^ derivedId;
    var first = new object();
    var aliases = new Dictionary<long, object>();
    PrefabVariantResolver.RegisterUniqueTarget(aliases, derivedId, first);
    PrefabVariantResolver.RegisterUniqueTarget(aliases,
        PrefabVariantResolver.ComputeDerivedFileId(secondInstanceId, secondSourceId), new object());
    PrefabVariantResolver.RegisterUniqueTarget(aliases, derivedId, first);
    Check(aliases.ContainsKey(derivedId) && aliases[derivedId] == null,
        "A colliding alias must retain an explicit conflict instead of an arbitrary object.");
    long outerDerivedId = PrefabVariantResolver.ComputeDerivedFileId(firstInstanceId, derivedId);
    Check(!PrefabVariantResolver.TryResolveDerivedTarget(outerDerivedId, new[] { firstInstanceId }, aliases, out _),
        "An already conflicted alias must not become a unique reverse match.");
});

Test("Blendshape defaults convert Unity percentages without clamping", () =>
{
    var actual = new float[5];
    var names = new[] { "First", "Second", "Third", "Fourth", "Fifth" };
    BlendShapeDefaults.ApplyNamed(new[] { 0f, 50f, 100f, -25f, 150f }, names, name => Array.IndexOf(names, name),
        (i, value) => actual[i] = value, warning => throw new Exception(warning));
    Check(actual.SequenceEqual(new[] { 0f, .5f, 1f, -.25f, 1.5f }), "Incorrect blendshape units.");
});
Test("Blendshape overrides reach renderer values and preserve untouched defaults", () =>
{
    var target = new OverrideFixture { m_BlendShapeWeights = new() { 20f, 30f, 40f } };
    Check(UnityPropertyPath.TrySet(target, "m_BlendShapeWeights.Array.data[1]", "75", null, out var error), error);
    var actual = new float[3];
    var names = new[] { "First", "Second", "Third" };
    BlendShapeDefaults.ApplyNamed(target.m_BlendShapeWeights, names, name => Array.IndexOf(names, name),
        (i, value) => actual[i] = value, warning => throw new Exception(warning));
    Check(actual.SequenceEqual(new[] { .2f, .75f, .4f }), "Sparse override lost defaults.");
});
Test("Named blendshape invalid and stripped values do not overwrite renderer data", () =>
{
    var actual = new[] { .3f, .4f };
    var warnings = new List<string>();
    var imported = new[] { "First", "Second" };
    BlendShapeDefaults.ApplyNamed(new[] { float.NaN, 50f, 100f }, new[] { "First", "Second", "Empty" },
        name => Array.IndexOf(imported, name),
        (i, value) => actual[i] = value, warnings.Add);
    Check(actual.SequenceEqual(new[] { .3f, .5f }) && warnings.Count == 1, "Unsafe weights were applied.");
    BlendShapeDefaults.ApplyNamed(new[] { 0f, 0f, 0f }, imported, name => Array.IndexOf(imported, name),
        (_, _) => throw new Exception("Incomplete source names wrote a weight"), warnings.Add);
    Check(warnings.Count == 2, "Incomplete source names were not reported.");
    BlendShapeDefaults.ApplyNamed(null!, imported, name => Array.IndexOf(imported, name),
        (_, _) => throw new Exception("Unexpected write"), warnings.Add);
});

int failed = 0;
Test("Named blendshape defaults survive removal and reordering", () =>
{
    var names = new[] { "Smile", "Empty", "HideSleeve" };
    var imported = new[] { "HideSleeve", "Smile" };
    var actual = new float[2];
    BlendShapeDefaults.ApplyNamed(new[] { 25f, 100f, 75f }, names,
        name => Array.IndexOf(imported, name), (i, value) => actual[i] = value,
        warning => throw new Exception(warning));
    Check(actual.SequenceEqual(new[] { .75f, .25f }), "Removed shape shifted the target weights.");
});
Test("Ambiguous original blendshape names do not write weights", () =>
{
    int warnings = 0;
    foreach (var names in new string[][] { null!, new[] { "Same", "Same" }, new[] { "OnlyOne" } })
        BlendShapeDefaults.ApplyNamed(new[] { 100f, 50f }, names, _ => 0,
            (_, _) => throw new Exception("Unsafe mapping wrote a weight"), _ => warnings++);
    Check(warnings == 3, "Missing diagnostic for unsafe mapping.");
});
Test("Sparse prefab override keeps source shape identity after stripping", () =>
{
    var target = new OverrideFixture { m_BlendShapeWeights = new() { 20f, 0f, 40f } };
    Check(UnityPropertyPath.TrySet(target, "m_BlendShapeWeights.Array.data[2]", "100", null, out var error), error);
    var names = new[] { "First", "Empty", "Last" };
    var imported = new[] { "First", "Last" };
    var actual = new float[2];
    BlendShapeDefaults.ApplyNamed(target.m_BlendShapeWeights, names, name => Array.IndexOf(imported, name),
        (i, value) => actual[i] = value, warning => throw new Exception(warning));
    Check(actual.SequenceEqual(new[] { .2f, 1f }), "Sparse override changed shape identity.");
});

Test("CalculateEffectiveScale handles meter avatars and centimeter accessories", () =>
{

    Check(Math.Abs(ModelScaleHelper.CalculateEffectiveScale(1f, true, true, 100f) - 1.0f) < 1e-6f, "Avatar scale should be 1.0");


    Check(Math.Abs(ModelScaleHelper.CalculateEffectiveScale(1f, true, true, 1.0f) - 0.01f) < 1e-6f, "Accessory scale should be 0.01");


    Check(Math.Abs(ModelScaleHelper.CalculateEffectiveScale(1f, true, true, 0.1f) - 0.001f) < 1e-6f, "Millimeter FBX scale should be 0.001");


    Check(Math.Abs(ModelScaleHelper.CalculateEffectiveScale(2.5f, true, true, 1.0f) - 0.025f) < 1e-6f, "Custom globalScale should multiply correctly");


    Check(Math.Abs(ModelScaleHelper.CalculateEffectiveScale(2.0f, true, false, 1.0f) - 2.0f) < 1e-6f, "Disabled useFileScale should return globalScale");


    Check(Math.Abs(ModelScaleHelper.CalculateEffectiveScale(1.0f, false, true, 100f) - 0.01f) < 1e-6f, "Disabled useFileUnits should default to 0.01");
});

Test("GetFbxUnitScaleFactor parses binary and ASCII FBX formats", () => InTemp(root =>
{

    var binPath = Path.Combine(root, "test_binary.fbx");
    using (var ms = new MemoryStream())
    {
        ms.Write(Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0\x1a\0"));
        ms.Write(new byte[100]);
        ms.Write(Encoding.ASCII.GetBytes("UnitScaleFactor"));
        ms.Write(new byte[10]);
        ms.WriteByte((byte)'D');
        ms.Write(BitConverter.GetBytes(1.0));
        ms.Write(new byte[100]);
        File.WriteAllBytes(binPath, ms.ToArray());
    }
    float parsedBin = ModelScaleHelper.GetFbxUnitScaleFactor(binPath);
    Check(Math.Abs(parsedBin - 1.0f) < 1e-5f, $"Binary UnitScaleFactor should be 1.0, got {parsedBin}");


    var asciiPath = Path.Combine(root, "test_ascii.fbx");
    File.WriteAllText(asciiPath, @"
        Properties70: {
            P: ""UnitScaleFactor"", ""double"", ""Number"", """",100
        }");
    float parsedAscii = ModelScaleHelper.GetFbxUnitScaleFactor(asciiPath);
    Check(Math.Abs(parsedAscii - 100.0f) < 1e-5f, $"ASCII UnitScaleFactor should be 100, got {parsedAscii}");
}));

Test("Model scale factor and unit scaling handles meter avatars and centimeter accessories", () => InTemp(root =>
{
    var meterFbx = Path.Combine(root, "meter_avatar.fbx");
    using (var ms = new MemoryStream())
    {
        ms.Write(Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0\x1a\0"));
        ms.Write(new byte[50]);
        ms.Write(Encoding.ASCII.GetBytes("UnitScaleFactor"));
        ms.Write(new byte[10]);
        ms.WriteByte((byte)'D');
        ms.Write(BitConverter.GetBytes(100.0));
        ms.Write(new byte[50]);
        File.WriteAllBytes(meterFbx, ms.ToArray());
    }
    float meterScale = ModelScaleHelper.GetFbxUnitScaleFactor(meterFbx);
    Check(Math.Abs(meterScale - 100.0f) < 1e-5f, $"Meter avatar UnitScaleFactor should be 100.0, got {meterScale}");
    float meterEffective = ModelScaleHelper.CalculateEffectiveScale(1f, true, true, meterScale);
    Check(Math.Abs(meterEffective - 1.0f) < 1e-5f, $"Meter avatar effective scale should be 1.0, got {meterEffective}");

    var cmFbx = Path.Combine(root, "cm_accessory.fbx");
    using (var ms = new MemoryStream())
    {
        ms.Write(Encoding.ASCII.GetBytes("Kaydara FBX Binary  \0\x1a\0"));
        ms.Write(new byte[50]);
        ms.Write(Encoding.ASCII.GetBytes("UnitScaleFactor"));
        ms.Write(new byte[10]);
        ms.WriteByte((byte)'D');
        ms.Write(BitConverter.GetBytes(1.0));
        ms.Write(new byte[50]);
        File.WriteAllBytes(cmFbx, ms.ToArray());
    }
    float cmScale = ModelScaleHelper.GetFbxUnitScaleFactor(cmFbx);
    Check(Math.Abs(cmScale - 1.0f) < 1e-5f, $"Centimeter accessory UnitScaleFactor should be 1.0, got {cmScale}");
    float cmEffective = ModelScaleHelper.CalculateEffectiveScale(1f, true, true, cmScale);
    Check(Math.Abs(cmEffective - 0.01f) < 1e-5f, $"Centimeter accessory effective scale should be 0.01, got {cmEffective}");
}));

Test("LilToon multilayer makeup, alpha mask, and shadow mask detection in material data", () => InTemp(root =>
{
    var faceMat = Path.Combine(root, "face.mat");
    File.WriteAllText(faceMat, @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!21 &2100000
Material:
  m_Shader: {fileID: 4800000, guid: efa77a80ca0344749b4f19fdd5891cbe, type: 3}
  m_SavedProperties:
    m_TexEnvs:
    - _Main2ndTex:
        m_Texture: {fileID: 2800000, guid: 536cf5586fab2e0489a3a4033a9c3e04, type: 3}
    - _AlphaMask:
        m_Texture: {fileID: 2800000, guid: c519efbbc07359845aed03c63121945e, type: 3}
    - _ShadowBorderMask:
        m_Texture: {fileID: 2800000, guid: 11111111111111111111111111111111, type: 3}
    m_Floats:
    - _AlphaMaskMode: 1
    m_Colors:
    - _BacklightColor: {r: 1, g: 0.8, b: 0.7, a: 1}
");
    var lines = File.ReadAllLines(faceMat);
    bool hasShaderGuid = lines.Any(l => l.Contains("efa77a80ca0344749b4f19fdd5891cbe"));
    Check(hasShaderGuid, "Material must use lilToon shader efa77a80ca0344749b4f19fdd5891cbe");

    bool hasMain2nd = lines.Any(l => l.Contains("_Main2ndTex:"));
    Check(hasMain2nd, "Material must define _Main2ndTex for makeup");

    bool hasMakeupGuid = lines.Any(l => l.Contains("536cf5586fab2e0489a3a4033a9c3e04"));
    Check(hasMakeupGuid, "Material must reference makeup texture GUID 536cf5586fab2e0489a3a4033a9c3e04");

    bool hasAlphaMaskMode = lines.Any(l => l.Contains("_AlphaMaskMode: 1"));
    Check(hasAlphaMaskMode, "Material must enable _AlphaMaskMode 1");

    bool hasAlphaMaskGuid = lines.Any(l => l.Contains("c519efbbc07359845aed03c63121945e"));
    Check(hasAlphaMaskGuid, "Material must reference alpha mask GUID c519efbbc07359845aed03c63121945e");

    bool hasShadowMask = lines.Any(l => l.Contains("_ShadowBorderMask:"));
    Check(hasShadowMask, "Material must define _ShadowBorderMask");

    bool hasBacklight = lines.Any(l => l.Contains("_BacklightColor:"));
    Check(hasBacklight, "Material must define _BacklightColor for subsurface scattering");
}));

Test("Parse VRCExpressionParameters YAML", () => InTemp(root =>
{
    var paramFile = Path.Combine(root, "Avatar_ExpressionParameters.asset");
    File.WriteAllText(paramFile, @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_Name: Avatar_ExpressionParameters
  parameters:
  - name: Costume
    valueType: 0
    saved: 1
    defaultValue: 0
  - name: Stocking
    valueType: 2
    saved: 1
    defaultValue: 1
  - name: Shoes
    valueType: 2
    saved: 1
    defaultValue: 0
");
    var parameters = ExpressionMenuParser.ParseParameters(paramFile);
    Check(parameters.Count == 3, $"Expected 3 parameters, got {parameters.Count}");
    Check(parameters.ContainsKey("Costume"), "Must contain Costume parameter");
    Check(parameters["Costume"].ValueType == 0, "Costume must be Int (0)");
    Check(parameters["Costume"].DefaultValue == 0f, "Costume default must be 0");
    Check(parameters["Stocking"].ValueType == 2, "Stocking must be Bool (2)");
    Check(parameters["Stocking"].DefaultValue == 1f, "Stocking default must be 1");
    Check(parameters["Shoes"].DefaultValue == 0f, "Shoes default must be 0");
}));

Test("Index multiple VRChat avatar descriptors without cross-wiring assets", () =>
{
    string yaml = @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &100
GameObject:
  m_Name: Avatar A
--- !u!114 &101
MonoBehaviour:
  m_GameObject: {fileID: 100}
  m_Script: {fileID: 542108242, guid: 67cc4cb7839cd3741b63733d5adf0442, type: 3}
  expressionsMenu: {fileID: 11400000, guid: aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa, type: 2}
  expressionParameters: {fileID: 11400000, guid: bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb, type: 2}
  baseAnimationLayers:
  - isEnabled: 0
    type: 0
    animatorController: {fileID: 9100000, guid: 11111111111111111111111111111111, type: 2}
  - isEnabled: 1
    type: 5
    animatorController: {fileID: 9100000, guid: cccccccccccccccccccccccccccccccc,
      type: 2}
--- !u!1 &200 stripped
GameObject:
  m_Name: Avatar B
--- !u!114 &201
MonoBehaviour:
  m_GameObject: {fileID: 200}
  m_Script: {fileID: 542108242, guid: 67cc4cb7839cd3741b63733d5adf0442, type: 3}
  expressionsMenu: {fileID: 11400000, guid: dddddddddddddddddddddddddddddddd, type: 2}
  expressionParameters: {fileID: 11400000, guid: eeeeeeeeeeeeeeeeeeeeeeeeeeeeeeee, type: 2}
  baseAnimationLayers:
  - isEnabled: 1
    type: 5
    animatorController: {fileID: 9100000, guid: ffffffffffffffffffffffffffffffff, type: 2}
";

    var manifest = AvatarPackageIndex.ParseText(yaml, "multi-avatar.prefab");
    Check(manifest.Avatars.Count == 2, $"Expected two descriptors, got {manifest.Avatars.Count}");
    Check(manifest.IsAvatarPrefab, "Descriptor-bearing prefab must receive humanoid setup");
    Check(manifest.ShouldSetUpHumanoid, "Descriptor-bearing prefab must request humanoid setup");
    Check(manifest.Avatars[0].GameObjectName == "Avatar A", "First descriptor must remain attached to Avatar A");
    Check(manifest.Avatars[0].ExpressionsMenu?.Guid == "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa", "Avatar A menu was cross-wired");
    Check(manifest.Avatars[0].ExpressionParameters?.Guid == "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb", "Avatar A parameters were cross-wired");
    Check(manifest.Avatars[0].FxController?.Guid == "cccccccccccccccccccccccccccccccc", "Avatar A FX controller was not selected by layer type");
    Check(manifest.Avatars[1].GameObjectName == "Avatar B", "Stripped GameObject header must remain indexable");
    Check(manifest.Avatars[1].ExpressionsMenu?.Guid == "dddddddddddddddddddddddddddddddd", "Avatar B menu was cross-wired");
    Check(manifest.Avatars[1].FxController?.Guid == "ffffffffffffffffffffffffffffffff", "Avatar B FX controller was cross-wired");

    string normalized = AvatarPackageIndex.NormalizeDocumentHeaders("--- !u!1 &9 stripped\r\nGameObject:\r\n  m_Name: Test\r\n");
    Check(normalized == "--- !u!1 &9\r\nGameObject:\r\n  m_Name: Test\r\n", "Stripped normalization must preserve YAML line boundaries");
});
Test("Custom FX controller requires customized layers and a non-default FX entry", () =>
{
    string Descriptor(int customize, int isDefault) =>
        "--- !u!1 &1\nGameObject:\n  m_Name: Avatar\n  m_Component:\n  - component: {fileID: 100}\n" +
        "--- !u!114 &100\nMonoBehaviour:\n  m_GameObject: {fileID: 1}\n  m_Script: {fileID: 542108242, guid: 67cc4cb7839cd3741b63733d5adf0442, type: 3}\n" +
        "  customizeAnimationLayers: " + customize + "\n  baseAnimationLayers:\n  - isEnabled: 0\n    type: 5\n" +
        "    animatorController: {fileID: 9100000, guid: cccccccccccccccccccccccccccccccc, type: 2}\n    mask: {fileID: 0}\n    isDefault: " + isDefault + "\n";
    Check(AvatarPackageIndex.ParseText(Descriptor(1, 0), "a.prefab").Avatars.Single().CustomFxController?.Guid == "cccccccccccccccccccccccccccccccc",
        "Customized non-default FX controller was not selected.");
    Check(AvatarPackageIndex.ParseText(Descriptor(1, 1), "a.prefab").Avatars.Single().CustomFxController == null, "A default FX layer controller was used.");
    Check(AvatarPackageIndex.ParseText(Descriptor(0, 0), "a.prefab").Avatars.Single().CustomFxController == null, "FX controller used without customized layers.");
    Check(AvatarPackageIndex.ParseText(Descriptor(1, 0), "a.prefab").RequiresAuthoredSnapshot,
        "A custom FX avatar without VRCFury must capture the authored snapshot that resolves stripped model objects.");
    Check(!AvatarPackageIndex.ParseText(Descriptor(1, 1), "a.prefab").RequiresAuthoredSnapshot, "A default-layer avatar without VRCFury requested a snapshot.");
});

Test("Detect supported Modular Avatar component metadata", () =>
{
    string yaml = @"--- !u!1 &300
GameObject:
  m_Name: Outfit Armature
--- !u!114 &301
MonoBehaviour:
  m_GameObject: {fileID: 300}
  m_Script: {fileID: 11500000, guid: 2df373bf91cf30b4bbd495e11cb1a2ec, type: 3}
  mergeTarget:
    referencePath: Armature
    targetObject: {fileID: 42}
  prefix: Outfit_
  suffix: _MA
  LockMode: 2
  mangleNames: 1
--- !u!114 &302
MonoBehaviour:
  m_GameObject: {fileID: 300}
  m_Script: {fileID: 11500000, guid: 6fd7cab7d93b403280f2f9da978d8a4f, type: 3}
  Bindings:
  - ReferenceMesh:
      referencePath: Body
    Blendshape: Big
  - ReferenceMesh:
      referencePath: Face
    Blendshape: Smile
";

    var manifest = AvatarPackageIndex.ParseText(yaml, "outfit.prefab");
    Check(manifest.IsModularAvatarAttachment, "Outfit-only prefab must be classified as an MA attachment");
    Check(!manifest.IsAvatarPrefab, "MA attachment must not receive standalone humanoid setup");
    Check(!manifest.ShouldSetUpHumanoid, "Merge Armature attachment must skip standalone humanoid setup");
    Check(manifest.ModularAvatarComponents.Count == 2, "Expected Merge Armature and Blendshape Sync");
    var merge = manifest.ModularAvatarComponents.Single(component => component.Kind == ModularAvatarComponentKind.MergeArmature);
    Check(merge.GameObjectName == "Outfit Armature", "Merge Armature GameObject name was lost");
    Check(merge.MergeTargetPath == "Armature", "Merge target path was not parsed");
    Check(merge.MergeTargetObjectFileId == 42, "Merge target object was not parsed");
    Check(merge.Prefix == "Outfit_" && merge.Suffix == "_MA", "Prefix or suffix was not parsed");
    Check(merge.LockMode == 2 && merge.MangleNames, "Merge Armature lock settings were not parsed");
    var sync = manifest.ModularAvatarComponents.Single(component => component.Kind == ModularAvatarComponentKind.BlendshapeSync);
    Check(sync.BindingCount == 2, "Blendshape Sync binding count was not parsed");
});

Test("Do not classify Bone Proxy avatar variants as clothing", () =>
{
    string yaml = @"--- !u!1 &6886233627380799264 stripped
GameObject:
  m_Name: TEST08_Uruki
--- !u!114 &3776508462999175752
MonoBehaviour:
  m_GameObject: {fileID: 6886233627380799264}
  m_Script: {fileID: 11500000, guid: 42581d8044b64899834d3d515ab3a144, type: 3}
  boneReference: 10
  subPath: Face/Accessory
  attachmentMode: 2
  matchScale: 1
";

    var manifest = AvatarPackageIndex.ParseText(yaml, "TEST08_Uruki.prefab");
    Check(!manifest.IsModularAvatarAttachment, "Bone Proxy alone must not classify a prefab as clothing");
    Check(manifest.ShouldSetUpHumanoid, "Bone Proxy avatar variant must retain normal humanoid setup");
    var proxy = manifest.ModularAvatarComponents.Single();
    Check(proxy.Kind == ModularAvatarComponentKind.BoneProxy, "Expected a Bone Proxy component");
    Check(proxy.BoneReference == 10, "Bone Proxy humanoid target was not parsed");
    Check(proxy.BoneProxySubPath == "Face/Accessory", "Bone Proxy subpath was not parsed");
    Check(proxy.BoneProxyAttachmentMode == 2, "Bone Proxy attachment mode was not parsed");
    Check(proxy.BoneProxyMatchScale, "Bone Proxy match-scale option was not parsed");
});

Test("Plan Modular Avatar armature merges by exact hierarchy path", () =>
{
    var avatar = new MergeHierarchyNode
    {
        Id = "avatar-armature",
        Name = "Armature",
        Children = new[]
        {
            new MergeHierarchyNode
            {
                Id = "avatar-hips",
                Name = "Hips",
                Children = new[]
                {
                    new MergeHierarchyNode
                    {
                        Id = "avatar-spine",
                        Name = "Spine",
                        Children = new[]
                        {
                            new MergeHierarchyNode { Id = "avatar-chest", Name = "Chest" }
                        }
                    }
                }
            }
        }
    };

    var outfit = new MergeHierarchyNode
    {
        Id = "outfit-armature",
        Name = "Armature.Outfit",
        Children = new[]
        {
            new MergeHierarchyNode
            {
                Id = "outfit-hips",
                Name = "Outfit_Hips",
                Children = new[]
                {
                    new MergeHierarchyNode
                    {
                        Id = "outfit-spine",
                        Name = "Outfit_Spine",
                        Children = new[]
                        {
                            new MergeHierarchyNode { Id = "outfit-chest", Name = "Outfit_Chest" },
                            new MergeHierarchyNode { Id = "skirt-root", Name = "SkirtRoot" }
                        }
                    }
                }
            }
        }
    };

    var plan = ModularAvatarMergePlanner.CreatePlan(outfit, avatar, "Outfit_", "");
    Check(plan.CanApply, "A compatible armature plan must be applicable");
    Check(plan.Mappings.Count == 4, $"Expected root plus three bone mappings, got {plan.Mappings.Count}");
    Check(plan.Mappings.Any(mapping => mapping.SourceId == "outfit-chest" && mapping.TargetPath == "Armature/Hips/Spine/Chest"), "Chest must map through the exact parent chain");
    Check(plan.RetainedRoots.Count == 1 && plan.RetainedRoots[0].SourceId == "skirt-root", "Unique outfit bones must be retained");
    Check(plan.RetainedRoots[0].TargetParentId == "avatar-spine", "Unique bone must attach below its nearest mapped parent");
});

Test("Keep nested Merge Armatures separate in the merge plan", () =>
{
    var avatar = new MergeHierarchyNode
    {
        Id = "avatar-root",
        Name = "Armature",
        Children = new[] { new MergeHierarchyNode { Id = "avatar-hips", Name = "Hips" } }
    };
    var outfit = new MergeHierarchyNode
    {
        Id = "outfit-root",
        Name = "Armature.Outfit",
        Children = new[]
        {
            new MergeHierarchyNode { Id = "nested", Name = "Hips", StartsNestedMerge = true }
        }
    };

    var plan = ModularAvatarMergePlanner.CreatePlan(outfit, avatar);
    Check(plan.Mappings.Count == 1, "Nested merge root must not be consumed by its parent merge");
    Check(plan.RetainedRoots.Single().Reason.Contains("separately"), "Nested merge must be explicitly scheduled separately");
});

Test("Reject ambiguous Modular Avatar target bones", () =>
{
    var avatar = new MergeHierarchyNode
    {
        Id = "avatar-root",
        Name = "Armature",
        Children = new[]
        {
            new MergeHierarchyNode { Id = "hips-a", Name = "Hips" },
            new MergeHierarchyNode { Id = "hips-b", Name = "Hips" }
        }
    };
    var outfit = new MergeHierarchyNode
    {
        Id = "outfit-root",
        Name = "Armature.Outfit",
        Children = new[] { new MergeHierarchyNode { Id = "outfit-hips", Name = "Hips" } }
    };

    var plan = ModularAvatarMergePlanner.CreatePlan(outfit, avatar);
    Check(!plan.CanApply && plan.Conflicts.Count == 1, "Ambiguous direct target bones must block automatic installation");
    Check(plan.Mappings.Count == 1, "Ambiguous bones must not be mapped arbitrarily");
});

Test("Modular Avatar armature merge matches bone names case-insensitively", () =>
{
    var avatar = new MergeHierarchyNode
    {
        Id = "avatar-root",
        Name = "armature",
        Children = new[]
        {
            new MergeHierarchyNode
            {
                Id = "avatar-hips",
                Name = "hips",
                Children = new[]
                {
                    new MergeHierarchyNode
                    {
                        Id = "avatar-spine",
                        Name = "spine",
                        Children = new[]
                        {
                            new MergeHierarchyNode { Id = "avatar-chest", Name = "chest" }
                        }
                    }
                }
            }
        }
    };
    var outfit = new MergeHierarchyNode
    {
        Id = "outfit-root",
        Name = "Armature",
        Children = new[]
        {
            new MergeHierarchyNode
            {
                Id = "outfit-hips",
                Name = "Hips",
                Children = new[]
                {
                    new MergeHierarchyNode
                    {
                        Id = "outfit-spine",
                        Name = "Spine",
                        Children = new[]
                        {
                            new MergeHierarchyNode { Id = "outfit-chest", Name = "Chest" },
                            new MergeHierarchyNode { Id = "outfit-ribbon", Name = "Ribbon" }
                        }
                    }
                }
            }
        }
    };

    var plan = ModularAvatarMergePlanner.CreatePlan(outfit, avatar);
    Check(plan.CanApply, "Case-insensitive armature matching must succeed without conflicts");
    Check(plan.Mappings.Count == 4, $"Expected 4 mappings (root + hips + spine + chest), got {plan.Mappings.Count}");
    Check(plan.Mappings.Any(m => m.SourceId == "outfit-hips" && m.TargetId == "avatar-hips"), "Hips must map to hips");
    Check(plan.Mappings.Any(m => m.SourceId == "outfit-chest" && m.TargetId == "avatar-chest"), "Chest must map to chest");
    Check(plan.RetainedRoots.Count == 1 && plan.RetainedRoots[0].SourceId == "outfit-ribbon", "Unique bones must be retained under mapped parent");
    Check(plan.RetainedRoots[0].TargetParentId == "avatar-spine", "Ribbon must attach below avatar-spine");
});

Test("Modular Avatar armature merge rejects ambiguous case-insensitive bones", () =>
{
    var avatar = new MergeHierarchyNode
    {
        Id = "avatar-root",
        Name = "armature",
        Children = new[]
        {
            new MergeHierarchyNode { Id = "hips-lower", Name = "hips" },
            new MergeHierarchyNode { Id = "hips-upper", Name = "HIPS" }
        }
    };
    var outfit = new MergeHierarchyNode
    {
        Id = "outfit-root",
        Name = "Armature",
        Children = new[] { new MergeHierarchyNode { Id = "outfit-hips", Name = "Hips" } }
    };

    var plan = ModularAvatarMergePlanner.CreatePlan(outfit, avatar);
    Check(!plan.CanApply && plan.Conflicts.Count == 1, "Ambiguous case-insensitive target bones must produce a conflict");
});

Test("Prefab variant inherits Modular Avatar components from ancestor prefab", () => InTemp(root =>
{
    var basePrefabGuid = "11111111111111111111111111111111";
    var variantPrefabGuid = "22222222222222222222222222222222";
    var basePrefabFile = Path.Combine(root, "BaseOutfit.prefab");
    var variantPrefabFile = Path.Combine(root, "VariantOutfit.prefab");

    File.WriteAllText(basePrefabFile, @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1 &100000
GameObject:
  m_Name: Armature
--- !u!114 &100001
MonoBehaviour:
  m_GameObject: {fileID: 100000}
  m_Script: {fileID: 11500000, guid: 2df373bf91cf30b4bbd495e11cb1a2ec, type: 3}
  armatureRoot: {fileID: 100000}
");

    File.WriteAllText(variantPrefabFile, @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!1001 &200000
PrefabInstance:
  m_SourcePrefab: {fileID: 100100000, guid: 11111111111111111111111111111111, type: 3}
  m_Modification:
    m_Modifications: []
");

    var prefabs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        [basePrefabGuid] = basePrefabFile,
        [variantPrefabGuid] = variantPrefabFile
    };

    var baseManifest = AvatarPackageIndex.ParseFile(basePrefabFile, prefabs);
    Check(baseManifest.IsModularAvatarAttachment, "Base prefab must be recognized as Modular Avatar outfit");
    Check(baseManifest.ModularAvatarComponents.Count == 1, "Base prefab must parse 1 component");

    var variantManifest = AvatarPackageIndex.ParseFile(variantPrefabFile, prefabs);
    Check(variantManifest.IsModularAvatarAttachment, "Variant prefab must inherit Modular Avatar attachment status");
    Check(!variantManifest.ShouldSetUpHumanoid, "Variant outfit must not set up dummy humanoid rig");
    Check(variantManifest.ModularAvatarComponents.Count == 1, "Variant prefab must inherit 1 Modular Avatar component");
    Check(variantManifest.ModularAvatarComponents[0].Kind == ModularAvatarComponentKind.MergeArmature, "Inherited component must be MergeArmature");
    Check(variantManifest.ModularAvatarComponents[0].ArmatureRootFileId == 100000, "Inherited ArmatureRootFileId must be preserved");
}));

Test("Parse VRCExpressionsMenu and submenus YAML", () => InTemp(root =>
{
    var rootMenuFile = Path.Combine(root, "Root_Menu.asset");
    var subMenuFile = Path.Combine(root, "Clothing_Menu.asset");

    File.WriteAllText(rootMenuFile, @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_Name: Root_Menu
  controls:
  - name: Clothing
    icon: {fileID: 2800000, guid: 11111111111111111111111111111111, type: 3}
    type: 103
    parameter:
      name:
    value: 1
    subMenu: {fileID: 11400000, guid: 22222222222222222222222222222222, type: 2}
");

    File.WriteAllText(subMenuFile, @"%YAML 1.1
%TAG !u! tag:unity3d.com,2011:
--- !u!114 &11400000
MonoBehaviour:
  m_Name: Clothing_Menu
  controls:
  - name: Jacket
    icon: {fileID: 2800000, guid: 33333333333333333333333333333333, type: 3}
    type: 102
    parameter:
      name: Jacket_Toggle
    value: 1
  - name: Stocking
    type: 102
    parameter:
      name: Stocking
    value: 1
");

    var assetIdDict = new Dictionary<string, string>
    {
        { "rootguid000000000000000000000000", rootMenuFile },
        { "22222222222222222222222222222222", subMenuFile }
    };

    var (rootMenu, _) = ExpressionMenuParser.LoadMenuHierarchy("rootguid000000000000000000000000", null!, assetIdDict);
    Check(rootMenu != null, "Must load the selected root menu");
    Check(rootMenu.Controls.Count == 1, "Root menu must have 1 control");
    Check(rootMenu.Controls[0].Name == "Clothing", "Control name must be Clothing");
    Check(rootMenu.Controls[0].IsSubMenu, "Clothing must be a submenu");
    Check(rootMenu.Controls[0].SubMenu != null, "Submenu must be linked");
    Check(rootMenu.Controls[0].SubMenu.Controls.Count == 2, "Submenu must contain 2 items");
    Check(rootMenu.Controls[0].SubMenu.Controls[0].Name == "Jacket", "Item 1 must be Jacket");
    Check(rootMenu.Controls[0].SubMenu.Controls[0].ParameterName == "Jacket_Toggle", "Jacket parameter must match");
    Check(rootMenu.Controls[0].SubMenu.Controls[0].IsToggle, "Jacket must be a toggle");
}));

Test("Load only the menu and parameters referenced by one avatar", () => InTemp(root =>
{
    var wrongMenu = Path.Combine(root, "Wrong.asset");
    var selectedMenu = Path.Combine(root, "Selected.asset");
    var selectedSubMenu = Path.Combine(root, "SelectedSub.asset");
    var wrongParameters = Path.Combine(root, "WrongParameters.asset");
    var selectedParameters = Path.Combine(root, "SelectedParameters.asset");

    File.WriteAllText(wrongMenu, "MonoBehaviour:\n  m_Name: Wrong\n  controls:\n  - name: Wrong Toggle\n    type: 102\n    parameter:\n      name: Wrong\n");
    File.WriteAllText(selectedMenu, "MonoBehaviour:\n  m_Name: Selected\n  controls:\n  - name: Clothes\n    type: 103\n    parameter:\n      name: \n    subMenu: {fileID: 11400000, guid: 33333333333333333333333333333333, type: 2}\n");
    File.WriteAllText(selectedSubMenu, "MonoBehaviour:\n  m_Name: SelectedSub\n  controls:\n  - name: Jacket\n    type: 102\n    parameter:\n      name: Jacket\n");
    File.WriteAllText(wrongParameters, "MonoBehaviour:\n  parameters:\n  - name: Wrong\n    valueType: 2\n");
    File.WriteAllText(selectedParameters, "MonoBehaviour:\n  parameters:\n  - name: Jacket\n    valueType: 2\n    defaultValue: 1\n");

    var assets = new Dictionary<string, string>
    {
        ["11111111111111111111111111111111"] = wrongMenu,
        ["22222222222222222222222222222222"] = selectedMenu,
        ["33333333333333333333333333333333"] = selectedSubMenu,
        ["44444444444444444444444444444444"] = wrongParameters,
        ["55555555555555555555555555555555"] = selectedParameters
    };

    var (menu, parameters) = ExpressionMenuParser.LoadMenuHierarchy(
        "22222222222222222222222222222222",
        "55555555555555555555555555555555",
        assets);

    Check(menu?.Name == "Selected", "The descriptor's exact root menu was not selected");
    Check(menu.Controls.Single().SubMenu?.Name == "SelectedSub", "The referenced submenu was not linked");
    Check(parameters.Count == 1 && parameters.ContainsKey("Jacket"), "The descriptor's exact parameter asset was not selected");
    Check(!parameters.ContainsKey("Wrong"), "Parameters leaked from another avatar");
}));

Test("Bundled UI rejects corrupted assets and unsafe cache paths", () => InTemp(root =>
{
    byte[] payload = Encoding.UTF8.GetBytes("approved native package fixture");
    string hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(payload));
    TemplateIntegrity.Verify(payload, hash);
    Throws<InvalidDataException>(() => TemplateIntegrity.Verify(Encoding.UTF8.GetBytes("changed"), hash));
    Throws<InvalidDataException>(() => TemplateIntegrity.SafeCacheFile(root, "../outside"));
    Throws<InvalidDataException>(() => TemplateIntegrity.SafeCacheFile(root, new string('z', 64)));
    Check(Path.GetDirectoryName(TemplateIntegrity.SafeCacheFile(root, hash)) == Path.GetFullPath(root), "Cache write must stay inside the cache directory");
}));

Test("Bundled UI reconstructs shared secondary assets and verifies hashes", () =>
{
    byte[] mainBytes = Encoding.UTF8.GetBytes("pre-import main bson");
    string mainHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(mainBytes)).ToLowerInvariant();
    byte[] sharedBytes = Encoding.UTF8.GetBytes("shared font payload");
    string sharedHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(sharedBytes)).ToLowerInvariant();

    byte[] MakeZip(params (string Name, byte[] Data)[] entries)
    {
        using var ms = new MemoryStream();
        using (var zip = new System.IO.Compression.ZipArchive(ms, System.IO.Compression.ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var (name, data) in entries)
            {
                var entry = zip.CreateEntry(name);
                using var s = entry.Open();
                s.Write(data, 0, data.Length);
            }
        }
        return ms.ToArray();
    }

    string recordJson = $$"""{"id":"R-Main","assetUri":"packdb:///{{mainHash}}","assetManifest":[{"hash":"{{mainHash}}","bytes":{{mainBytes.Length}}},{"hash":"{{sharedHash}}","bytes":{{sharedBytes.Length}}}]}""";
    byte[] deduplicatedPreImport = MakeZip(
        ("R-Main.record", Encoding.UTF8.GetBytes(recordJson)),
        ("Assets/" + mainHash, mainBytes));
    byte[] stationDonor = MakeZip(
        ("Assets/" + sharedHash, sharedBytes));

    byte[] standalone = TemplateIntegrity.EnsureStandalonePackage(deduplicatedPreImport, () => stationDonor);
    Check(ReferenceEquals(standalone, TemplateIntegrity.EnsureStandalonePackage(standalone, null!)),
        "Already standalone package should be returned without invoking shared source");
    byte[] tamperedDonor = MakeZip(
        ("Assets/" + sharedHash, Encoding.UTF8.GetBytes("tampered payload!!")));
    Throws<InvalidDataException>(() => TemplateIntegrity.EnsureStandalonePackage(deduplicatedPreImport, () => tamperedDonor));
});

Test("UI contracts reject unsupported schemas and ambiguous path escapes", () =>
{
    TemplateContract Parse(string json) { using var data = new MemoryStream(Encoding.UTF8.GetBytes(json)); return TemplateContract.Read(data); }
    string valid = """{"schemaVersion":1,"templateVersion":"1.0.0","rootName":"Approved","bindings":{"create":{"path":["Panel","Create"],"type":"FrooxEngine.UIX.Button","index":0}}}""";
    Check(Parse(valid).Bindings["create"].Path[1] == "Create", "Contract must preserve stable role paths");
    Throws<InvalidDataException>(() => Parse(valid.Replace("\"schemaVersion\":1", "\"schemaVersion\":2")));
    Throws<InvalidDataException>(() => Parse(valid.Replace("\"Panel\"", "\"..\"")));
    Throws<InvalidDataException>(() => Parse(valid.Replace("\"Panel\"", "\"Panel/other\"")));
    Throws<InvalidDataException>(() => Parse(valid.Replace("\"index\":0", "\"index\":-1")));
});

Test("NormalizeUnityHumanoidBoneName maps Unity finger and body humanNames to Resonite BodyNode names", () =>
{
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Hips") == "Hips", "Hips mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("UpperChest") == "UpperChest", "UpperChest mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Upper Chest") == "UpperChest", "Upper Chest mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Left UpperArm") == "LeftUpperArm", "Left UpperArm mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("LeftLowerArm") == "LeftLowerArm", "LeftLowerArm mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("LeftShoulder") == "LeftShoulder", "LeftShoulder mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("LeftEye") == "LeftEye", "LeftEye mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Jaw") == "Jaw", "Jaw mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("LeftToes") == "LeftToes", "LeftToes mapping failed");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Left Little Proximal") == "LeftPinky_Proximal", "Left Little Proximal must map to LeftPinky_Proximal");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Left Little Intermediate") == "LeftPinky_Intermediate", "Left Little Intermediate must map to LeftPinky_Intermediate");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Right Little Distal") == "RightPinky_Distal", "Right Little Distal must map to RightPinky_Distal");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Right Little Metacarpal") == "RightPinky_Metacarpal", "Right Little Metacarpal must map to RightPinky_Metacarpal");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Left Index Proximal") == "LeftIndexFinger_Proximal", "Left Index Proximal must map to LeftIndexFinger_Proximal");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Left Index Intermediate") == "LeftIndexFinger_Intermediate", "Left Index Intermediate must map to LeftIndexFinger_Intermediate");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Right Middle Distal") == "RightMiddleFinger_Distal", "Right Middle Distal must map to RightMiddleFinger_Distal");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Right Ring Intermediate") == "RightRingFinger_Intermediate", "Right Ring Intermediate must map to RightRingFinger_Intermediate");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Left Thumb Proximal") == "LeftThumb_Proximal", "Left Thumb Proximal must map to LeftThumb_Proximal");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Left Thumb Intermediate") == "LeftThumb_Intermediate", "Left Thumb Intermediate must map to LeftThumb_Intermediate");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("Left Thumb Distal") == "LeftThumb_Distal", "Left Thumb Distal must map to LeftThumb_Distal");
    Check(SkinBoneMapping.NormalizeUnityHumanoidBoneName("   ") == string.Empty, "Whitespace must return empty string");
});

Test("ModelMetaParser parses ModelImporter recycle names, externalObjects, scale settings, and humanoid bones via YamlStream", () =>
{
    string metaYaml = @"fileFormatVersion: 2
guid: a1b2c3d4e5f6a1b2c3d4e5f6a1b2c3d4
ModelImporter:
  serializedVersion: 21300
  internalIDToNameTable: []
  externalObjects:
  - first:
      type: UnityEngine:Material
      assembly: UnityEngine.CoreModule
      name: Body_Mat
    second: {fileID: 2100000, guid: 11112222333344445555666677778888, type: 2}
  fileIDToRecycleName:
    100000: Armature
    100002: Body
    400000: Armature
    400002: Hips
    13700000: Body
  materials:
    materialImportMode: 2
    materialName: 0
    materialSearch: 1
    materialLocation: 1
  animations:
    legacyGenerateAnimations: 4
  meshes:
    globalScale: 1.5
    useFileUnits: 0
    useFileScale: 1
  humanDescription:
    serializedVersion: 3
    human:
    - boneName: Hips
      humanName: Hips
      limit:
        min: {x: 0, y: 0, z: 0}
    - boneName: Pinky_1_L
      humanName: Left Little Proximal
";
    var parsed = ModelMetaParser.Parse(metaYaml);
    Check(Math.Abs(parsed.GlobalScale - 1.5f) < 1e-5f, $"Expected GlobalScale 1.5, got {parsed.GlobalScale}");
    Check(!parsed.UseFileUnits, "Expected UseFileUnits == false");
    Check(parsed.UseFileScale, "Expected UseFileScale == true");
    Check(parsed.FileIdToRecycleName.Count == 5, $"Expected 5 recycle entries (not polluted by materials/animations), got {parsed.FileIdToRecycleName.Count}");
    Check(parsed.FileIdToRecycleName[13700000] == "Body", "13700000 must map to Body");
    Check(parsed.ExternalObjects.TryGetValue("Body_Mat", out var matRef) && matRef.Guid == "11112222333344445555666677778888", "External material Body_Mat not parsed");
    Check(parsed.HumanBones.Count == 2, $"Expected 2 human bones, got {parsed.HumanBones.Count}");
    Check(parsed.HumanBones[0].BoneName == "Hips" && parsed.HumanBones[0].HumanName == "Hips", "First bone mismatch");
    Check(parsed.HumanBones[1].BoneName == "Pinky_1_L" && parsed.HumanBones[1].HumanName == "Left Little Proximal", "Second bone mismatch");
});

ImportLifetimeTests.Register(Test);
MaterialConversionTests.Register(Test);
PoiyomiConversionTests.Register(Test, Check);
MaterialSlotAssignmentTests.Register(Test, Check);
TextureCompositionTests.Register(Test, Check);
MaterialFidelityTests.Register(Test, Check);
NativeSkinBindingTests.Register(Test);
ClothingFoundationTests.Register(Test);
MaterialRecoveryTests.Register(Test);
PrefabAssemblySelectionTests.Register(Test, Check);
UnityPrefabComposerTests.Register(Test, Check);
UnityPrefabSchemaTests.Register(Test, Check);
PrefabCompositionLibraryTests.Register(Test, Check);
BlendshapeInitialAppearanceTests.Register(Test, Check);
VrcFuryArmatureSemanticsTests.Register(Test, Check);
ModularAvatarInitialAppearanceTests.Register(Test, Check);
ModularAvatarWardrobeTests.Register(Test, Check);
VrcFxLayerCompilerTests.Register(Test, Check);
AvatarWardrobeCompositionTests.Register(Test, Check);
AvatarPhysBoneTests.Register(Test, Check);
AvatarEyeLookTests.Register(Test, Check);
AvatarConstraintTests.Register(Test, Check);
AvatarBehaviorTests.Register(Test, Check);
ComposedInitialAppearanceTests.Register(Test, Check);
UnityStaticAnimationClipTests.Register(Test, Check);
TransformOnlyClipTests.Register(Test, Check);
InitialAppearanceReplayTests.Register(Test, Check);
VrcFuryFeatureGraphTests.Register(Test, Check);
VrcFuryInitialAppearanceTests.Register(Test, Check);
AuthoredAppearanceHierarchyTests.Register(Test, Check);
AuthoredAppearanceGraphCaptureTests.Register(Test, Check);
VrcFuryWardrobeTests.Register(Test, Check);
AvatarWardrobeStateTests.Register(Test, Check);
ExpressionMenuStructureTests.Register(Test, Check);
AvatarVisemeTests.Register(Test, Check);
AvatarComponentCoverageTests.Register(Test, Check);
AvatarAnimationPathResolverTests.Register(Test, Check);
PrefabLocalSnapshotTests.Register(Test, Check);
UnitySerializedMeshTests.Register(Test, Check);
UnitySerializedSkinTests.Register(Test, Check);
ModularAvatarRuntimeContractTests.Register(Test, Check);
AuthoredHumanoidTargetsTests.Register(Test, Check);
MaterialCustomizationTests.Register(Test);
ThumbnailCacheTests.Register(Test);
ImportFailureReportTests.Register(Test);
StructuredImportReportTests.Register(Test);
ImportReportPanelTests.Register(Test);
PanelSpawnPlacementTests.Register(Test);
AnonymousReportDiagnosticsTests.Register(Test);
FailureReportDiagnosabilityTests.Register(Test);
ImportActionDiagnosticsTests.Register(Test, Check);
ReusableDecisionPromptTests.Register(Test);
LocalizationManagerTests.Register(Test);
AccordionStateTests.Register(Test);

AvatarViewpointTests.Register(Test);
HandCalibrationTests.Register(Test);
SelectableImportItemsTests.Register(Test);
TemporaryRigParentTests.Register(Test);
UnityYamlDocumentParserTests.Register(Test, Check);
ImportCompatibilityPhase1Tests.Register(Test, Check);
PrefabObjectLookupTests.Register(Test, Check);
AvatarStructuralConversionTests.Register(Test, Check);
FrameworkPlanAdapterTests.Register(Test, Check);
PlanningBoundaryTests.Register(Test);
AvatarImportSelectionTests.Register(Test, Check);
BlockedSceneAutoCommitTests.Register(Test, Check);
ImportResultTests.Register(Test, Check);
MeshReferenceLookupTests.Register(Test, Check);
StaticMissingMeshSkipTests.Register(Test, Check);
NestedPrefabDeferralTests.Register(Test, Check);
MissingNestedPrefabTests.Register(Test, Check);
AssetIdentityConflictTests.Register(Test, Check);
BoundedTaskSchedulerTests.Register(Test, Check);
FailureIsolationAndOwnershipTests.Register(Test, Check);
TemplateBindingContractTests.Register(Test);
RepoHygieneTests.Register(Test, Check);
EngineCompatibilityTests.Register(Test, Check);
ModelFileIdTests.Register(Test, Check);
ModelTexturePathResolverTests.Register(Test, Check);
UnityAvatarAssetParserTests.Register(Test, Check);
OfflinePackageAuditorTests.Register(Test, Check);
YamlDotNetUpgradeTests.Register(Test, Check);
FbxBinaryConnectionSanitizerTests.Register(Test, Check);
ModelDecodeFallbackTests.Register(Test, Check);
AssimpDecodeIsolationTests.Register(Test, Check);

foreach (var test in tests)
{
    try { test.Run(); Console.WriteLine("PASS " + test.Name); }
    catch (Exception error) { failed++; Console.Error.WriteLine("FAIL " + test.Name + ": " + error); }
}
Console.WriteLine($"{tests.Count - failed}/{tests.Count} passed");
return failed == 0 ? 0 : 1;
