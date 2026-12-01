#nullable enable
using System.Collections.Generic;
using System.Globalization;
using YamlDotNet.RepresentationModel;

namespace UnityPackageImporter.Models;

internal sealed class SourceNumberReader
{
    private readonly List<string> malformed = new();

    public IReadOnlyList<string> Malformed => malformed;

    public float Float(YamlMappingNode? map, float absent, params string[] keys) =>
        Read(map, keys, absent, (string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value));

    public int Int(YamlMappingNode? map, int absent, params string[] keys) =>
        Read(map, keys, absent, (string text, out int value) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value));

    public UnityPosition Vector3(YamlMappingNode? map, params string[] keys)
    {
        if (Node(map, keys, out string key) is not { } node) return default;
        if (node is not YamlMappingNode vector)
        {
            malformed.Add(key);
            return default;
        }
        int before = malformed.Count;
        var result = new UnityPosition(Float(vector, 0f, "x"), Float(vector, 0f, "y"), Float(vector, 0f, "z"));
        Qualify(before, key);
        return result;
    }

    public (float X, float Y, float Z, float W) Vector4(YamlMappingNode? map, params string[] keys)
    {
        if (Node(map, keys, out string key) is not { } node) return (0f, 0f, 0f, 1f);
        if (node is not YamlMappingNode vector)
        {
            malformed.Add(key);
            return (0f, 0f, 0f, 1f);
        }
        int before = malformed.Count;
        var result = (Float(vector, 0f, "x"), Float(vector, 0f, "y"), Float(vector, 0f, "z"), Float(vector, 1f, "w"));
        Qualify(before, key);
        return result;
    }

    private void Qualify(int start, string parent)
    {
        for (int index = start; index < malformed.Count; index++)
            malformed[index] = parent + "." + malformed[index];
    }

    private delegate bool Parser<T>(string text, out T value);

    private T Read<T>(YamlMappingNode? map, string[] keys, T absent, Parser<T> parse)
    {
        if (Node(map, keys, out string key) is not { } node) return absent;
        if (node is YamlScalarNode scalar && parse(scalar.Value ?? "", out T value)) return value;
        malformed.Add(key);
        return absent;
    }

    private static YamlNode? Node(YamlMappingNode? map, string[] keys, out string key)
    {
        key = keys.Length > 0 ? keys[0] : "";
        if (map == null) return null;
        foreach (string candidate in keys)
        {
            if (map.Children.TryGetValue(new YamlScalarNode(candidate), out var node))
            {
                key = candidate;
                return node;
            }
        }
        return null;
    }
}
