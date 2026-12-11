using System.Collections.Generic;
using System.Text;
using ControllerHandKit.EditorTools;
using Oculus.Interaction;
using Oculus.Interaction.Input.Visuals;
using UnityEditor;
using UnityEngine;

namespace ControllerHandKit.Adapters.Meta.EditorTools
{
    /// <summary>
    /// <b>Tools ▸ Controller Hand Kit ▸ Report Rig Hand Policy.</b> Read-only. Changes nothing.
    ///
    /// WHY AN AUDITOR IS PART OF THE PACKAGE. "Controllers drive white hands" is not one setting —
    /// it is half a dozen invariants spread across a project config, a rig's branch structure, a
    /// locomotor field and two material assignments, and <b>every single one of them fails
    /// silently</b>. A rig that has lost one looks, from outside a headset, exactly like a rig that
    /// has not. This item makes the invisible loud, in one console line per invariant:
    ///
    /// <list type="bullet">
    /// <item><b>Branch policy.</b> Which composite trackers are enabled, which are disabled, and
    /// which interactor branches are pinned by GameObject active state — each held against the
    /// project's declared policy, with the reason printed beside the verdict. ⚠ THE POLICY IS NOT
    /// SYMMETRIC AND MUST NOT BE MADE SO: <c>Hand and No Controller</c> RUNS (it is the only
    /// branch holding hand-grab interactors, so with its tracker off bare hands can poke and can
    /// never grab), while <c>Controller and No Hand</c> and <c>Controller and Hand</c> stay
    /// pinned, because controller-driven hand poses make the hand data report tracked while the
    /// controllers are held and a running gate would then switch controller grabbing off.
    /// ⚠ A tracker's <c>Start</c> switches every dependent OFF and its <c>Update</c> is the only
    /// thing that turns one back on — so a tracker left enabled with a null active state leaves
    /// the rig with NO interactors at all, which reads as "nothing can be grabbed" and is not a
    /// wiring fault.</item>
    /// <item><b>The dual-poke hazard.</b> With controller-driven hand poses ON, the hand branch can
    /// be genuinely "active" at the same time as the controller branch — putting a hand poke
    /// interactor live alongside a controller poke interactor, so one press pokes twice. Reported,
    /// never changed: which one a project wants is a design decision.</item>
    /// <item><b>Locomotion.</b> The locomotor ground-tests once in <c>Start</c> and disables its own
    /// velocity if it finds nothing below, so the room a rig WAKES IN decides whether gravity is
    /// live all session. The disable flag must stay set.</item>
    /// <item><b>Anchors.</b> The anchor names are load-bearing strings across many consumers; a
    /// rename or a reparent fails silently in every one of them.</item>
    /// <item><b>Hands.</b> Which hands are live, which material each draws with, and whether any
    /// still carries a stock pink one.</item>
    /// <item><b>Controller meshes.</b> How many visuals exist and whether anything is suppressing
    /// them.</item>
    /// </list>
    /// </summary>
    public static class MetaRigHandPolicyReporter
    {
        /// <summary>
        /// Anchor names the rig's other consumers resolve BY STRING. Renaming or reparenting one
        /// is a silent break everywhere it is looked up, so the audit only ever checks they are
        /// present — it must never offer to "tidy" them.
        /// </summary>
        private static readonly string[] LoadBearingAnchors =
        {
            "CenterEyeAnchor",
            "LeftHandAnchor",
            "RightHandAnchor",
        };

        [MenuItem(ControllerHandKitMenu.MenuRoot + "Report Rig Hand Policy", false, 61)]
        public static void Report()
        {
            var report = new StringBuilder();
            report.AppendLine("[ControllerHandKit] Rig hand policy — READ ONLY, nothing changed.");

            ReportPoseSource(report);
            ReportBranchPolicy(report);
            ReportPokeHazard(report);
            ReportLocomotion(report);
            ReportAnchors(report);
            ReportHands(report);
            ReportControllerVisuals(report);

            Debug.Log(report.ToString());
        }

        // ── controller-driven hand poses ────────────────────────────────────────

        private static void ReportPoseSource(StringBuilder report)
        {
            report.AppendLine();
            report.AppendLine("POSE SOURCE");

            // Read by SERIALIZED FIELD NAME rather than by referencing the manager's assembly: the
            // kit's Meta adapter is guarded on the interaction SDK alone, and dragging a second
            // package reference in would make the whole adapter skip compiling in a project that
            // has one and not the other — silently, which is the worst of both.
            List<MonoBehaviour> managers = FindByTypeName("OVRManager");

            if (managers.Count == 0)
            {
                report.AppendLine("  no OVRManager in the loaded scenes — either the rig is not " +
                                  "here, or this project drives hands some other way.");
                return;
            }

            foreach (MonoBehaviour manager in managers)
            {
                var so = new SerializedObject(manager);
                SerializedProperty poses = so.FindProperty("controllerDrivenHandPosesType");

                string value = poses == null
                    ? "field not found (SDK version difference)"
                    : DescribePoseType(poses.enumValueIndex);

                report.AppendLine($"  {Path(manager.transform)}  controllerDrivenHandPosesType = {value}");
            }

            report.AppendLine("  ⚠ 'ConformingToController' is the OS route: the runtime itself " +
                              "poses the hand skeleton from the held controller, so nothing in the " +
                              "scene has to animate fingers. Set it to None and the hands go still " +
                              "with no error.");
        }

        private static string DescribePoseType(int index)
        {
            switch (index)
            {
                case 0: return "None (0) — hands are NOT driven by the controllers";
                case 1: return "ConformingToController (1) — the OS poses the hands";
                case 2: return "Natural (2)";
                default: return $"{index}";
            }
        }

        // ── branch policy ───────────────────────────────────────────────────────

        /// <summary>
        /// Composite branch names, and whether this project expects that branch's tracker to be
        /// RUNNING (its gate evaluated every frame) or switched off (the branch pinned by hand).
        ///
        /// WHY A TABLE. Every one of these branches looks interchangeable in the hierarchy, none
        /// of them says what it is for, and the difference between them is the difference between
        /// a rig that can be grabbed with bare hands and one that cannot. The reason column is
        /// printed with the verdict, so the next person to read the report is told WHY before
        /// they are tempted to "tidy" the odd one out.
        /// </summary>
        private static readonly (string Branch, bool TrackerRuns, string Why)[] BranchPolicy =
        {
            ("Hand and No Controller", true,
                "RUNS. This is the ONLY branch holding hand-grab interactors (HandGrab, " +
                "TouchHandGrab, DistanceHandGrab, HandRay, HandGrabUse). Switch its tracker off " +
                "and the branch can never activate, so bare hands can POKE - that interactor is " +
                "on the plain 'Hand' branch, which is why poke kept working - and can never GRAB " +
                "anything, which reads as the instruments having lost their colliders. Its gate " +
                "is AND[HandRef, NOT ControllerRef], so picking the controllers back up switches " +
                "it off again on its own."),

            ("Controller and No Hand", false,
                "PINNED ACTIVE, tracker off. THE PIN IS DELIBERATE AND MUST STAY. This project " +
                "runs OVRManager.controllerDrivenHandPosesType = ConformingToController, which " +
                "makes the hand data report TRACKED while the controllers are held - so this " +
                "branch's own NOT-Hand term is false exactly when the controllers are in use, " +
                "and letting its tracker run would switch controller grabbing OFF the moment a " +
                "controller was picked up."),

            ("Controller and Hand", false,
                "PINNED INACTIVE, tracker off. Left as the rig shipped it: nothing here needs a " +
                "third simultaneous set of interactors, and activating it would put a second " +
                "poke interactor per hand live at once - see POKE INTERACTORS below."),
        };

        private static void ReportBranchPolicy(StringBuilder report)
        {
            report.AppendLine();
            report.AppendLine("BRANCH POLICY (ActiveStateTracker)");

            ActiveStateTracker[] trackers = Object.FindObjectsByType<ActiveStateTracker>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);

            if (trackers.Length == 0)
            {
                report.AppendLine("  none found.");
                return;
            }

            int enabled = 0;
            int disabled = 0;

            foreach (ActiveStateTracker tracker in trackers)
            {
                bool on = tracker.enabled;
                if (on) enabled++; else disabled++;

                var so = new SerializedObject(tracker);
                SerializedProperty state = so.FindProperty("_activeState");
                bool nullState = state != null && state.objectReferenceValue == null;

                report.AppendLine(
                    $"  {(on ? "ENABLED " : "disabled")}  " +
                    $"{(tracker.gameObject.activeInHierarchy ? "active  " : "inactive")}  " +
                    $"{Path(tracker.transform)}" +
                    (nullState ? "   ⚠ _activeState is NULL" : string.Empty));
            }

            report.AppendLine($"  {enabled} enabled, {disabled} disabled.");

            ReportComposites(report, trackers);

            report.AppendLine("  ⚠ A disabled tracker means its branch is PINNED by GameObject " +
                              "active state instead of being chosen at runtime. That is a valid " +
                              "policy and is what a controller-only project usually wants - but it " +
                              "is invisible, so read the active/inactive column above as the real " +
                              "answer to 'which interactors are live'.");
            report.AppendLine("  ⚠ An ENABLED tracker with a null _activeState throws in Update " +
                              "before it can switch any branch on, leaving the rig with ZERO " +
                              "interactors. That reads as 'nothing can be grabbed' and is not a " +
                              "wiring fault - it is usually a domain reload taken mid-play.");
            report.AppendLine("  ⚠ ActiveStateTracker.Start switches its dependents OFF and only " +
                              "Update turns them back on. A tracker that RUNS therefore owns its " +
                              "branch's pin from the first frame: the authored active state of " +
                              "that branch stops meaning anything, and the checkbox on the tracker " +
                              "- not the one on the GameObject - is the thing to read.");
        }

        /// <summary>
        /// Hold the three composite branches up against <see cref="BranchPolicy"/> and say, per
        /// branch, whether this scene matches.
        ///
        /// This exists because "controllers grab but bare hands do not" was ONE checkbox on ONE
        /// component, twice, and was invisible from every other angle: the tools were all wired,
        /// the layer matrix was open, poke worked, and the branch that could not activate simply
        /// sat there looking exactly like the branches that could.
        /// </summary>
        private static void ReportComposites(StringBuilder report, ActiveStateTracker[] trackers)
        {
            report.AppendLine();
            report.AppendLine("  COMPOSITE BRANCH POLICY - the answer to 'can bare hands grab?'");

            foreach ((string branch, bool shouldRun, string why) in BranchPolicy)
            {
                var found = new List<ActiveStateTracker>();
                foreach (ActiveStateTracker tracker in trackers)
                {
                    // Only the trackers filed under ActiveStatesTrackers are policy. The
                    // per-interactor trackers deeper inside a branch inherit the branch's name
                    // through their parent chain and would otherwise be counted as one.
                    if (tracker.gameObject.name != branch) continue;
                    if (tracker.transform.parent == null) continue;
                    if (tracker.transform.parent.name != "ActiveStatesTrackers") continue;
                    found.Add(tracker);
                }

                int running = 0;
                foreach (ActiveStateTracker tracker in found) if (tracker.enabled) running++;

                bool matches = found.Count > 0 &&
                               (shouldRun ? running == found.Count : running == 0);

                report.AppendLine(
                    $"    {(matches ? "as policy  " : "⚠ OFF POLICY")}  '{branch}'  " +
                    $"{found.Count} tracker(s), {running} running - expected " +
                    $"{(shouldRun ? "RUNNING" : "switched off")}");
                report.AppendLine($"      {why}");

                if (found.Count != 2)
                {
                    report.AppendLine("      ⚠ EXPECTED EXACTLY TWO, one per hand. A policy " +
                                      "applied to one hand only is the hardest kind of fault to " +
                                      "see: the rig works, in one hand.");
                }
            }
        }

        // ── the dual-poke hazard ────────────────────────────────────────────────

        private static void ReportPokeHazard(StringBuilder report)
        {
            report.AppendLine();
            report.AppendLine("POKE INTERACTORS");

            List<MonoBehaviour> pokes = FindByTypeName("PokeInteractor");
            var active = new List<MonoBehaviour>();

            foreach (MonoBehaviour poke in pokes)
                if (poke.isActiveAndEnabled) active.Add(poke);

            foreach (MonoBehaviour poke in active)
                report.AppendLine($"  active  {Path(poke.transform)}");

            report.AppendLine($"  {active.Count} active of {pokes.Count} present.");

            if (active.Count > 2)
            {
                report.AppendLine(
                    "  ⚠ MORE THAN ONE POKE INTERACTOR PER HAND IS LIVE. With controller-driven " +
                    "hand poses on, the hand branch can be genuinely 'active' at the same time as " +
                    "the controller branch, so a hand poke interactor runs alongside a controller " +
                    "poke interactor and one press registers twice — on a UI button that is a " +
                    "double click, and on a confirm step it is a step skipped. REPORTED, NOT " +
                    "CHANGED: which of the two a project wants is a design decision, and " +
                    "disabling the wrong one takes poke input away entirely.");
            }
        }

        // ── locomotion ──────────────────────────────────────────────────────────

        private static void ReportLocomotion(StringBuilder report)
        {
            report.AppendLine();
            report.AppendLine("LOCOMOTION");

            List<MonoBehaviour> locomotors = FindByTypeName("FirstPersonLocomotor");

            if (locomotors.Count == 0)
            {
                report.AppendLine("  no locomotor found.");
                return;
            }

            foreach (MonoBehaviour locomotor in locomotors)
            {
                var so = new SerializedObject(locomotor);
                SerializedProperty disabled = so.FindProperty("_velocityDisabled");

                string value = disabled == null ? "field not found"
                    : disabled.boolValue ? "1 (velocity disabled — correct)"
                    : "0  ⚠ VELOCITY LIVE";

                report.AppendLine($"  {Path(locomotor.transform)}  _velocityDisabled = {value}");
            }

            report.AppendLine("  ⚠ The locomotor ground-tests ONCE in Start and switches its own " +
                              "velocity off if it finds nothing below — so the room a rig WAKES IN " +
                              "decides whether gravity is live for the whole session. A rig that " +
                              "wakes on a floor and is not flagged sinks through it later.");
        }

        // ── anchors ─────────────────────────────────────────────────────────────

        private static void ReportAnchors(StringBuilder report)
        {
            report.AppendLine();
            report.AppendLine("ANCHORS (names are load-bearing — never rename or reparent)");

            var byName = new Dictionary<string, int>();
            foreach (Transform t in Object.FindObjectsByType<Transform>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                byName.TryGetValue(t.name, out int count);
                byName[t.name] = count + 1;
            }

            foreach (string anchor in LoadBearingAnchors)
            {
                byName.TryGetValue(anchor, out int count);
                report.AppendLine(count > 0
                    ? $"  present  {anchor} ×{count}"
                    : $"  MISSING  {anchor}   ⚠ every consumer that resolves it by name now " +
                      "silently finds nothing");
            }
        }

        // ── hands ───────────────────────────────────────────────────────────────

        private static void ReportHands(StringBuilder report)
        {
            report.AppendLine();
            report.AppendLine("HANDS");

            HandVisual[] all = Object.FindObjectsByType<HandVisual>(
                FindObjectsInactive.Include, FindObjectsSortMode.None);
            List<LiveHand> live = MetaLiveHandResolver.LiveHands();

            report.AppendLine($"  {live.Count} live hand MESH(es) across {all.Length} hand " +
                              "visual(s) present.");
            report.AppendLine("  ⚠ Ghosts are why those two numbers differ downward: the " +
                              "distance-grab reticles each carry a full hand visual under an " +
                              "inactive branch. A sweep that styles every hand visual can style " +
                              "all of those and still miss both real hands — the count in its log " +
                              "goes UP as the thing you wanted stops happening.");
            report.AppendLine("  ⚠ And TWO MESHES PER LIVE HAND is why they differ upward: this " +
                              "SDK ships a legacy hand and an OpenXR hand under one visual and " +
                              "switches between them in Awake, from a compile-time define. Both " +
                              "are listed and both must carry the kit material — the one authored " +
                              "ACTIVE in the scene is not reliably the one that draws in the " +
                              "headset, and styling only that one fails in total silence.");

            var kitMaterial = AssetDatabase.LoadAssetAtPath<Material>(
                ControllerHandKitMenu.MaterialPath);

            foreach (LiveHand hand in live)
            {
                Material material = hand.Renderer.sharedMaterial;

                string verdict =
                    material == null ? "⚠ NO MATERIAL"
                    : kitMaterial != null && material == kitMaterial ? "kit material"
                    : $"⚠ not the kit material ({ControllerHandKitMenu.MaterialPath} — run Apply " +
                      "Hand Style To Open Scene)";

                report.AppendLine($"  live  {Path(hand.Renderer.transform)}");
                report.AppendLine($"        {verdict}");

                foreach (string line in HandMaterialFactory.DescribeMaterial(material))
                    report.AppendLine("        " + line);
            }
        }

        // ── controller meshes ───────────────────────────────────────────────────

        private static void ReportControllerVisuals(StringBuilder report)
        {
            report.AppendLine();
            report.AppendLine("CONTROLLER MESHES");

            List<ControllerVisual> visuals = MetaLiveHandResolver.ControllerVisuals();
            report.AppendLine($"  {visuals.Count} controller visual(s) present.");

            MetaControllerVisualSuppressor suppressor =
                Object.FindFirstObjectByType<MetaControllerVisualSuppressor>(
                    FindObjectsInactive.Include);

            report.AppendLine(suppressor == null
                ? "  ⚠ NO SUPPRESSOR in this scene. The controller meshes will render on top of " +
                  "the hands, and there is no inspector tick that fixes it — the SDK's own " +
                  "visibility flag is an unserializable auto-property, so a runtime component is " +
                  "the only thing that holds."
                : $"  suppressor on {Path(suppressor.transform)}  " +
                  $"(hide = {suppressor.HideControllerMeshes})");
        }

        // ── helpers ─────────────────────────────────────────────────────────────

        /// <summary>
        /// Find components by TYPE NAME rather than by type.
        ///
        /// Deliberate: the adapter is guarded on one SDK package, and adding a compile reference to
        /// a second one would make the whole adapter skip compiling in any project that has one and
        /// not the other — which Unity does not report as an error, it simply never builds the
        /// assembly. A name lookup degrades to "not found" instead, which this report prints.
        /// </summary>
        private static List<MonoBehaviour> FindByTypeName(string typeName)
        {
            var found = new List<MonoBehaviour>();

            foreach (MonoBehaviour behaviour in Object.FindObjectsByType<MonoBehaviour>(
                         FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (behaviour == null) continue;
                if (behaviour.GetType().Name == typeName) found.Add(behaviour);
            }

            return found;
        }

        private static string Path(Transform t)
        {
            if (t == null) return "<null>";

            var stack = new Stack<string>();
            for (Transform current = t; current != null; current = current.parent)
                stack.Push(current.name);

            return string.Join("/", stack);
        }
    }
}
