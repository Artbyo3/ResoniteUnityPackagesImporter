#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using YamlDotNet.RepresentationModel;

namespace UnityPackageImporter.Models;


internal sealed class UnityMaterialData
{
    public string? Name { get; private set; }
    public string? ShaderGuid { get; private set; }
    public string? RenderType { get; private set; }
    public int RenderQueue { get; private set; } = -1;
    public HashSet<string> Keywords { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, float> Numbers { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, (float r, float g, float b, float a)> Colors { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, (string? guid, float sx, float sy, float ox, float oy)> Textures { get; } = new(StringComparer.Ordinal);

    public float Number(string name, float fallback = 0) => Numbers.TryGetValue(name, out var value) ? value : fallback;
    public bool Enabled(string name) => Number(name) != 0;
    public (float r, float g, float b, float a) Color(string name, (float r, float g, float b, float a) fallback) =>
        Colors.TryGetValue(name, out var value) ? value : fallback;
    public string? Texture(string name) => Textures.TryGetValue(name, out var value) ? value.guid : null;

    internal static bool IsYamlMaterialPath(string? path) =>
        !string.IsNullOrWhiteSpace(path) &&
        string.Equals(Path.GetExtension(path), ".mat", StringComparison.OrdinalIgnoreCase);

    public static UnityMaterialData Parse(string yaml)
    {
        var stream = new YamlStream();
        string normalized = Regex.Replace(yaml,
            @"(?m)^  stringTagMap:[ \t]*\r?\n    :[ \t]*\r?\n(?=  [^ \t\r\n]|\z)",
            "  stringTagMap: {}\n", RegexOptions.CultureInvariant);
        stream.Load(new StringReader(normalized));
        var materialDocs = new List<YamlMappingNode>();
        foreach (var doc in stream.Documents)
        {
            if (Child(doc.RootNode, "Material") is YamlMappingNode docMaterial)
                materialDocs.Add(docMaterial);
        }
        if (materialDocs.Count != 1)
            throw new InvalidDataException("Expected one Unity Material document.");
        var material = materialDocs[0];
        if (Child(material, "stringTagMap") is YamlMappingNode tagMap)
        {
            foreach (var pair in tagMap.Children)
            {
                if (pair.Key is not YamlScalarNode key || string.IsNullOrEmpty(key.Value))
                    throw new InvalidDataException("Material stringTagMap contains an empty or ambiguous key.");
            }
        }
        var data = new UnityMaterialData
        {
            Name = Text(Child(material, "m_Name")),
            ShaderGuid = Text(Child(Child(material, "m_Shader"), "guid")),
            RenderType = Text(Child(Child(material, "stringTagMap"), "RenderType")),
            RenderQueue = (int)Number(Child(material, "m_CustomRenderQueue"), -1)
        };
        var saved = Child(material, "m_SavedProperties");
        foreach (var keyword in (Text(Child(material, "m_ShaderKeywords")) ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries))
            data.Keywords.Add(keyword);
        if (Child(material, "m_ValidKeywords") is YamlSequenceNode keywords)
            foreach (var keyword in keywords)
                if (Text(keyword) is string value) data.Keywords.Add(value);
        foreach (string section in new[] { "m_Floats", "m_Ints" })
            foreach (var property in Properties(Child(saved, section)))
                data.Numbers[property.Key] = Number(property.Value, 0);
        foreach (var property in Properties(Child(saved, "m_Colors")))
        {
            var node = property.Value;

            data.Colors[property.Key] = (
                Number(Child(node, "r"), Number(Child(node, "x"), 0)),
                Number(Child(node, "g"), Number(Child(node, "y"), 0)),
                Number(Child(node, "b"), Number(Child(node, "z"), 0)),
                Number(Child(node, "a"), Number(Child(node, "w"), 0)));
        }
        foreach (var property in Properties(Child(saved, "m_TexEnvs")))
        {
            var node = property.Value;
            var texture = Child(node, "m_Texture");
            var guid = Text(Child(texture, "guid"));
            int texType = (int)Number(Child(texture, "type"), 3);
            if (Number(Child(texture, "fileID"), 0) == 0 || MaterialDependencyDiagnostics.IsBuiltinResource(guid, texType))
                guid = null;
            data.Textures[property.Key] = (guid,
                Number(Child(Child(node, "m_Scale"), "x"), 1),
                Number(Child(Child(node, "m_Scale"), "y"), 1),
                Number(Child(Child(node, "m_Offset"), "x"), 0),
                Number(Child(Child(node, "m_Offset"), "y"), 0));
        }
        return data;
    }

    private static IEnumerable<KeyValuePair<string, YamlNode>> Properties(YamlNode? node)
    {
        if (node is not YamlSequenceNode sequence) yield break;
        foreach (var item in sequence)
            if (item is YamlMappingNode mapping)
                foreach (var pair in mapping.Children)
                    yield return new(Text(pair.Key) ?? throw new InvalidDataException("Material property name is missing."), pair.Value);
    }

    private static YamlNode? Child(YamlNode? node, string key) =>
        node is YamlMappingNode map && map.Children.TryGetValue(new YamlScalarNode(key), out var value) ? value : null;
    private static string? Text(YamlNode? node) => (node as YamlScalarNode)?.Value;
    private static float Number(YamlNode? node, float fallback) =>
        float.TryParse(Text(node), NumberStyles.Float, CultureInfo.InvariantCulture, out float value) && float.IsFinite(value)
            ? value : fallback;
}
