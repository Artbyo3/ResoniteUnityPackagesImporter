#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using YamlDotNet.RepresentationModel;

namespace UnityPackageImporter.Models;

internal sealed class ParsedModelMeta
{
    public string Guid { get; set; } = string.Empty;
    public bool IsAuthoredHumanoid { get; set; }
    public List<(string Name, string ParentName)> Skeleton { get; } = new();
    public float GlobalScale { get; set; } = 1f;
    public bool UseFileUnits { get; set; } = true;
    public bool UseFileScale { get; set; } = true;
    public Dictionary<long, string> FileIdToRecycleName { get; } = new();
    public List<(int ClassId, long FileId, string Name)> InternalIdToNameTable { get; } = new();
    public Dictionary<string, ExternalObjectRef> ExternalObjects { get; } = new(StringComparer.Ordinal);
    public List<(string BoneName, string HumanName)> HumanBones { get; } = new();
}

internal readonly record struct ExternalObjectRef(long FileId, string Guid, int Type);





internal static class ModelMetaParser
{
    internal static ParsedModelMeta ParseFile(string metaFilePath)
    {
        if (string.IsNullOrEmpty(metaFilePath) || !File.Exists(metaFilePath))
            return new ParsedModelMeta();

        return Parse(File.ReadAllText(metaFilePath));
    }

    internal static ParsedModelMeta Parse(string yamlContent)
    {
        var result = new ParsedModelMeta();
        if (string.IsNullOrWhiteSpace(yamlContent))
            return result;

        try
        {
            var yaml = new YamlStream();
            using var reader = new StringReader(yamlContent);
            yaml.Load(reader);
            if (yaml.Documents.Count == 0 || yaml.Documents[0].RootNode is not YamlMappingNode root)
                return result;

            YamlMappingNode? importerNode = GetMapping(root, "ModelImporter") ?? root;
            result.Guid = GetScalar(root, "guid") ?? string.Empty;
            result.IsAuthoredHumanoid = GetScalar(importerNode, "animationType") == "3" &&
                GetScalar(importerNode, "avatarSetup") == "1";
            if (GetMapping(importerNode, "humanDescription") is YamlMappingNode description &&
                GetNode(description, "skeleton") is YamlSequenceNode skeleton)
            {
                foreach (var item in skeleton.Children)
                {
                    if (item is not YamlMappingNode entry || GetScalar(entry, "name") is not string name ||
                        GetScalar(entry, "parentName") is not string parentName)
                    {
                        result.IsAuthoredHumanoid = false;
                        break;
                    }
                    result.Skeleton.Add((name, parentName));
                }
            }
            ReadScaleProperties(importerNode, result);

            if (GetMapping(importerNode, "meshes") is YamlMappingNode meshesNode)
            {
                ReadScaleProperties(meshesNode, result);
            }

            if (GetMapping(importerNode, "fileIDToRecycleName") is YamlMappingNode recycleMap)
            {
                foreach (var entry in recycleMap.Children)
                {
                    if (entry.Key is YamlScalarNode keyScalar &&
                        entry.Value is YamlScalarNode valScalar &&
                        long.TryParse(keyScalar.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long fileId) &&
                        fileId != 0)
                    {
                        result.FileIdToRecycleName[fileId] = valScalar.Value ?? string.Empty;
                    }
                }
            }

            if (GetNode(importerNode, "internalIDToNameTable") is YamlSequenceNode internalIdSeq)
            {
                foreach (var item in internalIdSeq.Children)
                {
                    if (item is not YamlMappingNode itemMap) continue;
                    var firstMap = GetMapping(itemMap, "first");
                    string? name = GetScalar(itemMap, "second");
                    if (firstMap == null || string.IsNullOrEmpty(name)) continue;
                    foreach (var pair in firstMap.Children)
                    {
                        if (pair.Key is YamlScalarNode classScalar &&
                            pair.Value is YamlScalarNode fileIdScalar &&
                            int.TryParse(classScalar.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int classId) &&
                            long.TryParse(fileIdScalar.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long fileId) &&
                            fileId != 0)
                        {
                            result.InternalIdToNameTable.Add((classId, fileId, name));
                        }
                    }
                }
            }

            if (GetNode(importerNode, "externalObjects") is YamlSequenceNode externalSeq)
            {
                foreach (var item in externalSeq.Children)
                {
                    if (item is not YamlMappingNode itemMap) continue;
                    var firstMap = GetMapping(itemMap, "first");
                    var secondMap = GetMapping(itemMap, "second");
                    if (firstMap == null || secondMap == null) continue;

                    string? name = GetScalar(firstMap, "name");
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    long fileId = 0;
                    if (GetScalar(secondMap, "fileID") is string fidStr)
                        long.TryParse(fidStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out fileId);

                    string guid = GetScalar(secondMap, "guid") ?? string.Empty;
                    int type = 0;
                    if (GetScalar(secondMap, "type") is string typeStr)
                        int.TryParse(typeStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out type);

                    result.ExternalObjects[name] = new ExternalObjectRef(fileId, guid, type);
                }
            }
            else if (GetMapping(importerNode, "externalObjects") is YamlMappingNode externalMap)
            {

                foreach (var entry in externalMap.Children)
                {
                    if (entry.Key is YamlMappingNode firstMap && entry.Value is YamlMappingNode secondMap)
                    {
                        string? name = GetScalar(firstMap, "name");
                        if (string.IsNullOrWhiteSpace(name)) continue;

                        long fileId = 0;
                        if (GetScalar(secondMap, "fileID") is string fidStr)
                            long.TryParse(fidStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out fileId);

                        string guid = GetScalar(secondMap, "guid") ?? string.Empty;
                        int type = 0;
                        if (GetScalar(secondMap, "type") is string typeStr)
                            int.TryParse(typeStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out type);

                        result.ExternalObjects[name] = new ExternalObjectRef(fileId, guid, type);
                    }
                }
            }

            if (GetMapping(importerNode, "humanDescription") is YamlMappingNode humanDesc &&
                GetNode(humanDesc, "human") is YamlSequenceNode humanSeq)
            {
                foreach (var item in humanSeq.Children)
                {
                    if (item is not YamlMappingNode boneMap) continue;
                    string? boneName = GetScalar(boneMap, "boneName");
                    string? humanName = GetScalar(boneMap, "humanName");
                    if (!string.IsNullOrWhiteSpace(boneName) && !string.IsNullOrWhiteSpace(humanName))
                    {
                        result.HumanBones.Add((boneName.Trim(), humanName.Trim()));
                    }
                }
            }
        }
        catch (Exception)
        {
            result.IsAuthoredHumanoid = false;
            result.Skeleton.Clear();

            ParseFallbackLines(yamlContent, result);
        }

        return result;
    }

    private static void ReadScaleProperties(YamlMappingNode node, ParsedModelMeta result)
    {
        string? globalScaleStr = GetScalar(node, "globalScale") ?? GetScalar(node, "m_ScaleFactor");
        if (globalScaleStr != null &&
            float.TryParse(globalScaleStr, NumberStyles.Float, CultureInfo.InvariantCulture, out float gs))
        {
            result.GlobalScale = gs;
        }

        string? useFileUnitsStr = GetScalar(node, "useFileUnits") ?? GetScalar(node, "m_UseFileUnits");
        if (useFileUnitsStr != null)
        {
            result.UseFileUnits = useFileUnitsStr == "1" || useFileUnitsStr.Equals("true", StringComparison.OrdinalIgnoreCase);
        }

        string? useFileScaleStr = GetScalar(node, "useFileScale") ?? GetScalar(node, "m_UseFileScale");
        if (useFileScaleStr != null)
        {
            result.UseFileScale = useFileScaleStr == "1" || useFileScaleStr.Equals("true", StringComparison.OrdinalIgnoreCase);
        }
    }

    private static YamlNode? GetNode(YamlMappingNode map, string key)
    {
        return map.Children.TryGetValue(new YamlScalarNode(key), out YamlNode? val) ? val : null;
    }

    private static YamlMappingNode? GetMapping(YamlMappingNode map, string key)
    {
        return GetNode(map, key) as YamlMappingNode;
    }

    private static string? GetScalar(YamlMappingNode map, string key)
    {
        return (GetNode(map, key) as YamlScalarNode)?.Value;
    }

    private static void ParseFallbackLines(string yamlContent, ParsedModelMeta result)
    {
        int section = -1;
        string boneName = string.Empty;
        string humanName = string.Empty;
        int pendingClassId = 0;
        long pendingFileId = 0;
        using var reader = new StringReader(yamlContent);
        string? line;
        while ((line = reader.ReadLine()) != null)
        {
            string trimmed = line.Trim();
            if (trimmed.StartsWith("globalScale:", StringComparison.Ordinal) || trimmed.StartsWith("m_ScaleFactor:", StringComparison.Ordinal))
            {
                if (float.TryParse(trimmed.Split(':', 2)[1].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float gs))
                    result.GlobalScale = gs;
                continue;
            }
            if (trimmed.StartsWith("useFileUnits:", StringComparison.Ordinal) || trimmed.StartsWith("m_UseFileUnits:", StringComparison.Ordinal))
            {
                string v = trimmed.Split(':', 2)[1].Trim();
                result.UseFileUnits = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (trimmed.StartsWith("useFileScale:", StringComparison.Ordinal) || trimmed.StartsWith("m_UseFileScale:", StringComparison.Ordinal))
            {
                string v = trimmed.Split(':', 2)[1].Trim();
                result.UseFileScale = v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase);
                continue;
            }
            if (line.StartsWith("  fileIDToRecycleName:", StringComparison.Ordinal)) { section = 1; continue; }
            if (line.StartsWith("  internalIDToNameTable:", StringComparison.Ordinal)) { section = 2; pendingClassId = 0; pendingFileId = 0; continue; }
            if (line.StartsWith("  humanDescription:", StringComparison.Ordinal)) { section = 0; continue; }
            if (line.StartsWith("  ", StringComparison.Ordinal) && !line.StartsWith("    ", StringComparison.Ordinal) && !line.StartsWith("  -", StringComparison.Ordinal))
            {
                section = -1;
                pendingClassId = 0;
                pendingFileId = 0;
                continue;
            }
            if (section == 1 && line.StartsWith("    ", StringComparison.Ordinal) && line.Contains(':'))
            {
                string[] parts = line.Split(':', 2);
                if (long.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long fid) && fid != 0)
                    result.FileIdToRecycleName[fid] = parts[1].Trim();
            }
            else if (section == 2)
            {
                if (line.StartsWith("  - first:", StringComparison.Ordinal))
                {
                    pendingClassId = 0;
                    pendingFileId = 0;
                }
                else if (line.StartsWith("      ", StringComparison.Ordinal) && trimmed.Contains(':'))
                {
                    string[] parts = trimmed.Split(':', 2);
                    if (int.TryParse(parts[0].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int cid) &&
                        long.TryParse(parts[1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long fid) &&
                        fid != 0)
                    {
                        pendingClassId = cid;
                        pendingFileId = fid;
                    }
                }
                else if (line.StartsWith("    second:", StringComparison.Ordinal))
                {
                    string name = line.Split(':', 2)[1].Trim();
                    if (pendingFileId != 0 && !string.IsNullOrEmpty(name))
                        result.InternalIdToNameTable.Add((pendingClassId, pendingFileId, name));
                    pendingClassId = 0;
                    pendingFileId = 0;
                }
            }
            else if (section == 0)
            {
                if (line.StartsWith("    - boneName:", StringComparison.Ordinal))
                    boneName = line.Split(':', 2)[1].Trim();
                else if (line.StartsWith("      humanName:", StringComparison.Ordinal))
                    humanName = line.Split(':', 2)[1].Trim();
                if (boneName.Length > 0 && humanName.Length > 0)
                {
                    result.HumanBones.Add((boneName, humanName));
                    boneName = string.Empty;
                    humanName = string.Empty;
                }
            }
        }
    }
}
