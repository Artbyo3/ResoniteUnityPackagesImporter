using System.Globalization;
using System.Text;
using UnityPackageImporter.Models;

internal static class VrcFxLayerCompilerTests
{
    private const string Avatar = "1";

    private sealed record State(long Id, string Name, string ClipGuid = "", bool WriteDefaults = true, bool MotionTime = false, bool Behaviour = false);
    private sealed record Transition(long Id, long From, long To, int Mode, string Parameter, double Threshold);
    private sealed record Layer(string Name, long Machine, long Default, State[] States, Transition[] Transitions, Transition[] Any, string Weight = "1");

    private static string Scene() =>
        "--- !u!1 &1\nGameObject:\n  m_Name: Avatar\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 101}\n" +
        "--- !u!4 &101\nTransform:\n  m_GameObject: {fileID: 1}\n  m_Father: {fileID: 0}\n  m_Children:\n  - {fileID: 102}\n  - {fileID: 103}\n" +
        "--- !u!1 &2\nGameObject:\n  m_Name: Jacket\n  m_IsActive: 0\n  m_Component:\n  - component: {fileID: 102}\n" +
        "--- !u!4 &102\nTransform:\n  m_GameObject: {fileID: 2}\n  m_Father: {fileID: 101}\n  m_Children: []\n" +
        "--- !u!1 &3\nGameObject:\n  m_Name: Body\n  m_IsActive: 1\n  m_Component:\n  - component: {fileID: 103}\n  - component: {fileID: 300}\n" +
        "--- !u!4 &103\nTransform:\n  m_GameObject: {fileID: 3}\n  m_Father: {fileID: 101}\n  m_Children: []\n" +
        "--- !u!137 &300\nSkinnedMeshRenderer:\n  m_GameObject: {fileID: 3}\n";

    private static InitialAppearanceContext Context() => new()
    {
        AvatarRootId = 1,
        Renderers = new Dictionary<long, InitialAppearanceRenderer>
        {
            [300] = new(3, new Dictionary<string, float> { ["heart"] = 0, ["kirakira"] = 0, ["shrink"] = 0 }, Array.Empty<InitialAppearanceMaterial>())
        }
    };

    private static string Clip(params (string Path, int Class, string Attribute, float Value)[] curves)
    {
        var text = new StringBuilder("--- !u!74 &7400000\nAnimationClip:\n  m_FloatCurves:\n");
        foreach (var curve in curves)
            text.Append("  - path: ").Append(curve.Path).Append("\n    classID: ").Append(curve.Class)
                .Append("\n    attribute: ").Append(curve.Attribute).Append("\n    script: {fileID: 0}\n    curve:\n      m_Curve: [{time: 0, value: ")
                .Append(curve.Value.ToString(CultureInfo.InvariantCulture)).Append("}]\n");
        return text.ToString();
    }

    private static readonly Dictionary<string, string> Clips = new()
    {
        ["11111111111111111111111111111111"] = Clip(("Jacket", 1, "m_IsActive", 1), ("Body", 137, "blendShape.shrink", 100)),
        ["22222222222222222222222222222222"] = Clip(("Body", 137, "blendShape.heart", 100), ("Body", 137, "blendShape.kirakira", 0)),
        ["33333333333333333333333333333333"] = Clip(("Body", 137, "blendShape.heart", 0), ("Body", 137, "blendShape.kirakira", 100)),
        ["44444444444444444444444444444444"] = Clip(("Missing", 1, "m_IsActive", 1))
    };

    private static UnityStaticClipResult? Resolve(string guid, long fileId) =>
        Clips.TryGetValue(guid, out var yaml) ? UnityStaticAnimationClip.Parse(yaml, fileId) : null;

    private static string Controller((string Name, int Type)[] parameters, params Layer[] layers)
    {
        var text = new StringBuilder("--- !u!91 &9100000\nAnimatorController:\n  m_Name: FX\n  m_AnimatorParameters:\n");
        foreach (var parameter in parameters)
            text.Append("  - m_Name: ").Append(parameter.Name).Append("\n    m_Type: ").Append(parameter.Type)
                .Append("\n    m_DefaultFloat: 0\n    m_DefaultInt: 0\n    m_DefaultBool: 0\n");
        text.Append("  m_AnimatorLayers:\n");
        foreach (var layer in layers)
            text.Append("  - serializedVersion: 5\n    m_Name: ").Append(layer.Name).Append("\n    m_StateMachine: {fileID: ").Append(layer.Machine)
                .Append("}\n    m_BlendingMode: 0\n    m_SyncedLayerIndex: -1\n    m_DefaultWeight: ").Append(layer.Weight).Append('\n');
        foreach (var layer in layers)
        {
            text.Append("--- !u!1107 &").Append(layer.Machine).Append("\nAnimatorStateMachine:\n  m_Name: ").Append(layer.Name).Append("\n  m_ChildStates:\n");
            foreach (var state in layer.States) text.Append("  - serializedVersion: 1\n    m_State: {fileID: ").Append(state.Id).Append("}\n");
            text.Append("  m_ChildStateMachines: []\n  m_AnyStateTransitions:");
            text.Append(layer.Any.Length == 0 ? " []\n" : "\n");
            foreach (var transition in layer.Any) text.Append("  - {fileID: ").Append(transition.Id).Append("}\n");
            text.Append("  m_DefaultState: {fileID: ").Append(layer.Default).Append("}\n");
            foreach (var state in layer.States)
            {
                var outgoing = layer.Transitions.Where(item => item.From == state.Id).ToArray();
                text.Append("--- !u!1102 &").Append(state.Id).Append("\nAnimatorState:\n  m_Name: ").Append(state.Name).Append("\n  m_Transitions:");
                text.Append(outgoing.Length == 0 ? " []\n" : "\n");
                foreach (var transition in outgoing) text.Append("  - {fileID: ").Append(transition.Id).Append("}\n");
                text.Append("  m_StateMachineBehaviours:").Append(state.Behaviour ? "\n  - {fileID: 5}\n" : " []\n");
                text.Append("  m_WriteDefaultValues: ").Append(state.WriteDefaults ? 1 : 0).Append('\n');
                text.Append("  m_TimeParameterActive: ").Append(state.MotionTime ? 1 : 0).Append('\n');
                text.Append("  m_Motion: ").Append(state.ClipGuid.Length == 0 ? "{fileID: 0}" : "{fileID: 7400000, guid: " + state.ClipGuid + ", type: 2}").Append('\n');
            }
            foreach (var transition in layer.Transitions.Concat(layer.Any))
                text.Append("--- !u!1101 &").Append(transition.Id).Append("\nAnimatorStateTransition:\n  m_Conditions:\n  - m_ConditionMode: ")
                    .Append(transition.Mode).Append("\n    m_ConditionEvent: ").Append(transition.Parameter).Append("\n    m_EventTreshold: ")
                    .Append(transition.Threshold.ToString(CultureInfo.InvariantCulture)).Append("\n  m_DstStateMachine: {fileID: 0}\n  m_DstState: {fileID: ")
                    .Append(transition.To).Append("}\n  m_Mute: 0\n  m_IsExit: 0\n  m_HasExitTime: 0\n");
        }
        return text.ToString();
    }

    private static Layer BoolToggle(string name, long baseId, string parameter, string onClip, bool clipOnOffState = false) => new(
        name, baseId, baseId + 1,
        new[] { new State(baseId + 1, name + "_Off", clipOnOffState ? onClip : ""), new State(baseId + 2, name + "_On", clipOnOffState ? "" : onClip) },
        new[]
        {
            new Transition(baseId + 3, baseId + 1, baseId + 2, 1, parameter, 0),
            new Transition(baseId + 4, baseId + 2, baseId + 1, 2, parameter, 0)
        },
        Array.Empty<Transition>());

    private static Dictionary<string, VrcParameter> Parameters(params (string Name, int Type, float Default)[] items) =>
        items.ToDictionary(item => item.Name, item => new VrcParameter { Name = item.Name, ValueType = item.Type, DefaultValue = item.Default, HasDefaultValue = true }, StringComparer.Ordinal);

    private static AvatarAnimationScope Scope()
    {
        var diagnostics = new List<string>();
        var scope = VrcFuryInitialAppearance.ReadAnimationScope(Scene(), Context(), (code, message, _, severity) =>
        {
            if (severity == InitialAppearanceSeverity.Error) diagnostics.Add(code + ": " + message);
        }, default);
        if (scope == null || diagnostics.Count > 0) throw new InvalidOperationException("Fixture scope failed: " + string.Join("; ", diagnostics));
        return scope;
    }

    private static IReadOnlyDictionary<AvatarPropertyKey, InitialAppearanceWrite> Evaluate(VrcFxPlan plan, params (string Name, double Value)[] values)
    {
        var state = plan.Graph!.Parameters.CreateState()
            .With(values.Select(item => (VrcFxLayerCompiler.Parameter(Avatar, item.Name), item.Value)).ToArray());
        return plan.Graph.Evaluate(state);
    }

    private static string Describe(VrcFxPlan plan) => string.Join("; ", plan.Diagnostics.Select(item => item.Code + ": " + item.Message));

    internal static void Register(Action<string, Action> test, Action<bool, string> check)
    {
        var jacketActive = new AvatarPropertyKey(InitialAppearanceEffect.Active, 2, "m_IsActive");
        var shrink = new AvatarPropertyKey(InitialAppearanceEffect.Shape, 300, "shrink");
        var heart = new AvatarPropertyKey(InitialAppearanceEffect.Shape, 300, "heart");
        var kirakira = new AvatarPropertyKey(InitialAppearanceEffect.Shape, 300, "kirakira");

        test("FX bool toggle layer compiles to a parameter rule that starts from the expression default", () =>
        {
            string fx = Controller(new[] { ("Jacket", 4) }, BoolToggle("Jacket", 1000, "Jacket", "11111111111111111111111111111111"));
            var plan = VrcFxLayerCompiler.Compile(fx, Scope(), Parameters(("Jacket", 2, 1), ("Unused", 2, 0)), Resolve);
            check(plan.CanBuild && plan.CompiledLayers.SequenceEqual(new[] { "Jacket" }), Describe(plan));
            check(plan.ResolveMenuToggle(new VrcMenuControl { Name = "Jacket", Type = 102, ParameterName = "Jacket", Value = 1 }) is { Type: AvatarParameterType.Bool },
                "Bool menu toggle has no exact target.");
            check(plan.ResolveMenuToggle(new VrcMenuControl { Name = "Unused", Type = 102, ParameterName = "Unused", Value = 1 }) == null,
                "A menu toggle bound to a parameter that drives no compiled layer.");
            var initial = Evaluate(plan);
            check(initial[jacketActive].Active && initial[shrink].Weight == 100, "Expression default 1 did not select the On state.");
            var off = Evaluate(plan, ("Jacket", 0));
            check(!off[jacketActive].Active && off[shrink].Weight == 0, "Off state did not restore the authored baseline.");
        });

        test("FX toggle whose animated state is the inverted Off state compiles both directions", () =>
        {
            string fx = Controller(new[] { ("Jacket", 4) }, BoolToggle("Jacket", 1000, "Jacket", "11111111111111111111111111111111", clipOnOffState: true));
            var plan = VrcFxLayerCompiler.Compile(fx, Scope(), Parameters(("Jacket", 2, 1)), Resolve);
            check(plan.CanBuild, Describe(plan));
            check(!Evaluate(plan)[jacketActive].Active, "Parameter true must keep the clip-free state.");
            check(Evaluate(plan, ("Jacket", 0))[jacketActive].Active, "Parameter false must play the Off-state clip.");
        });

        test("FX Any State int selector activates exactly the state whose value matches", () =>
        {
            var layer = new Layer("Costume", 2000, 2001,
                new[] { new State(2001, "Idle"), new State(2002, "Jacket", "11111111111111111111111111111111") },
                Array.Empty<Transition>(),
                new[] { new Transition(2003, 0, 2001, 6, "Costume", 0), new Transition(2004, 0, 2002, 6, "Costume", 1) });
            var plan = VrcFxLayerCompiler.Compile(Controller(new[] { ("Costume", 3) }, layer), Scope(), Parameters(("Costume", 0, 1)), Resolve);
            check(plan.CanBuild, Describe(plan));
            check(Evaluate(plan)[jacketActive].Active, "Default int 1 must select the Jacket state.");
            check(!Evaluate(plan, ("Costume", 0))[jacketActive].Active && !Evaluate(plan, ("Costume", 2))[jacketActive].Active,
                "Values without an animated state must restore the baseline.");
            var menu = plan.ResolveMenuToggle(new VrcMenuControl { Name = "Jacket", Type = 102, ParameterName = "Costume", Value = 1 });
            check(menu != null && menu.Type == AvatarParameterType.Int && menu.Value == 1, "Int menu toggle has no exact target.");
        });

        test("FX layers sharing blendshapes resolve to the last active layer, inactive layers write nothing", () =>
        {
            string fx = Controller(new[] { ("Heart", 4), ("Kira", 4) },
                BoolToggle("Heart", 3000, "Heart", "22222222222222222222222222222222"),
                BoolToggle("Kira", 4000, "Kira", "33333333333333333333333333333333"));
            var plan = VrcFxLayerCompiler.Compile(fx, Scope(), Parameters(("Heart", 2, 0), ("Kira", 2, 0)), Resolve);
            check(plan.CanBuild, Describe(plan));
            var onlyHeart = Evaluate(plan, ("Heart", 1));
            check(onlyHeart[heart].Weight == 100 && onlyHeart[kirakira].Weight == 0, "An inactive later layer overrode the active earlier one.");
            var both = Evaluate(plan, ("Heart", 1), ("Kira", 1));
            check(both[heart].Weight == 0 && both[kirakira].Weight == 100, "The later active layer must win shared properties.");
            var none = Evaluate(plan);
            check(none[heart].Weight == 0 && none[kirakira].Weight == 0, "Baseline lost with both layers off.");
        });

        test("FX layers that cannot be compiled exactly are skipped with a diagnostic, not guessed", () =>
        {
            string onClip = "11111111111111111111111111111111";
            var writeDefaultsOff = BoolToggle("WdOff", 5000, "Jacket", onClip) with
            {
                States = new[] { new State(5001, "WdOff_Off", WriteDefaults: false), new State(5002, "WdOff_On", onClip, WriteDefaults: false) }
            };
            var gesture = new Layer("Gesture", 6000, 6001,
                new[] { new State(6001, "Idle"), new State(6002, "Fist", "22222222222222222222222222222222") },
                Array.Empty<Transition>(), new[] { new Transition(6003, 0, 6001, 6, "GestureLeft", 0), new Transition(6004, 0, 6002, 6, "GestureLeft", 1) });
            var slider = new Layer("Slider", 7000, 7001, new[] { new State(7001, "Size", onClip, MotionTime: true) }, Array.Empty<Transition>(), Array.Empty<Transition>());
            var behaviour = BoolToggle("Tracked", 8000, "Jacket", onClip) with
            {
                States = new[] { new State(8001, "Tracked_Off", Behaviour: true), new State(8002, "Tracked_On", onClip) }
            };
            var missingTarget = BoolToggle("Missing", 9000, "Jacket", "44444444444444444444444444444444");
            string fx = Controller(new[] { ("Jacket", 4), ("GestureLeft", 3), ("Size", 1) }, writeDefaultsOff, gesture, slider, behaviour, missingTarget);
            var plan = VrcFxLayerCompiler.Compile(fx, Scope(), Parameters(("Jacket", 2, 1), ("Size", 1, 0.5f)), Resolve);
            check(!plan.CanBuild && plan.CompiledLayers.Count == 0, "An inexact layer was compiled: " + string.Join(",", plan.CompiledLayers));
            string text = Describe(plan);
            foreach (string expected in new[] { "Write Defaults off", "GestureLeft", "motion-time slider", "state behaviours", "Missing" })
                check(text.Contains(expected, StringComparison.Ordinal), "Missing diagnostic for " + expected + ": " + text);
        });

        test("FX controller and expression parameter type disagreement is reported, not coerced", () =>
        {
            string fx = Controller(new[] { ("Jacket", 3) }, BoolToggle("Jacket", 1000, "Jacket", "11111111111111111111111111111111"));
            var plan = VrcFxLayerCompiler.Compile(fx, Scope(), Parameters(("Jacket", 2, 1)), Resolve);
            check(!plan.CanBuild && plan.Diagnostics.Any(item => item.Code == "FX_PARAMETER_TYPE"), Describe(plan));
        });

        test("FX compiles Bool expression parameters synced as Float controller parameters using Greater/Less thresholds", () =>
        {
            var floatToggle = new Layer("Jacket", 1000, 1001,
                new[] { new State(1001, "Off"), new State(1002, "On", "11111111111111111111111111111111") },
                new[]
                {
                    new Transition(1003, 1001, 1002, 3, "Jacket", 0.5),
                    new Transition(1004, 1002, 1001, 4, "Jacket", 0.5)
                },
                Array.Empty<Transition>());
            var plan = VrcFxLayerCompiler.Compile(Controller(new[] { ("Jacket", 1) }, floatToggle), Scope(), Parameters(("Jacket", 2, 0)), Resolve);
            check(plan.CanBuild && plan.CompiledLayers.SequenceEqual(new[] { "Jacket" }), Describe(plan));
            check(!Evaluate(plan)[jacketActive].Active && Evaluate(plan, ("Jacket", 1))[jacketActive].Active, "Bool-as-Float FX toggle did not evaluate.");

            var badThreshold = new Layer("Bad", 2000, 2001,
                new[] { new State(2001, "Off"), new State(2002, "On", "11111111111111111111111111111111") },
                new[]
                {
                    new Transition(2003, 2001, 2002, 3, "Jacket", 1.5),
                    new Transition(2004, 2002, 2001, 4, "Jacket", 0.5)
                },
                Array.Empty<Transition>());
            var badPlan = VrcFxLayerCompiler.Compile(Controller(new[] { ("Jacket", 1) }, badThreshold), Scope(), Parameters(("Jacket", 2, 0)), Resolve);
            check(!badPlan.CanBuild, "Out-of-range Float threshold for Bool expression parameter must reject.");
        });
    }
}
