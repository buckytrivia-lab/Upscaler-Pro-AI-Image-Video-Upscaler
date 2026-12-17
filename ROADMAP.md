# Delivery gates

Approved sequence after M5 is M7A, M6, remaining M7, then M8. Stop at every checkpoint for the user's Git commit and verified push. No M9 authorization. All unlisted progress is pending.

| Milestone | Acceptance criteria |
|---|---|
| M1 Foundation | Verify workspace, Git identities and source permissions, preserve shared standards, document requirements and gates, inspect template and pass Debug and Release x64. |
| M2 Runtime | Compare local runtime paths, execute a known graph on verified GPU and CPU on the development PC, check numerical results, document timing, compatibility, limitations and evidence-based choice. |
| M3 Model | Test General x4v3 first. Verify provenance, separate code and weight rights, actual inference, memory, speed and visual quality against a baseline. Select only a technically and legally supported candidate. |
| M4 Native images | Test picker integration, metadata, decode, aspect-preserving conventional resize, orientation, alpha and supported encoders. Verify reopened output, collisions, cancellation, cleanup, invalid inputs and source integrity with focused tests and both builds. |
| M5 AI images | Run selected model offline end-to-end with tested preprocessing and output fidelity. Distinguish AI and conventional modes, report fallback and handle cancellation. |
| M7A Mockup layouts | Reproduce the four layouts in native WinUI, keep working single-image exports connected, expose top-right settings, gate unavailable features and verify packaged navigation and image export. |
| M6 Memory | Compare three tile sizes and overlaps against untiled results. Check seams, peak/retained memory, device loss and exhaustion recovery under repeated jobs. |
| M7 Image UI | Validate Home and image workspace against references with picker/drop, duplicate handling, real aligned previews, zoom, divider, stale-request cancellation and selected/all actions. Gate unavailable features. |
| M8 Native video | Stream bounded decode and encode, validate metadata, timing, supported codecs, audio and published files. Exercise cancellation and unsupported HDR/depth. |
| M9 AI video | Integrate real inference with ordered frames. Measure throughput, flicker, variable timing, sync and feasible 4K output. Verify failure cleanup. |
| M10 Video UI | Validate timestamp-matched previews, source replacement, supported settings, trustworthy summaries and working start action. Enable queue integration at M11. |
| M11 Queue | Test serialized mixed jobs, every state and right-edge X transition, cancellation before removal, retry, reorder, pause after current, bulk controls, statistics and media preservation. |
| M12 Persistence | Validate preset CRUD, atomic settings, theme rollback, history opt-out and clearing, output navigation and recovery from damaged data after Debug and Release restart. |
| M13 Benchmarks | Execute PERFORMANCE.md matrix on available machines. Document coverage gaps, quality, estimates, sustained resource use, failure recovery and regressions. |
| M14 Polish | Check reference layouts, DPI, themes, keyboard and assistive access. Replace template branding, validate privacy, notices, Store identity and review integration. |
| M15 Release | Pass Release regression, clean install, upgrade and offline checks. Inspect actual MSIXUPLOAD contents and resource map, verify licensing and record WACK results including optional failures. |

## Progress

- M1 complete 2026-12-17. Verified workspace and author. Sandbox credential store could not establish GitHub authentication. Copied Video Compressor Pro standards and appended safeguards. Escaped three manifest and two XAML ampersands preserving values. Visual Studio 18 Community amd64 MSBuild Debug and Release x64 passed with zero errors and warnings. Packaged launch and visual reference comparison remain manual.

- M2 complete. CPU and GTX 1650 DirectML passed the isolated numerical test. See PERFORMANCE.md. Provider choice is provisional for M3.

- M3 complete for feasibility. Tested two 4× models locally. QuickSRNetSmall selected for further validation only. No redistribution or production integration.

- M4 implementation and automated gate complete 2026-12-17. Native pickers wired and compiled. 13 Release checks passed covering metadata, aspect, alpha, JPEG EXIF pixels, collision, source preservation, transparent JPEG refusal, cancellation and cleanup, missing destination, truncated header, high-depth and animation header guards and concurrent 4× exports. Final Visual Studio x64 Debug and Release builds each passed with 0 warnings and 0 errors. Manual packaged UI checks remain as listed in README. Stop before M5 pending authorization.

## M4 activation repair checkpoint — 2026-12-17

- Baseline 2c6c446 on feature/m5-m8-ai-image-video. Local tracking reflogs show the previous batch was pushed. The original 53a23d4 executable manifest included a raw ampersand. Registration succeeded (AppXDeploymentServer 400), then SideBySide 59 reported invalid XML on line 2 and AppModel-Runtime 207 reported 0x800736B1. Earlier builds and processor tests did not test activation.
- Implementation complete. Changed only the internal native assembly name to UpscalerPro.app. MSIX identity, publisher and display names unchanged. Interrupted M5 processing and test edits removed. Shared checkpoint and startup rules added.
- Compilation passed for Debug and Release x64, 0 warnings and errors. Corrected name present in both executables. All 13 automated image regression checks passed.
- Deployment and activation verified for Debug x64 through Visual Studio Start Without Debugging (Package). Verified the corrected AppX executable and package window. Native file and destination pickers worked. Converted a JPEG (1280 × 1280) to PNG (2560 × 2560) and independently reopened the 5,281,086-byte file. Release UI activation and user acceptance pending.
- Commit pending, remote synchronization pending. Suggested commit: Fix packaged startup XML and require runtime verification at milestone checkpoints. Keep this repair separate from the unattended M5–M8 batch.

## M5 checkpoint — 2026-12-17

- Prior repair c6fb1e7 verified against the tracking ref and push reflog. Release x64 packaged baseline deployed and opened. Both source manifests parsed and the product name matched.
- Implementation complete. Local QuickSRNetSmall 4× selection, checked files and tensors, CPU and DirectML, explicit fallback, progress, cooperative cancellation, bounded single-image export. Input up to 128² until M6. No model bundled. See MODEL_LICENSES.md for release gate.
- Debug and Release x64 builds passed, zero errors and warnings. Initial incremental Release activation opened but first use crashed with WER 80070002 and stale deployment dependency metadata. Rebuilt Release and verified the ONNX entry in the deployed .deps.json.
- Automated regression passed with 26 checks per photo run including the original 13 checks. See PERFORMANCE.md for both comparisons.
- Packaged deployment and interactive startup verified in Debug and Release. Release image, model and destination pickers worked. DirectML and CPU each produced a separate 512² PNG from the same 128² input. Reopened the GPU image. Hardware fault injection, larger inputs and repeated-job memory testing remain for M6. User acceptance pending.
- M5 committed as cc375a7. Verified the local commit and GitHub feature branch were identical before M7A.

## M7A checkpoint — 2026-12-17

- Implementation complete for mockup layouts. Native orange-accented shell, theme dialog, illustrated Home, real session recents, single-image workspace, post-export divider and unavailable video/queue views. No fabricated items. Preserve individual row X for M11.
- Visual Studio MSBuild x64 Debug and Release succeeded with zero errors and warnings. Both source manifests parsed. No package identity or publisher changes.
- Automated image regression passed 26 checks using the local QuickSRNetSmall files and planet.jpg. No weights added.
- Packaged deployment, startup and functional checks passed. Debug exercised all four layouts, Light preview and Cancel, model and image selection, and DirectML 128² to 512² PNG. An intermediate theme resource change broke startup and was corrected. Final Release exercised native image and destination selection, conventional 3× to 384² PNG, comparison drag from 50 to 68 and Recent. The final status bar and grip refinements were exercised in Release.
- Pending manual checks include user acceptance, high contrast, DPI matrix, narrow window behavior, drag-and-drop and full keyboard traversal. Appearance is session-only. Pre-export preview and multiple sources remain in the second M7 phase.
- Commit pending. Push pending. Suggested commit: M7A: Build mockup-based WinUI shell and connect image export comparison. Stop before M6 until GitHub synchronization is verified.
