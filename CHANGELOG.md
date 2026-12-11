# Changelog

## [1.0.0] - 2026-12-11
- Extracted `ControllerHandKit` into a standalone Unity Package Manager (`com.ram.controller-hand-kit`) package.
- Zero-dependency `Runtime/` assembly with `HandVisualStyleProfile`, `HandVisualStyleApplier`, `ControllerVisualSuppression`, `HandRendererSet`, and `ControllerHandVisualDriver`.
- Optional `Adapters/Meta` and `Adapters/Meta/Editor` assemblies gated by `versionDefines` (`com.meta.xr.sdk.interaction`), skipped automatically when Meta SDK is absent.
- Ships default `WhiteGloveHandStyle` profile and `WhiteGloveHand` material plus Editor tooling for style creation, scene application, rig policy reporting, and `.unitypackage` export.
