#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using YamlDotNet.Core;
using YamlDotNet.RepresentationModel;

namespace UnityPackageImporter.Models;

internal sealed record VrcFxMenuTarget(AvatarParameterId Parameter, AvatarParameterType Type, int Value);

internal sealed class VrcFxPlan
{
    internal AvatarWardrobeGraph? Graph { get; init; }
    internal IReadOnlyList<InitialAppearanceDiagnostic> Diagnostics { get; init; } = Array.Empty<InitialAppearanceDiagnostic>();
    internal IReadOnlyList<string> CompiledLayers { get; init; } = Array.Empty<string>();
    internal IReadOnlySet<AvatarParameterId> ControlledParameters { get; init; } = new HashSet<AvatarParameterId>();
    internal bool CanBuild => Graph != null && CompiledLayers.Count > 0;

    internal VrcFxMenuTarget? ResolveMenuToggle(VrcMenuControl control)
    {
        if (Graph == null || control == null || !control.IsToggle || string.IsNullOrEmpty(control.ParameterName)) return null;
        var id = VrcFxLayerCompiler.Parameter(Graph.Parameters.Avatar, control.ParameterName);
        if (!ControlledParameters.Contains(id) || !Graph.Parameters.Definitions.TryGetValue(id, out var definition)) return null;
        if (!float.IsFinite(control.Value) || control.Value != MathF.Truncate(control.Value)) return null;
        int value = (int)control.Value;
        return definition.Type switch
        {
            AvatarParameterType.Bool when value == 1 => new(id, AvatarParameterType.Bool, 1),
            AvatarParameterType.Int when value > 0 && value <= 255 => new(id, AvatarParameterType.Int, value),
            _ => null
        };
    }
}

internal static class VrcFxLayerCompiler
{
    private const int IfMode = 1, IfNotMode = 2, GreaterMode = 3, LessMode = 4, EqualsMode = 6, NotEqualMode = 7;
    private sealed record Document(long Id, int ClassId, YamlMappingNode Body);
    private sealed record Condition(int Mode, string Parameter, double Threshold);
    private sealed record Transition(long Destination, IReadOnlyList<Condition> Conditions, bool Exits, bool Muted);

    internal static AvatarParameterId Parameter(string avatar, string name) => new(avatar, "vrc", name);

    internal static VrcFxPlan Compile(string controllerYaml, AvatarAnimationScope scope,
        IReadOnlyDictionary<string, VrcParameter> expressionParameters,
        Func<string, long, UnityStaticClipResult?> clipResolver, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(expressionParameters);
        ArgumentNullException.ThrowIfNull(clipResolver);
        token.ThrowIfCancellationRequested();
        var diagnostics = new List<InitialAppearanceDiagnostic>();
        void Report(string code, string message, InitialAppearanceSeverity severity = InitialAppearanceSeverity.Warning) =>
            diagnostics.Add(new(severity, "FX_" + code, message, scope.AvatarRootId));

        Dictionary<long, Document> documents;
        try { documents = Read(controllerYaml, token); }
        catch (Exception exception) when (exception is YamlException or InvalidDataException or FormatException or OverflowException)
        {
            Report("YAML", "The FX Animator controller cannot be read: " + exception.Message, InitialAppearanceSeverity.Error);
            return new() { Diagnostics = diagnostics.AsReadOnly() };
        }
        var controllers = documents.Values.Where(item => item.ClassId == 91).ToArray();
        if (controllers.Length != 1)
        {
            Report("CONTROLLER", "The FX asset must contain exactly one AnimatorController.", InitialAppearanceSeverity.Error);
            return new() { Diagnostics = diagnostics.AsReadOnly() };
        }

        var controllerTypes = new Dictionary<string, AvatarParameterType>(StringComparer.Ordinal);
        foreach (var node in Sequence(controllers[0].Body, "m_AnimatorParameters").OfType<YamlMappingNode>())
        {
            string name = Text(node, "m_Name");
            AvatarParameterType? type = Text(node, "m_Type") switch { "1" => AvatarParameterType.Float, "3" => AvatarParameterType.Int, "4" => AvatarParameterType.Bool, _ => null };
            if (name.Length == 0 || type == null || !controllerTypes.TryAdd(name, type.Value))
                Report("PARAMETER", "Animator parameter '" + name + "' has a missing, duplicate or unsupported type; layers using it are not compiled.");
        }

        string avatar = scope.AvatarRootId.ToString(CultureInfo.InvariantCulture);
        var declarations = new List<AvatarParameterDeclaration>();
        var userParameters = new Dictionary<string, AvatarParameterType>(StringComparer.Ordinal);
        foreach (var (name, parameter) in expressionParameters)
        {
            var type = parameter.ValueType switch { 0 => AvatarParameterType.Int, 1 => AvatarParameterType.Float, 2 => AvatarParameterType.Bool, _ => (AvatarParameterType?)null };
            if (type == null) { Report("PARAMETER", "Expression parameter '" + name + "' has an unknown value type."); continue; }
            if (controllerTypes.TryGetValue(name, out var declared) &&
                declared != type &&
                !(type == AvatarParameterType.Bool && declared == AvatarParameterType.Float))
            {
                Report("PARAMETER_TYPE", "Expression parameter '" + name + "' is " + type + " but the FX controller declares " + declared + "; layers using it are not compiled.");
                continue;
            }
            double defaultValue = type == AvatarParameterType.Bool ? (parameter.DefaultValue != 0 ? 1 : 0) :
                type == AvatarParameterType.Int ? Math.Clamp(Math.Round(parameter.DefaultValue), 0, 255) : parameter.DefaultValue;
            userParameters[name] = type.Value;
            declarations.Add(new(Parameter(avatar, name), type.Value, defaultValue, parameter.Saved, parameter.Synced, "VRCExpressionParameters"));
        }

        var rules = new List<AvatarWardrobeRule>();
        var baselines = new Dictionary<AvatarPropertyKey, InitialAppearanceWrite>();
        var compiled = new List<string>();
        int layerIndex = -1;
        foreach (var layer in Sequence(controllers[0].Body, "m_AnimatorLayers").OfType<YamlMappingNode>())
        {
            token.ThrowIfCancellationRequested();
            layerIndex++;
            string layerName = Text(layer, "m_Name");
            string label = "FX layer '" + layerName + "'";
            if (layerIndex > 0 && Text(layer, "m_DefaultWeight") == "0")
            {
                Report("LAYER_WEIGHT_ZERO", label + " has default weight 0 and is not compiled.", InitialAppearanceSeverity.Info);
                continue;
            }
            if (Text(layer, "m_BlendingMode") is not ("" or "0") || Text(layer, "m_SyncedLayerIndex") is not ("" or "-1"))
            {
                Report("LAYER_UNSUPPORTED", label + " uses additive blending or a synced layer; it is not compiled.");
                continue;
            }
            var layerRules = CompileLayer(layer, label, layerIndex, documents, scope, userParameters, controllerTypes, avatar,
                clipResolver, Report, token);
            if (layerRules == null) continue;
            bool complete = true;
            foreach (var rule in layerRules)
            {
                var key = AvatarPropertyKey.Of(rule.Write);
                if (baselines.ContainsKey(key)) continue;
                var baseline = scope.Baseline(rule.Write);
                if (baseline == null)
                {
                    Report("BASELINE", label + " animates " + key.Effect + " '" + key.Property + "' on " + key.TargetId + " without an authored baseline; the layer is not compiled.");
                    complete = false;
                    break;
                }
                baselines.Add(key, baseline);
            }
            if (!complete) continue;
            rules.AddRange(layerRules);
            compiled.Add(layerName);
        }

        if (rules.Count == 0) return new() { Diagnostics = diagnostics.AsReadOnly() };
        try
        {
            var catalog = new AvatarParameterCatalog(avatar, declarations, token: token);
            var graph = new AvatarWardrobeGraph(catalog, baselines.Values, rules, token);
            Report("COMPILED", "Compiled " + compiled.Count + " FX toggle layers into " + rules.Count + " parameter rules over " +
                baselines.Count + " properties. Inactive empty states write no value; the last active layer wins.", InitialAppearanceSeverity.Info);
            var controlled = rules.SelectMany(rule => rule.Conditions).OfType<AvatarParameterCondition>().Select(condition => condition.Parameter).ToHashSet();
            return new() { Graph = graph, CompiledLayers = compiled.AsReadOnly(), ControlledParameters = controlled, Diagnostics = diagnostics.AsReadOnly() };
        }
        catch (InvalidDataException exception)
        {
            Report("GRAPH", "FX toggle rules cannot form a parameter graph: " + exception.Message, InitialAppearanceSeverity.Error);
            return new() { Diagnostics = diagnostics.AsReadOnly() };
        }
    }

    private static List<AvatarWardrobeRule>? CompileLayer(YamlMappingNode layer, string label, int layerIndex,
        Dictionary<long, Document> documents, AvatarAnimationScope scope, Dictionary<string, AvatarParameterType> userParameters,
        Dictionary<string, AvatarParameterType> controllerTypes, string avatar,
        Func<string, long, UnityStaticClipResult?> clipResolver, Action<string, string, InitialAppearanceSeverity> report,
        CancellationToken token)
    {
        void Unsupported(string reason) => report("LAYER_UNSUPPORTED", label + " " + reason + "; it is not compiled.", InitialAppearanceSeverity.Warning);
        if (!documents.TryGetValue(Reference(Get(layer, "m_StateMachine")), out var machine) || machine.ClassId != 1107)
        { Unsupported("has no state machine"); return null; }
        if (Sequence(machine.Body, "m_ChildStateMachines").Any())
        { Unsupported("uses sub-state machines"); return null; }

        var states = new Dictionary<long, Document>();
        foreach (var child in Sequence(machine.Body, "m_ChildStates").OfType<YamlMappingNode>())
        {
            long id = Reference(Get(child, "m_State"));
            if (!documents.TryGetValue(id, out var state) || state.ClassId != 1102 || !states.TryAdd(id, state))
            { Unsupported("has a missing or duplicate state"); return null; }
        }
        if (states.Count == 0) { report("LAYER_EMPTY", label + " has no states.", InitialAppearanceSeverity.Info); return null; }

        Transition? ReadTransition(long id)
        {
            if (!documents.TryGetValue(id, out var item) || item.ClassId != 1101) return null;
            var conditions = new List<Condition>();
            foreach (var node in Sequence(item.Body, "m_Conditions").OfType<YamlMappingNode>())
            {
                if (!int.TryParse(Text(node, "m_ConditionMode"), NumberStyles.Integer, CultureInfo.InvariantCulture, out int mode) ||
                    !double.TryParse(Text(node, "m_EventTreshold"), NumberStyles.Float, CultureInfo.InvariantCulture, out double threshold))
                    return null;
                conditions.Add(new(mode, Text(node, "m_ConditionEvent"), threshold));
            }
            return new(Reference(Get(item.Body, "m_DstState")), conditions,
                Text(item.Body, "m_IsExit") == "1" || Reference(Get(item.Body, "m_DstStateMachine")) != 0, Text(item.Body, "m_Mute") == "1");
        }

        var outgoing = new Dictionary<long, List<Transition>>();
        foreach (var (id, state) in states)
        {
            var list = new List<Transition>();
            foreach (long transitionId in Sequence(state.Body, "m_Transitions").Select(Reference))
            {
                var transition = ReadTransition(transitionId);
                if (transition == null) { Unsupported("has a malformed transition"); return null; }
                if (!transition.Muted) list.Add(transition);
            }
            outgoing[id] = list;
        }
        var any = new List<Transition>();
        foreach (long transitionId in Sequence(machine.Body, "m_AnyStateTransitions").Select(Reference))
        {
            var transition = ReadTransition(transitionId);
            if (transition == null) { Unsupported("has a malformed Any State transition"); return null; }
            if (!transition.Muted) any.Add(transition);
        }
        if (outgoing.Values.SelectMany(item => item).Concat(any).Any(item => item.Exits || !states.ContainsKey(item.Destination)))
        { Unsupported("has exit or cross-machine transitions"); return null; }

        var referenced = outgoing.Values.SelectMany(item => item).Concat(any).SelectMany(item => item.Conditions).Select(item => item.Parameter).Distinct().ToArray();
        var runtimeInputs = referenced.Where(name => !userParameters.ContainsKey(name)).ToArray();
        if (runtimeInputs.Length > 0)
        {
            report("LAYER_RUNTIME_INPUT", label + " depends on VRChat runtime inputs (" + string.Join(", ", runtimeInputs) +
                ") that have no Resonite source; it is not compiled.", InitialAppearanceSeverity.Info);
            return null;
        }

        foreach (var state in states.Values)
        {
            if (Sequence(state.Body, "m_StateMachineBehaviours").Any()) { Unsupported("has state behaviours (" + Text(state.Body, "m_Name") + ")"); return null; }
            if (Text(state.Body, "m_WriteDefaultValues") != "1") { Unsupported("has a Write Defaults off state (" + Text(state.Body, "m_Name") + ")"); return null; }
        }
        if (states.Values.Any(state => Text(state.Body, "m_TimeParameterActive") == "1"))
        {
            report("LAYER_MOTION_TIME", label + " is a motion-time slider; radial puppets have no compiled Resonite control yet.", InitialAppearanceSeverity.Info);
            return null;
        }
        AvatarParameterCondition? ToCondition(Condition condition)
        {
            var type = userParameters[condition.Parameter];
            var id = Parameter(avatar, condition.Parameter);
            if (type == AvatarParameterType.Bool &&
                controllerTypes.TryGetValue(condition.Parameter, out var ctrlType) &&
                ctrlType == AvatarParameterType.Float)
            {
                if (condition.Mode == GreaterMode && double.IsFinite(condition.Threshold) && condition.Threshold >= 0.0 && condition.Threshold < 1.0)
                    return new(id, AvatarParameterComparison.Equal, 1);
                if (condition.Mode == LessMode && double.IsFinite(condition.Threshold) && condition.Threshold > 0.0 && condition.Threshold <= 1.0)
                    return new(id, AvatarParameterComparison.Equal, 0);
                return null;
            }
            return (type, condition.Mode) switch
            {
                (AvatarParameterType.Bool, IfMode) => new(id, AvatarParameterComparison.Equal, 1),
                (AvatarParameterType.Bool, IfNotMode) => new(id, AvatarParameterComparison.Equal, 0),
                (AvatarParameterType.Int, EqualsMode) when condition.Threshold == Math.Truncate(condition.Threshold) => new(id, AvatarParameterComparison.Equal, condition.Threshold),
                (AvatarParameterType.Int, NotEqualMode) when condition.Threshold == Math.Truncate(condition.Threshold) => new(id, AvatarParameterComparison.NotEqual, condition.Threshold),
                _ => null
            };
        }
        bool Complementary(AvatarParameterCondition a, AvatarParameterCondition b)
        {
            if (a.Parameter != b.Parameter) return false;
            if (userParameters[a.Parameter.Name] == AvatarParameterType.Bool)
                return a.Comparison == AvatarParameterComparison.Equal && b.Comparison == AvatarParameterComparison.Equal && a.Value + b.Value == 1;
            return a.Comparison != b.Comparison && a.Value == b.Value;
        }

        var activation = new Dictionary<long, AvatarParameterCondition>();
        if (any.Count == 0 && states.Count == 2 && outgoing.Values.All(item => item.Count == 1 && item[0].Conditions.Count == 1))
        {
            var ids = states.Keys.ToArray();
            var into = new Dictionary<long, AvatarParameterCondition>();
            foreach (long id in ids)
            {
                var transition = outgoing[id][0];
                var condition = ToCondition(transition.Conditions[0]);
                if (condition == null || transition.Destination == id) { Unsupported("uses an unsupported toggle condition"); return null; }
                into[transition.Destination] = condition;
            }
            if (into.Count != 2 || !Complementary(into[ids[0]], into[ids[1]]))
            { Unsupported("is a two-state layer whose transitions are not exact complements"); return null; }
            foreach (var pair in into) activation[pair.Key] = pair.Value;
        }
        else if (any.Count > 0 && outgoing.Values.All(item => item.Count == 0) && any.All(item => item.Conditions.Count == 1))
        {
            var conditions = new List<AvatarParameterCondition>();
            foreach (var transition in any)
            {
                var condition = ToCondition(transition.Conditions[0]);
                if (condition == null || condition.Comparison != AvatarParameterComparison.Equal || activation.ContainsKey(transition.Destination))
                { Unsupported("has an Any State selector that is not one exact value per state"); return null; }
                if (conditions.Any(item => item.Parameter != condition.Parameter || item.Value == condition.Value))
                { Unsupported("has an Any State selector over several parameters or repeated values"); return null; }
                conditions.Add(condition);
                activation[transition.Destination] = condition;
            }
        }
        else { Unsupported("is not a two-state toggle or an Any State value selector"); return null; }

        var layerRules = new List<AvatarWardrobeRule>();
        bool failed = false;
        foreach (var (id, state) in states)
        {
            token.ThrowIfCancellationRequested();
            var motion = Get(state.Body, "m_Motion") as YamlMappingNode;
            long motionId = Reference(motion);
            string guid = Text(motion, "guid");
            if (motionId == 0 && guid.Trim('0').Length == 0) continue;
            string stateName = Text(state.Body, "m_Name");
            if (guid.Trim('0').Length == 0) { Unsupported("state '" + stateName + "' uses an embedded motion or blend tree"); return null; }
            if (!activation.TryGetValue(id, out var condition)) { Unsupported("state '" + stateName + "' has an animation but no exact entry condition"); return null; }
            var clip = clipResolver(guid, motionId);
            if (clip == null) { Unsupported("state '" + stateName + "' references a clip missing from this package"); return null; }
            if (!clip.CanApply) { Unsupported("state '" + stateName + "' plays an animated or transform clip"); return null; }
            int writeIndex = 0;
            scope.AddClipWrites(clip, scope.AvatarRootId,
                write => layerRules.Add(new(layerIndex.ToString(CultureInfo.InvariantCulture) + "/" + id.ToString(CultureInfo.InvariantCulture) + "/" + writeIndex++, write, new[] { condition })),
                (code, message) => { report("LAYER_" + code, label + " state '" + stateName + "': " + message, InitialAppearanceSeverity.Warning); failed = true; });
            if (failed) return null;
        }
        if (layerRules.Count == 0) report("LAYER_EMPTY", label + " animates nothing.", InitialAppearanceSeverity.Info);
        return layerRules.Count == 0 ? null : layerRules;
    }

    private static Dictionary<long, Document> Read(string yaml, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(yaml)) throw new InvalidDataException("The controller asset is empty.");
        string normalized = Regex.Replace(AvatarPackageIndex.NormalizeDocumentHeaders(yaml), @"(?m)^(---[ \t]+)!u!(\d+)", "$1!<tag:unity3d.com,2011:$2>");
        var stream = new YamlStream();
        stream.Load(new StringReader(normalized));
        var documents = new Dictionary<long, Document>();
        foreach (var document in stream.Documents)
        {
            token.ThrowIfCancellationRequested();
            if (document.RootNode is not YamlMappingNode root || root.Children.Count != 1 || root.Children.First().Value is not YamlMappingNode body) continue;
            string tag = root.Tag.Value ?? "";
            if (!tag.StartsWith("tag:unity3d.com,2011:", StringComparison.Ordinal) ||
                !int.TryParse(tag["tag:unity3d.com,2011:".Length..], NumberStyles.Integer, CultureInfo.InvariantCulture, out int classId) ||
                !long.TryParse(root.Anchor.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ||
                !documents.TryAdd(id, new(id, classId, body)))
                throw new InvalidDataException("Controller document header is malformed or duplicated.");
        }
        return documents;
    }

    private static YamlNode? Get(YamlMappingNode? node, string key) =>
        node != null && node.Children.TryGetValue(new YamlScalarNode(key), out var value) ? value : null;

    private static string Text(YamlMappingNode? node, string key) => Get(node, key) is YamlScalarNode scalar ? scalar.Value ?? "" : "";

    private static IEnumerable<YamlNode> Sequence(YamlMappingNode? node, string key) =>
        Get(node, key) is YamlSequenceNode sequence ? sequence.Children : Enumerable.Empty<YamlNode>();

    private static long Reference(YamlNode? node) =>
        node is YamlMappingNode mapping && long.TryParse(Text(mapping, "fileID"), NumberStyles.Integer, CultureInfo.InvariantCulture, out long id) ? id : 0;
}
