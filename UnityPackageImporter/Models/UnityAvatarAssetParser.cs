#nullable enable
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace UnityPackageImporter.Models;

internal sealed record ParsedAvatarAsset(
    IReadOnlyList<(string BoneName, string HumanName)> HumanBones,
    IReadOnlyList<string> BonePaths);

internal static class UnityAvatarAssetParser
{
    private static readonly Regex Header = new(@"^--- !u!(?<class>\d+) &(?<id>-?\d+)(?: stripped)?[ \t]*\r?$",
        RegexOptions.Multiline | RegexOptions.CultureInvariant);

    internal static ParsedAvatarAsset ParseInlineAvatar(string yamlContent, long fileId)
    {
        if (string.IsNullOrWhiteSpace(yamlContent) || fileId == 0)
            return new ParsedAvatarAsset(Array.Empty<(string, string)>(), Array.Empty<string>());
        var headers = Header.Matches(yamlContent);
        for (int index = 0; index < headers.Count; index++)
        {
            var header = headers[index];
            if (header.Groups["class"].Value != "90") continue;
            if (!long.TryParse(header.Groups["id"].Value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out long id) || id != fileId)
                continue;
            int start = header.Index + header.Length;
            int end = index + 1 < headers.Count ? headers[index + 1].Index : yamlContent.Length;
            return Parse(yamlContent.Substring(start, end - start));
        }
        return new ParsedAvatarAsset(Array.Empty<(string, string)>(), Array.Empty<string>());
    }

    internal static IReadOnlyDictionary<string, T> ResolveBones<T>(T avatarRoot, ParsedAvatarAsset parsed,
        Func<T, IEnumerable<T>> children, Func<T, string> nameOf, IReadOnlyList<T> candidateNodes) where T : class
    {
        var result = new Dictionary<string, T>(StringComparer.Ordinal);
        if (avatarRoot == null || parsed == null || parsed.HumanBones.Count == 0) return result;
        foreach (var (boneName, humanName) in parsed.HumanBones)
        {
            if (string.IsNullOrEmpty(humanName) || result.ContainsKey(humanName)) continue;
            T? bone = ResolveBoneByTosPath(avatarRoot, parsed.BonePaths, boneName, children, nameOf)
                ?? ModelBoneIndex<T>.FindOwned(candidateNodes, boneName, nameOf);
            if (bone != null) result.Add(humanName, bone);
        }
        return result;
    }

    private static T? ResolveBoneByTosPath<T>(T root, IReadOnlyList<string> bonePaths, string boneName,
        Func<T, IEnumerable<T>> children, Func<T, string> nameOf) where T : class
    {
        if (bonePaths.Count == 0 || string.IsNullOrEmpty(boneName)) return null;
        string? matchingPath = AvatarConversionScope.Unique(bonePaths.Where(path =>
        {
            int slash = path.LastIndexOf('/');
            string leaf = slash >= 0 ? path.Substring(slash + 1) : path;
            return string.Equals(leaf, boneName, StringComparison.Ordinal);
        }));
        if (string.IsNullOrEmpty(matchingPath)) return null;
        T? current = root;
        foreach (string segment in matchingPath.Split('/'))
        {
            if (string.IsNullOrEmpty(segment)) continue;
            if (current == null) return null;
            current = AvatarConversionScope.Unique(children(current).Where(child => string.Equals(nameOf(child), segment, StringComparison.Ordinal)));
            if (current == null) return null;
        }
        return current;
    }

    internal static ParsedAvatarAsset ParseFile(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath) || !File.Exists(assetPath))
            return new ParsedAvatarAsset(Array.Empty<(string, string)>(), Array.Empty<string>());
        return Parse(File.ReadAllText(assetPath));
    }

    internal static ParsedAvatarAsset FromModelMeta(ParsedModelMeta? meta)
    {
        if (meta == null || meta.HumanBones.Count == 0)
            return new ParsedAvatarAsset(Array.Empty<(string, string)>(), Array.Empty<string>());
        var bonePaths = AuthoredHumanoidTargets.BuildHumanoidSkeletonPaths(meta).Values
            .Select(segments => string.Join("/", segments))
            .Where(path => path.Length > 0)
            .Distinct(StringComparer.Ordinal)
            .ToArray();
        return new ParsedAvatarAsset(meta.HumanBones, bonePaths);
    }

    internal static ParsedAvatarAsset ParseAssetOrModelMeta(string assetPath)
    {
        if (string.IsNullOrWhiteSpace(assetPath))
            return new ParsedAvatarAsset(Array.Empty<(string, string)>(), Array.Empty<string>());
        string ext = Path.GetExtension(assetPath);
        if (ext.Equals(".fbx", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".obj", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".dae", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".blend", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".glb", StringComparison.OrdinalIgnoreCase) ||
            ext.Equals(".gltf", StringComparison.OrdinalIgnoreCase))
        {
            return FromModelMeta(ModelMetaParser.ParseFile(assetPath + ".meta"));
        }
        var fromAsset = ParseFile(assetPath);
        if (fromAsset.HumanBones.Count > 0) return fromAsset;
        return FromModelMeta(ModelMetaParser.ParseFile(assetPath + ".meta"));
    }

    internal static ParsedAvatarAsset Parse(string yamlContent)
    {
        if (string.IsNullOrWhiteSpace(yamlContent))
            return new ParsedAvatarAsset(Array.Empty<(string, string)>(), Array.Empty<string>());

        var bones = new List<(string BoneName, string HumanName)>();
        var paths = new List<string>();
        try
        {
            var yaml = new YamlStream();
            using var reader = new StringReader(yamlContent);
            yaml.Load(reader);
            foreach (var doc in yaml.Documents)
            {
                if (doc.RootNode is not YamlMappingNode root) continue;
                var body = GetMapping(root, "Avatar") ?? root;
                var tos = GetMapping(body, "m_TOS") ?? GetMapping(GetMapping(body, "m_Avatar"), "m_TOS");
                if (tos != null)
                {
                    foreach (var entry in tos.Children)
                        if (entry.Value is YamlScalarNode scalar && !string.IsNullOrWhiteSpace(scalar.Value))
                            paths.Add(scalar.Value.Trim());
                }
                var desc = GetMapping(body, "m_HumanDescription")
                    ?? GetMapping(GetMapping(body, "m_Avatar"), "m_HumanDescription")
                    ?? GetMapping(body, "humanDescription");
                var humanSeq = GetNode(desc, "m_Human") as YamlSequenceNode
                    ?? GetNode(desc, "human") as YamlSequenceNode;
                if (humanSeq != null)
                {
                    foreach (var entry in humanSeq.Children.OfType<YamlMappingNode>())
                    {
                        string? boneName = GetScalar(entry, "m_BoneName") ?? GetScalar(entry, "boneName");
                        string? humanName = GetScalar(entry, "m_HumanName") ?? GetScalar(entry, "humanName");
                        if (!string.IsNullOrWhiteSpace(boneName) && !string.IsNullOrWhiteSpace(humanName))
                            bones.Add((boneName.Trim(), humanName.Trim()));
                    }
                }
                if (bones.Count > 0) return new ParsedAvatarAsset(bones.AsReadOnly(), paths.Distinct(StringComparer.Ordinal).ToArray());
            }
            return new ParsedAvatarAsset(bones.AsReadOnly(), paths.Distinct(StringComparer.Ordinal).ToArray());
        }
        catch (YamlException)
        {
            bones.Clear();
            paths.Clear();
            ParseFallbackLines(yamlContent, bones, paths);
            return new ParsedAvatarAsset(bones.AsReadOnly(), paths.Distinct(StringComparer.Ordinal).ToArray());
        }
    }

    private static void ParseFallbackLines(string yamlContent, List<(string BoneName, string HumanName)> bones, List<string> paths)
    {
        bool inTos = false;
        int tosIndent = -1;
        bool inDesc = false;
        bool inHuman = false;
        string boneName = string.Empty;
        string humanName = string.Empty;
        void Flush()
        {
            if (boneName.Length > 0 && humanName.Length > 0)
                bones.Add((boneName, humanName));
            boneName = string.Empty;
            humanName = string.Empty;
        }
        using var reader = new StringReader(yamlContent);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            string trimmed = line.Trim();
            int indent = 0;
            while (indent < line.Length && line[indent] == ' ') indent++;
            if (line.StartsWith("--- ", StringComparison.Ordinal))
            {
                Flush();
                inTos = false;
                inDesc = false;
                inHuman = false;
                continue;
            }
            if (trimmed == "m_TOS:")
            {
                inTos = true;
                tosIndent = indent;
                inDesc = false;
                inHuman = false;
                continue;
            }
            if (inTos)
            {
                if (line.Length > 0 && indent <= tosIndent)
                    inTos = false;
                else
                {
                    int colon = trimmed.IndexOf(':');
                    if (colon > 0)
                    {
                        string path = trimmed.Substring(colon + 1).Trim();
                        if (!string.IsNullOrWhiteSpace(path)) paths.Add(path);
                    }
                    continue;
                }
            }
            if (trimmed == "m_HumanDescription:" || trimmed == "humanDescription:")
            {
                Flush();
                inDesc = true;
                inHuman = false;
                continue;
            }
            if (!inDesc) continue;
            if (line.StartsWith("  ", StringComparison.Ordinal) && !line.StartsWith("    ", StringComparison.Ordinal) && !line.StartsWith("  -", StringComparison.Ordinal))
            {
                Flush();
                inDesc = false;
                inHuman = false;
                continue;
            }
            if (trimmed == "m_Human:" || trimmed == "human:")
            {
                Flush();
                inHuman = true;
                continue;
            }
            if (!inHuman) continue;
            if (trimmed.StartsWith("- ", StringComparison.Ordinal))
            {
                Flush();
                ReadPair(trimmed.Substring(2).Trim(), ref boneName, ref humanName);
                continue;
            }
            ReadPair(trimmed, ref boneName, ref humanName);
        }
        Flush();
    }

    private static void ReadPair(string trimmed, ref string boneName, ref string humanName)
    {
        if (trimmed.StartsWith("m_BoneName:", StringComparison.Ordinal))
            boneName = trimmed.Substring("m_BoneName:".Length).Trim();
        else if (trimmed.StartsWith("boneName:", StringComparison.Ordinal))
            boneName = trimmed.Substring("boneName:".Length).Trim();
        else if (trimmed.StartsWith("m_HumanName:", StringComparison.Ordinal))
            humanName = trimmed.Substring("m_HumanName:".Length).Trim();
        else if (trimmed.StartsWith("humanName:", StringComparison.Ordinal))
            humanName = trimmed.Substring("humanName:".Length).Trim();
    }

    private static YamlNode? GetNode(YamlMappingNode? map, string key) =>
        map != null && map.Children.TryGetValue(new YamlScalarNode(key), out var val) ? val : null;

    private static YamlMappingNode? GetMapping(YamlMappingNode? map, string key) =>
        GetNode(map, key) as YamlMappingNode;

    private static string? GetScalar(YamlMappingNode? map, string key) =>
        (GetNode(map, key) as YamlScalarNode)?.Value;
}
