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

    public float NonNegativeFloat(YamlMappingNode? map, float absent, params string[] keys) =>
        Read(map, keys, absent, (string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value) && value >= 0f);

    public float PositiveFloat(YamlMappingNode? map, float absent, params string[] keys) =>
        Read(map, keys, absent, (string text, out float value) =>
            float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value) && float.IsFinite(value) && value > 0f);

    public int Int(YamlMappingNode? map, int absent, params string[] keys) =>
        Read(map, keys, absent, (string text, out int value) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value));

    public int IntInRange(YamlMappingNode? map, int absent, int min, int max, params string[] keys) =>
        Read(map, keys, absent, (string text, out int value) =>
            int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value) && value >= min && value <= max);

    public bool BinaryFlag(YamlMappingNode? map, bool absent, params string[] keys) =>
        Read(map, keys, absent, (string text, out bool value) =>
        {
            if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed) && (parsed == 0 || parsed == 1))
            {
                value = parsed == 1;
                return true;
            }
            value = false;
            return false;
        });

    public UnityPosition Vector3(YamlMappingNode? map, params string[] keys)
    {
        if (Node(map, keys, out string key) is not { } node) return default;
        if (node is not YamlMappingNode vector)
        {
            malformed.Add(key);
            return default;
        }
        return ReadVector3Node(vector, key);
    }

    public (float X, float Y, float Z, float W) Vector4(YamlMappingNode? map, params string[] keys)
    {
        if (Node(map, keys, out string key) is not { } node) return (0f, 0f, 0f, 1f);
        if (node is not YamlMappingNode vector)
        {
            malformed.Add(key);
            return (0f, 0f, 0f, 1f);
        }
        return ReadVector4Node(vector, key);
    }

    public UnityPosition Vector3OrSequence(YamlMappingNode? map, params string[] keys)
    {
        if (Node(map, keys, out string key) is not { } node) return default;
        if (node is YamlMappingNode vector) return ReadVector3Node(vector, key);
        if (node is YamlSequenceNode seq)
        {
            UnityPosition first = default;
            for (int i = 0; i < seq.Children.Count; i++)
            {
                string elemKey = key + "[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                if (seq.Children[i] is not YamlMappingNode item)
                {
                    malformed.Add(elemKey);
                    continue;
                }
                var parsed = ReadVector3Node(item, elemKey);
                if (i == 0) first = parsed;
            }
            return first;
        }
        malformed.Add(key);
        return default;
    }

    public (float X, float Y, float Z, float W) Vector4OrSequence(YamlMappingNode? map, params string[] keys)
    {
        if (Node(map, keys, out string key) is not { } node) return (0f, 0f, 0f, 1f);
        if (node is YamlMappingNode vector) return ReadVector4Node(vector, key);
        if (node is YamlSequenceNode seq)
        {
            var first = (0f, 0f, 0f, 1f);
            for (int i = 0; i < seq.Children.Count; i++)
            {
                string elemKey = key + "[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                if (seq.Children[i] is not YamlMappingNode item)
                {
                    malformed.Add(elemKey);
                    continue;
                }
                var parsed = ReadVector4Node(item, elemKey);
                if (i == 0) first = parsed;
            }
            return first;
        }
        malformed.Add(key);
        return (0f, 0f, 0f, 1f);
    }

    private UnityPosition ReadVector3Node(YamlMappingNode vector, string key)
    {
        int before = malformed.Count;
        var result = new UnityPosition(Float(vector, 0f, "x"), Float(vector, 0f, "y"), Float(vector, 0f, "z"));
        Qualify(before, key);
        return result;
    }

    private (float X, float Y, float Z, float W) ReadVector4Node(YamlMappingNode vector, string key)
    {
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
