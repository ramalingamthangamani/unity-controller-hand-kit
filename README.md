# ControllerHandKit

[![Unity 6](https://img.shields.io/badge/Unity-6000.0-000000?logo=unity&logoColor=white)](https://unity.com/releases/editor/archive)
[![UPM](https://img.shields.io/badge/UPM-com.ram.controller--hand--kit-2563eb)](package.json)
[![License: MIT](https://img.shields.io/badge/License-MIT-22c55e.svg)](LICENSE.md)
[![GitHub release](https://img.shields.io/github/v/release/ramalingamthangamani/unity-controller-hand-kit?label=release)](https://github.com/ramalingamthangamani/unity-controller-hand-kit/releases)

> **Controller Hand Kit** — hold physical VR controllers and see styled gloved hands instead of plastic controller meshes, for Unity 6.

**Hold physical controllers, see hands.** The wearer picks up a Touch controller and what appears in
the headset is a white gloved hand that closes around the instrument — not a plastic controller, and
not a pink cartoon hand either.

It is a standalone Unity package (`com.ram.controller-hand-kit`). Nothing under `Runtime/` names
an XR SDK, a host project type, or `UnityEditor`; the outside world reaches it through two
interfaces.

## Install

Package Manager ▸ **Add package from git URL** (or **Add package from disk…** pointing at `package.json`), or add to `Packages/manifest.json`:

```json
"com.ram.controller-hand-kit": "https://github.com/ramalingamthangamani/unity-controller-hand-kit.git#v1.0.0"
```

You can also copy the package folder into `Assets/` or export a `.unitypackage` via **Tools ▸ Controller Hand Kit ▸ Export Controller Hand Kit Package…**.

```
Assets/ControllerHandKit/
  Runtime/                  the package — style profile, seams, suppression policy, the driver
  Adapters/Meta/            Meta Interaction SDK bridge                        (deletable)
  Adapters/Meta/Editor/     apply-to-scene and the rig auditor                 (deletable)
  Editor/                   material factory, menu items, export
  Tests/                    EditMode tests for the mapping, the policy, the boundary
  Materials/                the kit's white hand material   (created by a menu item)
  Profiles/                 the style profile it is generated from (created by a menu item)
  README.md
```

---

## The problem

There are three separate problems wearing one coat, and each of them fails **silently**.

1. **The hands have to be driven by the controllers.** By default a controller moves a controller.
2. **The controller meshes have to stop rendering** — otherwise a plastic Touch controller floats
   inside the hand that replaced it.
3. **The hand has to look right.** The stock hand that ships with the SDK is pink, translucent and
   glossy. In a clinical simulator that reads as a toy hand, and the instrument shows through the
   fingers holding it.

This kit owns 2 and 3, and documents 1, because 1 is a project-level decision the kit must not make
for you (see the two routes below).

---

## Route A — the OS poses the hands (`ConformingToController`)

The route the project this was written for runs, and the one to prefer on a Meta runtime.

- `OVRManager.controllerDrivenHandPosesType = ConformingToController`
- Hand tracking support set to **Controllers and Hands** in the project config
- Hands render through the SDK's own hand visuals, fed by the rig's hand data source

The runtime itself poses the hand skeleton from the held controller. Nothing in your scene animates
a finger; the hand simply arrives posed. **⚠ Set the pose type to `None` and the hands go still with
no error at all** — the visuals keep rendering, from a skeleton nobody is updating.

Nothing about this route lives in the kit. It is project configuration; the kit's
**Report Rig Hand Policy** reads it back to you so a lost setting is visible.

## Route B — the SDK poses the hands locally

The portable alternative, for a runtime that will not pose hands for you. It is a chain of three
components, and it is worth knowing because a half-built chain looks like a tracking bug:

```
ControllerAnimatedHand  →  ControllerHandDataSource  →  Hand  →  HandVisual
   reads button/trigger/grip     turns that into a           the joint      draws it
   state off the controller      hand skeleton pose          data hand
```

Two honest limitations of this route, which are properties of the animation data and not bugs to
chase:

- **The ring and pinky fingers never articulate.** There is no controller input that maps to them.
- **The thumb pinches on `max(trigger, grip)`.** One analogue value drives what is anatomically two
  independent motions, so a firm grip closes the thumb whether or not the trigger moved.

If a project needs per-finger fidelity, neither route gives it: that needs real hand tracking, which
is a different interaction model (see *Responsibilities*, below).

---

## What the kit does

### Hide the controller meshes — `MetaControllerVisualSuppressor`

Drop it on the rig root. It sweeps at `Start` and again on every scene load.

**⚠ There is no inspector tick that does this, and that is the whole reason the component exists.**
Three things must happen, in order, and any two of them look like they worked:

| Step | What | Why alone it is not enough |
|---|---|---|
| 1 | Set the SDK's `ForceOffVisibility` | It is `public bool { get; set; }` — an auto-property with no `[SerializeField]`. It **cannot be stored in a scene**: setting it in the inspector appears to work and is gone by the next load. It is also only read inside the visual's own update, which runs off a controller event. |
| 2 | Disable the `ControllerVisual` component | Left enabled it calls `SetActive(true)` on its mesh root **every frame** while the controller is connected, undoing step 3 before anyone sees it. |
| 3 | Deactivate the visual's child mesh roots | Only final once step 2 has happened. Reached by walking children, so no reflection and no hard-coded SDK prefab name. |

The recipe is `ControllerVisualSuppression` in `Runtime/` — pure predicates, tested — so an adapter
for another SDK has something to implement rather than something to guess. **Show is the exact
inverse of hide in all three**, which is what makes unticking the switch an honest way back.

### Style the hands — `HandVisualStyleProfile` + the white material

- `Tools ▸ Controller Hand Kit ▸ Create White Hand Material` writes
  `Profiles/WhiteGloveHandStyle.asset` and generates `Materials/WhiteGloveHand.mat` from it.
- `Tools ▸ Controller Hand Kit ▸ Apply Hand Style To Open Scene` assigns that material to the live
  hands and adds the suppressor if the scene has none.

**⚠ The material must be a kit asset.** The SDK's own hand material lives under
`Library/PackageCache`, which Unity regenerates on reimport — every edit made there is thrown away
with nothing logged, usually on the machine of whoever clones the project next. It looks like the
recolour "didn't save".

**⚠ The material keeps the SDK's own hand shader**, resolved *by name* from the installed package —
never a copied shader file, never a swap to a standard lit shader. That shader draws the wrist fade,
the outline and the finger glow, and it already carries explicit forward passes for the scriptable
pipeline. If it cannot be resolved the factory refuses loudly rather than falling back.

**⚠ Not every slot in the profile exists on every hand shader, and the tooling says which.** The
shader shipping with the SDK today colours the hand from the **gradient pair** (`_ColorTop` /
`_ColorBottom`) and does **not** declare `_Color`, `_ColorPrimary`, `_ColorSecondary` or
`_GlobalOpacity` at all. Those live on in the stock hand *material* as orphaned values left by an
older revision of the shader — reading them is what leads to "the pink is in `_ColorPrimary`", which
is inert. The profile keeps the slots (other hand shaders use them), writes only the ones the shader
declares, and **warns with the list of the ones it skipped**, because Unity accepts a write to an
unknown property and then discards it.

**⚠ Every slot the profile drives is WRITTEN, including the ones whose value happens to match a
default.** A freshly created material takes the *shader's* property defaults, which are not the
same as the SDK's stock material — `_WristFade` is the example: the shader defaults it to `0.5`,
the stock hand material ships `0`, and nothing anywhere reported the difference. The profile now
authors it, the factory writes it, and the auditor prints it.

**⚠ Read the sign on `_WristFade` before changing it.** The shader computes the hand's alpha as
`saturate(fingerGlowMask.a + _WristFade)`, so **1 forces an opaque wrist and 0 hands the decision
to the mask** — 0 is the value that *allows* a fade, not the one that removes it. And on this kit's
material it is inert either way: no finger-glow mask is assigned, so the sampler falls back to the
shader's declared default (white, alpha 1) and the alpha saturates to 1 at every value. If a
project needs the stock soft wrist back, assign the SDK's mask texture and leave this at 0; if it
needs a wrist that never fades, it needs `1` *and* nothing else fading the hand.

**⚠ The same is true of keywords, and the default is empty on purpose.** The stock material carries
`_COLORGRADIENT_ON _FRESNEL_ON _KEYWORD0_ON`; the current shader declares **one** local keyword
(`CONFIDENCE`, on the outline pass) and none of those three. `Material.EnableKeyword` never refuses
an unknown name — it files it under *invalid keywords*, where it selects nothing forever with no
error. The factory checks `shader.keywordSpace` before enabling anything. Where a hand shader *does*
gate a colour feature behind a keyword, add it to the profile: keywords are written **before** the
colours, because a colour written into a feature that is still compiled out changes nothing on
screen.

**⚠ The outline is deliberately darker than the fill.** It is the only thing separating a white hand
from a pale surgical drape. Match it to the fill and the silhouette disappears.

### Prove the rig is in policy — `Report Rig Hand Policy`

Read-only. "Controllers drive white hands" is not one setting; it is half a dozen invariants spread
across a project config, a rig's branch structure, a locomotor field and two material assignments,
and every one of them fails silently. The auditor prints them all:

- **`controllerDrivenHandPosesType`** — route A's one setting.
- **Branch policy** — which `ActiveStateTracker`s are enabled, which disabled, which branches are
  pinned by GameObject active state, and any tracker with a null active state. Each of the three
  composite branches is held against the policy below and the reason is printed beside the verdict.
  **⚠ A tracker's `Start` switches every dependent OFF and its `Update` is the only thing that turns
  one back on** — so an enabled tracker that throws in `Update` leaves the rig with *zero*
  interactors of any kind, which reads exactly like "nothing can be grabbed" and is usually a domain
  reload taken mid-play, not a wiring fault. It also means that **once a tracker runs, it owns its
  branch's pin from the first frame** — the checkbox on the GameObject stops meaning anything.

  | Composite branch | Tracker | Why |
  |---|---|---|
  | `Hand and No Controller` | **RUNS** | The only branch holding hand-grab interactors (HandGrab, TouchHandGrab, DistanceHandGrab, HandRay, HandGrabUse). With its tracker off the branch can never activate, so bare hands can **poke** — that interactor lives on the plain `Hand` branch — and can never **grab**, which reads as the instruments having lost their colliders. Its gate is `AND[HandRef, NOT ControllerRef]`, so picking the controllers back up deactivates it again on its own. |
  | `Controller and No Hand` | pinned **active**, tracker off | ⚠ Deliberate. With `controllerDrivenHandPosesType = ConformingToController` the hand data reports *tracked* while the controllers are held, so this branch's own NOT-Hand term is false exactly when the controllers are in use — a running gate would switch controller grabbing off the moment a controller was picked up. |
  | `Controller and Hand` | pinned **inactive**, tracker off | As the rig shipped. A third simultaneous interactor set would put two poke interactors per hand live at once. |
- **The dual-poke hazard** — with controller-driven poses on, the hand branch can be genuinely
  active alongside the controller branch, putting a hand poke interactor live next to a controller
  poke interactor so one press registers twice. **Reported, never changed**: which one a project
  wants is a design decision, and disabling the wrong one removes poke input entirely.
- **Locomotion** — `_velocityDisabled` must stay set. The locomotor ground-tests once in `Start` and
  disables its own velocity if it finds nothing below, so **the room a rig wakes in decides whether
  gravity is live for the whole session**.
- **Anchors** — `CenterEyeAnchor`, `LeftHandAnchor`, `RightHandAnchor` present. These names are
  resolved *by string* by many consumers; a rename or reparent breaks all of them in silence.
- **Hands and controller meshes** — which hands are live, what each draws with, and whether anything
  is suppressing the controllers.

---

## Traps

- **Ghost hands.** A Meta rig carries hand visuals that are not hands — the distance-grab reticles
  each hold a full one, parked under inactive branches (four of them in one scene of the project
  this was written for, against two real hands). **A "recolour every `HandVisual`" sweep is wrong**,
  and wrong in the direction that looks right: it succeeds loudly while possibly having missed both
  live hands, so the number in the log goes *up* as the thing you wanted stops happening. Liveness
  is structural — active in hierarchy, draws a skinned mesh, optionally under a named rig root.
- **Never rename or reparent the hand GameObjects or the rig anchors.** Other systems hang off those
  exact objects; every one of them fails silently when the name it looked up is gone.
- **A `MaterialPropertyBlockEditor` on a hand mesh is not a problem** — where one exists it typically
  drives a wrist-offset vector every frame and nothing else, so a material swap survives it. **Do
  not add colour entries to it**: a property block wins over the material, so the profile would then
  be overwritten every frame with nothing logged.
- **Prefab instance versus unpacked copy.** If one scene instances the rig from a prefab and another
  holds an unpacked copy, a prefab edit reaches only the first. **Run the apply item in every scene
  that owns a rig**, or rebuild the copies from whatever builder made them.
- **Scene edits made in play mode are discarded on exit.** Run these menu items in edit mode.

---

## Responsibilities the kit deliberately leaves to the project

1. **Which pose route** (A or B above), and the project config that goes with it.
2. **Branch pinning.** Whether the rig chooses its interactor branch at runtime or has it pinned by
   active state is an interaction-design decision with real consequences (the dual-poke hazard). The
   kit reports it against the project's declared policy; it never rewires it. **⚠ Pinning is per
   branch, not per rig** — the project this kit was written for pins the two controller composites
   and lets the hand composite's gate run, because those are opposite answers to opposite questions:
   the hand branch must come alive when the controllers are put down, and the controller branch must
   not die when they are picked up.
3. **The physics layer matrix.** Interactable discovery in this SDK is `OnTriggerStay` via a
   broadcaster on the interactable's rigidbody — no layer mask, no distance query. A layer pair
   switched off in Project Settings makes a perfectly wired tool unreachable **with nothing logged**.
4. **Hand tracking proper.** This kit is about controllers driving hand *visuals*. A project that
   also wants real tracked-hand *interaction* has a second set of interactors and a different
   grab-pose story; the two coexist, and the auditor is where you check that they do. **⚠ The
   single most likely reason bare hands cannot grab is that the whole hand-grab branch is pinned
   inactive** — every interactor wired, every layer pair open, and a branch that can never
   activate. Read the COMPOSITE BRANCH POLICY block first.

---

## Layout and assemblies

| Assembly | References | Guard |
|---|---|---|
| `ControllerHandKit` | **nothing** | — |
| `ControllerHandKit.Editor` | `ControllerHandKit` | Editor only |
| `ControllerHandKit.Adapters.Meta` | `ControllerHandKit`, `Oculus.Interaction` | `CONTROLLERHANDKIT_META` from `com.meta.xr.sdk.interaction` |
| `ControllerHandKit.Adapters.Meta.Editor` | the three above | same, Editor only |
| `ControllerHandKit.Tests` | `ControllerHandKit`, `ControllerHandKit.Editor` | Editor only, `UNITY_INCLUDE_TESTS` |

The runtime assembly references **nothing at all** and the boundary test fails if anything under
`Runtime/` names a host project, an SDK, or `UnityEditor`. The adapter's define constraint is paired
with a version define from the same package — **⚠ a define constraint whose symbol nothing ever
defines is worse than none**: the adapter silently never compiles, the suppressor cannot be added to
any GameObject, and the controller meshes render over the hands in a project whose console is empty.

## Menu

| Item | Does |
|---|---|
| `Tools ▸ Controller Hand Kit ▸ Create White Hand Material` | Creates/updates the profile and the material. Idempotent — GUIDs survive, so scene references keep working. |
| `… ▸ Select Hand Style Profile` | Pings the profile asset. |
| `… ▸ Apply Hand Style To Open Scene` | Assigns the material to the live hands, ensures a suppressor. Refuses loudly with no rig. |
| `… ▸ Report Rig Hand Policy` | Read-only audit of every invariant above. |
| `… ▸ Export Controller Hand Kit Package…` | Writes the folder out as a `.unitypackage`, without dependencies. |

---

## Requirements

- Unity **6000.0** (Unity 6) or newer
- An XR rig with tracked controllers
- Meta XR SDK is optional - only the included adapter needs it

## Documentation

- [Documentation~/index.md](Documentation~/index.md) - full package guide
- [CHANGELOG.md](CHANGELOG.md) - release history
- [LICENSE.md](LICENSE.md) - MIT license

## Contributing

Issues and pull requests are welcome. For larger changes, please open an issue first so the approach can be discussed.

## License

MIT License — Copyright (c) 2026 VR Knee Surgery. See [LICENSE.md](LICENSE.md).
