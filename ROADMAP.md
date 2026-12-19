# Delivery gates

After M7A, follow phases A through G below. Each phase requires x64 Debug and Release builds, regression tests, actual packaged startup and end-to-end checks of affected features. Record remaining manual checks separately. Stop after each phase for the user's commit and verified push. Phase G authorizes synchronized post-export comparison. Stop before any further phase.

| Milestone | Acceptance criteria |
|---|---|
| M1 Foundation | Verify workspace, Git identities and source permissions, preserve shared standards, document requirements and gates, inspect template and pass Debug and Release x64. |
| M2 Runtime | Compare local runtime paths, execute a known graph on verified GPU and CPU on the development PC, check numerical results, document timing, compatibility, limitations and evidence-based choice. |
| M3 Model | Test General x4v3 first. Verify provenance, separate code and weight rights, actual inference, memory, speed and visual quality against a baseline. Select only a technically and legally supported candidate. |
| M4 Native images | Test picker integration, metadata, decode, aspect-preserving conventional resize, orientation, alpha and supported encoders. Verify reopened output, collisions, cancellation, cleanup, invalid inputs and source integrity with focused tests and both builds. |
| M5 AI images | Run selected model offline end-to-end with tested preprocessing and output fidelity. Distinguish AI and conventional modes, report fallback and handle cancellation. |
| M7A Historical shell | Four original layouts delivered. Superseded by the two-workspace mockup. Preserve the working AI and settings paths during migration. |
| A · AI-only | Remove manual model setup and conventional export. Verify redistribution, automatic integrity checks and offline recovery. Benchmark identical-size Lanczos and genuine AI results using reference images, visual review and CPU/GPU measurements. Verify the labelled Settings button above Enhancement. |
| B · Settings and destinations | General appearance and editable output folder, native Browse, Clear and known Downloads/Upscaled default. Verify atomic source-generated JSON, Save, Cancel, Reset and restart. Both workspaces show Save to with independent overrides, path tooltips, validation and no redundant picker. Verify collisions and opening the output folder. |
| Redesign · before C | Verify just two workspaces, independent queues, multi-file and recursive folder import, duplicates, per-row Compare and safe X, sequential AI export, pause after current, retry, immutable job settings and disabled video export. Verify Phase B pickers, persistence and output navigation, both saved-result comparison modes and packaged startup. Stop for a separate synchronized checkpoint. |
| C · M6 memory | Prove overlapping tiled inference against untiled references and inspect seams, borders, alpha and color. Prioritize practical 720p and 1080p sources and benchmark valid tile sizes. Measure session and buffer reuse, peak and retained RAM and VRAM, cancellation, device loss, CPU fallback and exhaustion recovery. |
| D · M7 comparison verification | Preserve the UI and engine. Enable binoculars only for completed jobs with matching saved outputs. Verify disabled states and missing outputs, default Side-by-side, Slider, synchronized zoom and pan, Fit, 100%, Detail, fullscreen and labels on 4K and 8K exports. Check startup, responsiveness and memory. No inference or preview caching. |
| E · M8 native video | Apply the same import and row safety checks to the independent video list. Verify tab switching preserves both lists and destinations. Test metadata, thumbnails, frame extraction, bounded native decode and internal encode, frame order, VFR, H.264/AAC, sync, collisions, cancellation, cleanup and unsupported HDR/depth. Keep AI video export and unimplemented comparisons disabled. Stop before M9. |
| E2 · hardware | Verify the active DirectML adapter and GPU-only video policy, measure speed and validate optimized frame conversion. |
| F · production video AI | Import by path and inspect streams. Verify consolidated dialogs, sequential GPU-only export, timing, AAC or silent outputs, cancellation, collision-safe publication, independent settings, unsupported states and image regression. Leave video comparison disabled. |
| M10 Video comparison | After Phase F verify real video jobs through the same scheduler, video-specific controls and both comparison modes. Test synchronized playback, pause, seeking, matching timestamps, variable frame timing, drift and completed output playback. |
| M11 Scheduler hardening | Stress both independent lists together. Verify one active job across both, state-specific X and Clear all safety, no cross-list loss, cancellation cleanup, retry, reorder, pause after current, bulk controls and accurate statistics. No separate Queue tab. |
| M12 Persistence | Extend Phase B settings. Verify atomic persistence, theme rollback, history opt-out and clearing, output navigation and recovery from damaged data after Debug and Release restart. Exclude preset management. |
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
- Pending manual checks include user acceptance, high contrast, DPI matrix, narrow window behavior, drag-and-drop and full keyboard traversal. Appearance is session-only. Multiple sources were delivered in the redesign.
- M7A commit 9c6ab6b matched GitHub and the working tree was clean before Phase A.

## Phase A checkpoint — 2026-12-17

- Implementation complete. General AI and Fast use different bundled models, automatic offline repair and genuine CPU fallback. No manual model selection or conventional export. Added JPEG cleanup and labelled Settings above both enhancement panels.
- Debug and Release x64 compiled cleanly. Packaged Release deployed, launched and imported the user's JPEG. Tested both providers in regression and both model choices in the packaged app. Checked Settings opening and Cancel. Verified Release asset hashes and both notices. Final 4× General AI export with JPEG cleanup matched the automated file hash and enabled comparison.
- Automated checks passed 33 per model including cache reuse, recovery, corrupt package rejection, cancellation and output integrity. See PERFORMANCE.md for the quality evaluation. User visual acceptance, high contrast and DPI checks remain manual. Persistent folder settings, workspace overrides and restart checks are Phase B. Larger inputs remain blocked until C.
- Phase A committed and verified on origin at c8205af. User confirmed visual acceptance of both models.

## Phase B checkpoint — 2026-12-17

- Implemented shared General settings, native Browse, Clear, staged Reset, Cancel, theme preview, atomic source-generated JSON, Downloads known folder, independent Save to controls, destination validation and Open output folder. Both model names remain visible. Video processing remains disabled.
- Debug and clean Release x64 built with zero warnings and errors. Packaged Debug and Release both launched through the registered layout. Incremental Release initially crashed with System.Text.Json missing from the dependency list. Clean Rebuild regenerated the list and restored activation.
- Verified Dark and custom folder across Debug restart. Verified Light and custom folder across Release restart, Reset then Cancel, Clear, invalid path rejection and Reset then Save with System and Downloads/Upscaled after restart. Both panels inherited the custom path.
- 48 automated checks passed with QuickSRNetLarge including settings corruption protection, destination validation, two AI exports to an alternate directory and collision safety. UI automation did not locate the native picker. Interactive checks pending for Browse in Settings and both panels, changing and reverting independent overrides, export without a picker and Open output folder. Check high contrast and display scaling separately.
- Acceptance pending interactive checks. Include the approved two-workspace design documentation in this checkpoint. No UI migration implemented here. Commit c6b7d73 verified against GitHub before redesign.

## Two-workspace checkpoint — 2026-12-17

- Implementation in working tree, before Phase C. Replaced the M7A shell with two independent import lists, serialized image batches and completed-result comparison windows. Video inspection only. Real model names, AI-only processing and the 128 × 128 ceiling remain.
- Build verification passed. Final Visual Studio Debug and Release x64 builds had zero errors and warnings. Both configurations ran through the existing development registration. Windows rejected a redundant re-registration. Deployment used the MSBuild recipe at the verified registered path. Initial Release activation failed when a managed generic ItemsSource needed a trimmed WinRT projection. Switched to the native Items vector and verified Release startup, restart, imports and AI export.
- Automated verification passed 55 checks with QuickSRNetLarge including folder recursion, scheduler serialization, isolated cancellation, pause, settings, collisions and AI regressions. See PERFORMANCE.md.
- Packaged checks passed for multi-select, single file, recursive import, unsupported and duplicate filtering, oversized input, workspace switching, image destination override, video override, Settings Browse, persistence, Light preview and cancellation, Reset and Save, Open output folder, completed removal, active cancellation and subsequent success, Slider, Side-by-side and Detail. A generated two-second 640 × 480 MP4 showed correct metadata and disabled export. Clear all preserved the clip.
- Remaining manual coverage includes physical file/folder drops, high contrast, DPI and narrow layouts, full keyboard and pointer-state coverage, comparison pan/fullscreen and interactive retry/pause and close during work. Batch cancellation and pause have automated coverage. No large-source or video inference claims.
- Commit pending. Remote push pending. Suggested commit “Replace legacy navigation with independent media queues, AI batches and comparison windows”. Verify synchronization before Phase C.

### Approved layout runtime verification — 2026-12-17

- Image Upscale and Video Upscale use separate Type, Size, Resolution and Upscale resolution columns and binoculars for Compare. Count queued, processing, completed, failed and unavailable rows independently. Show the 128 × 128 ceiling once in the summary for blocked images until Phase C.
- Latest Debug and Release x64 builds passed with zero warnings and errors. Deployed the Release recipe to the registered development package and launched it. Verified aligned columns, long-name trimming, PNG/JPEG options, visible binoculars and X, 4× to 2× update and queued → processing → completed counts alongside an oversized image. The 128 × 128 JPEG produced a 256 × 256 PNG. Compare confirmed QuickSRNetLarge on DirectML. A 640 × 480 two-second MP4 showed one unavailable item and disabled export. Both lists cleared to zero. Restored default destination.
- No Phase C work before the user commits and pushes this checkpoint and the live remote matches. Earlier manual coverage gaps remain separate.

## Phase C checkpoint — 2026-12-18

- Verified 2b3ac7d against GitHub before work. Implemented overlapping inference for both models, fused output scaling, batch session reuse, resource checks, tile progress, elapsed duration and dynamic eligibility. Removed the 128² source cap. Preserved both workspaces.
- Debug and clean Release x64 built with zero errors or warnings. Both recipes deployed through the existing registered development layout and launched. Release restored the configured Downloads destination. Overrode it for testing. Five jobs completed, including 720p and 1080p, astronaut, rocket JPEG and screenshot. Observed live tile counts and opened the comparison of 1920 × 1080 and 7680 × 4320 with QuickSRNetLarge DirectML.
- 64 checks per model passed including reuse, cancellation, coverage, overlapping grid comparison, collision handling, settings and injected GPU failure recovery. See PERFORMANCE.md for 52 measurements. Remaining field checks include physical low disk, device removal, sustained memory soak, close during a large job and broader landscape/building inspection. No new video work.
- User manually verified Phase C. Commit dbda8eb matched GitHub before Phase D.

## Phase D · Post-export comparison

- Compare checks completion, file presence and recorded write time. Loaded buttons refresh on activation and periodically. Opening comparison uses the saved AI result only.
- x64 Debug and Release built with zero warnings and errors. Packaged Release deployed and launched. Interactive DirectML batch produced 3840 × 2160 and 7680 × 4320 PNGs. Waiting and processing disabled Compare. Moving and restoring a completed output disabled and restored its button without losing completion history. Failed and cancelled states checked by code review only.
- Both exports opened side by side with correct dimensions and 100% inspection. Checked Fit and Detail on 4K, synchronized pan, fullscreen and draggable Slider on 8K. Controls remained responsive. Approximate app working set in MiB was 368 after export, 596 with 8K open, 598 after closing and 629 after reopening both in sequence. No long-run retention conclusion.
- Focused interactive verification only. No new automated suite run or benchmark rerun. User review, commit and remote synchronization pending. Suggested commit is “Verify post-export comparison and disable Compare for missing outputs”.

## Phase E · INCOMPLETE · partial checkpoint

- Phase D base 8a1eb97 matched GitHub. Only the isolated tests/Video harness and documentation are in scope for this checkpoint. The app, shared scheduler and image engine are unchanged. Video export stays disabled.
- The harness generated H.264/AAC fixtures, streamed samples through the existing tiled engine, validated decoded outputs and exercised cancellation and cleanup. Fixed stream identification and padded rows. Added managed exception logging. See PERFORMANCE.md for preliminary timings and the single post-repair 480p pass.
- Debug and Release x64 application builds passed with zero warnings and errors. Packaged startup, video workspace checks and manual playback review remain pending. No full post-repair suite pass. Benchmarks paused.
- Next, when authorized, retain the validated Large 480p result. Check Small 480p and both models at 720p and 1080p against the final harness. Address the timing, memory and quality gaps in PERFORMANCE.md before accepting feasibility. Verify cleanup on failure and collisions. Keep production work and M9 gated.
- User commit and push pending. Verify remote HEAD before resuming. Suggested commit is “Checkpoint incomplete Phase E video feasibility harness and crash fixes”.

## Phase E · feasibility checkpoint following 198b48a

- Verified the partial checkpoint against GitHub before work. Feasibility measurements and scoped optimization complete. Production integration remains unapproved and disabled. This supersedes the pending benchmark list above.
- Both models passed the 2× grid up to 1080p → 4K, 480p 3×/4× probes, sampled motion and full 29.97 fps flower source. Small passed a 30 s marker and audio test. Verified active NVIDIA encoder, signed-stride and offset crop tests, output buffer reuse, temporary cleanup, cancellation and injected GPU failure recovery. See PERFORMANCE.md for measured rates and limits.
- Debug and Release x64 app builds and Release harness passed with zero warnings/errors. Deployed the updated registered Release layout and verified responding Upscaler Pro window. Image regression including tiled inference, alpha, settings, cancellation and provider parity passed. Harness exited without residual Video.exe. No changes to UI, settings or scheduler.
- Still pending for production approval: broad real-world manual playback and landscape assessment, native format preflight, VFR, HDR, rotated and unusual media, extended sync, GPU decode and transfer profiling, physical device loss, safe publication and full packaged video workflow. Do not proceed automatically.
- User commit and push pending. Suggested commit is “Measure Phase E native video AI feasibility and reuse frame buffers”. Verify branch synchronization before any subsequent milestone.

## Phase E2 · optimization checkpoint

Started clean at 1b6d716, verified against GitHub. Implemented per-model DirectML capability detection, compact GPU information and independent defaults. Video harness requires GPU inference. Image CPU fallback retained. Measured opaque 2× SIMD conversion, synchronous performance, hardware decoder experiment and active transforms. See PERFORMANCE.md for comparable results and unsuccessful experiments.

- Debug and Release x64 application and Release harness built with zero errors and warnings. Deployed registered Release layout and confirmed responding Upscaler Pro window with DirectML and ONNX Runtime loaded. Image regression passed 63 checks.
- Passed both models at 480p, 720p and 1080p to 4K, both 30 s 480p runs, timing and media payload checks, injected video GPU failure, empty inventory, cancellation, signed pitch and crop tests. Synthetic rejection tests for rotation, non-H.264, HDR and irregular PTS passed. Rechecked saved native timelines.
- Manual checks pending. The Windows automation helper failed to start. Verify compact GPU text and details, independent model choices after switching workspaces, themes, unsupported hardware messaging and physical hybrid/integrated devices. No assertion of hardware decode, broad compatibility, zero-copy, production readiness or multi-hour stability.
- User commit and remote push pending. Suggested commit is “Verify DirectML adapters, require GPU for video and optimize 2x frame conversion”. Stop for synchronization and explicit approval. Video integration has not begun.

## Phase F · production video checkpoint

- Started from clean eb3cdda verified against GitHub. Integrated actual AI exports in Video Upscale with shared sequential scheduling, independent quality/model/scale/folder choices, validation, progress, cancellation and cleanup. No synchronized video comparison or Store work.
- Import checks now separate case-insensitive full-path duplicates from unsupported and inaccessible files. Windows recognized test AVI, WMV and WebM streams for inspection. See ARCHITECTURE.md for rejection policy, README.md for the verified subset and PERFORMANCE.md for service and packaged measurements.
- Opt-in packaged Debug tests ran the real WinUI application and queue. Passed recursive imports, mixed WMV and MP4 with the same stem, same-name MP4s from two folders, duplicate paths, missing files, inspection-only AVI, file/folder DataPackage input, one summary, no success popup, native dialog opening in Light and Dark, unavailable GPU start gate, shared scheduler, batch collisions, 2×/3×/4×, both models, cancellation and cleanup. A changed source failed and the next real clip succeeded. Image export and actual comparison window load passed. Video comparison remained disabled.
- Debug and clean Release x64 passed with zero warnings and errors. Initial incremental Release generated a stale XAML cast. Rebuilding regenerated it. Restored regular Release and verified responding Upscaler Pro main window after deployment. Image harness passed 63 checks. Separate production-service tests covered silent video, GPU absence, injected failure and the 30 s clip. No claim of a Release UI export test.
- To reproduce packaged checks, first generate fixtures with the Release tests/Video executable using --fixtures, a 640×480 Phase E six-frame MP4 and an empty tests/Video/obj/PhaseF directory. Keep the existing tests/Images/obj/Tiles/photo-128.png and tests/Video/obj/flower.mp4 in place. Build x64 Debug with /p:VideoSmoke=true and deploy the generated layout in the checkout. The driver is excluded from normal builds. Inspect tests/Video/obj/smoke-*/checks.log for DONE and redeploy a regular build afterward.
- Pending manual verification includes native picker and physical drag gestures, focus/keyboard, screen reader and visual layout checks, original user files, live device loss, disk-full, closing during a long job, extended playback sync and actual MOV, M4V and MKV coverage. The Windows automation helper could not start. Packaged tests asserted control state and loaded real dialogs without manually operating the desktop.
- User commit and push pending. Suggested commit is “Integrate GPU-only AI video export and clarify file imports”. Stop for synchronization and explicit approval before video comparison.

## Phase F2 · Compatibility checkpoint

- Phase F 5095eff and partial F2 296b4a8 verified against GitHub. Follow-up implementation ready for review. No commit or push of this follow-up by the agent.
- Added native RGB24 AVI, PCM and MP3 checks, mono/stereo AAC 44.1 and 48 kHz, six-channel AAC downmix, bounded import validation, rejection summaries, compatibility guidance and explicit themed dialog actions. See PERFORMANCE.md for exact tested combinations and rejected samples.
- Debug and Release x64 passed with zero errors and warnings. Packaged opt-in Debug ran in the registered development layout through DONE. Passed guidance, mixed recursive imports, same-name files, exact duplicates, missing files, rejected WMV, drop payload, GPU gating, shared scheduler, both models, 2×/3×/4×, collisions, cancellation cleanup, changed-source handling, image AI and comparison, motion footage, audio matrix, MP3 and Bunny downmix. Image regression passed 63 checks. Restored normal Release and confirmed responding main window.
- Reproduction uses the Phase F packaged driver plus tests/Video --audio-fixtures with tests/Video/obj/audio2. Use --mp3-avi with the 48 kHz stereo fixture and a fresh folder. For optional extended coverage place a copy of the MP3 AVI and Bunny sample only in ignored tests/Video/obj/F2-inputs. Keep test media out of source control.
- Outstanding manual checks include keyboard and screen-reader interaction, visual button states in Light, Dark, System and high contrast, physical picker/drop gestures, subjective audio sync and extended playback quality. Native Light and Dark dialog opening verified separately from visual checks. No full Release UI export run. No general WMV or compressed AVI claim. No additional rate conversions beyond the tested native rates.
- Suggested commit is “Validate video imports and extend native AVI and AAC conversion”. Await user commit, push and synchronization before Phase G.

## Phase G · Post-export video comparison checkpoint

- Started from clean 9ceddd2 with matching live origin. Implemented shared native timeline, video availability checks, single-source audio, shared image-window viewport and release on close. No engine, queue scheduling, weight or package changes.
- Normal Debug and Release x64 builds passed without warnings or errors. Packaged opt-in Debug verified waiting and completed availability, removal and restoration checks on test files, duplicate and mixed import regressions, video batch, image export started with comparison opening, image comparison load, silent and audio playback, both modes, seek, pause, end, zoom, pan offsets, Detail, Fit, fullscreen and repeated cleanup. Tested programmatic commands and data, not physical gestures. The first shutdown check left a comparison open after host.Close(). Added a Closed handler and verified child closure and process exit with the focused rerun. Normal Release redeployed and responding. See PERFORMANCE.md.
- To reproduce, use F2 Debug VideoSmoke fixtures and put source and validated QuickSRNetSmall 2× pairs in ignored tests/Video/obj/G named 640, 960, 1920 and motion with suffix -Fast for each result. The --silent360 fixture command generates the silent source, --production creates its AI result. Add run-comparison.flag to run the comparison matrix or shutdown-only.flag for the focused host-close check. Remove test flags afterward and redeploy normal Release.
- Pending manual checks include physical controls and playback presentation, audible sync, high contrast, device-specific codec failures and prolonged resource monitoring. Confirm smooth comparison under sustained simultaneous GPU load. Release startup verified separately from Debug playback.
- User checkpoint pending. Suggested commit “Synchronize post-export video comparison on a shared Windows media timeline”. Stop for commit, push, remote verification and approval.

## Phase H · Restoration investigation checkpoint

- Verified clean local and GitHub 6d01fe1 on feature/m5-m8-ai-image-video. Phase H supersedes the prior stop for investigation only. No production integration.
- Six GPU graphs evaluated. Five completed eight full 4× motion frames each. Plus excluded from that pass on speed and tile consistency. Real-CUGAN stopped at licensing review. Retain the existing defaults. No new model approved.
- Release experiment and normal x64 Debug and Release application builds passed with zero warnings and errors. Verified existing Release registration and fresh activation with responding window. No redeployment or production UI changes. Runtime testing concerned the isolated graphs and decoder. No repeat of unaffected production export tests.
- Review local experiments/Runtime/obj/H/Compare.png, Compare-motion.png and Compare-extra.png. User visual assessment, longer flicker and memory testing, independent parity for converted weights, and redistribution clearance remain outside the evidence collected. Do not ship research weights.
- Commit and push pending. Suggested commit “Evaluate isolated DirectML restoration models and document quality tradeoffs”. Stop here until user approval.

## Phase I — production reliability checkpoint

Base 4953aaa verified against GitHub. Implemented stronger PNG/JPEG admission, missing model guidance, clearer unsupported stream labels, source revision checks, privacy-safe playback diagnostics, disk checks, cancellation before finalization and validation, and directory-safe video naming. Retained both defaults, GPU-only video, image CPU fallback and the existing scheduler.

Debug and Release x64 passed with zero errors and warnings. Release packaged automation passed mixed imports, duplicate and missing files, actual exports, comparison playback, pause and active shutdown. Final standard Release launch passed after moving a redundant cancellation check to the validation boundary. 70 image checks and 11 video safety checks passed, including retry to a valid directory and injected GPU failure. See PERFORMANCE.md for endurance and playback measurements. Four packaged model file hashes matched MODEL_LICENSES.md and both license texts were present.

Pending manual coverage includes extended handle monitoring, audiovisual inspection on long continuous footage, physical device loss and non-NVIDIA hardware, real disk exhaustion, denied folder permissions, MOV compatibility and full image comparison gesture checks. No support expansion. Commit and push pending user action. Suggested commit — Harden media validation, cancellation and packaged playback reliability.

## Phase J — interface polish and accessibility checkpoint

Verified clean c16e7ca against the remote feature branch. Independent selectors now use Enhanced Quality for QuickSRNetLarge and Fast Upscale for QuickSRNetSmall. Preserved engine identifiers and inference. Updated completion and comparison text, progress, hardware and format guidance, path privacy, control descriptions, high-contrast caption handling, hyperlinks and native dialog accents. No packaging work.

Debug and Release x64 built with zero errors and warnings. Standard packaged Release launched, responded and closed normally. The isolated packaged UI test verified theme preview, cancellation, persistence across restart, dialogs, image and video AI exports and both comparison windows. Reviewed Light video and Dark image captures at 100%. Image regression passed 70 checks. See PERFORMANCE.md for 30 Release cycles, a separate Debug hang and the earlier automated import exit.

Manual acceptance remains open for Windows high contrast, Windows Light with app Dark, higher DPI, keyboard and Narrator traversal, hover/pressed/focus/disabled states, rapid dialog dismissal and long comparison sessions. Commit and remote synchronization pending user action. Suggested commit — Polish model labels, dialog accents and workspace accessibility.

## Phase K — Production reliability checkpoint

**NO-GO for Store packaging.** Feature freeze retained. Detached both playback surfaces before asynchronous native teardown, guarded late UI callbacks and added bounded packaged diagnostics and image fallback coverage. See PERFORMANCE.md for timings and acceptance evidence.

- Debug and Release x64 clean builds, packaged playback 50/50 each, normal Release startup, both models, mixed imports, settings, cancellation, comparison, file safety, 71 image checks and 11 video cases verified. Debug shutdown scenario passed separately after a timeout.
- Keep acceptance open for the unattributed Release import exit, Debug progress timeout and longer native handle tracing. Complete high contrast, Narrator, scaling, theme mismatch and focus checks before approval.
- Entry db58a9a synchronized. Phase K commit and live branch verification pending at drafting, reported separately after push. Commit suggestion “Harden comparison shutdown and verify Phase K production reliability”.

## Phase K2 — Release readiness

**GO for Store packaging and package-level validation only.** No packaging or submission performed. Both 200-close runs remained responsive. The historical crash and Debug timeout did not recur. One post-stress import rejection and persistent native handle growth remain risks for heavy sessions. Track them through package testing and reassess before submission, especially if ordinary use reproduces the rejection or responsiveness deteriorates.

- Kept production playback and inference unchanged. Corrected keyboard focus overlap in import guidance. Added opt-in handle sampling, window controls, mixed-import stress, cancellation and dispatcher timing checks. See PERFORMANCE.md for evidence.
- Clean Debug and Release builds, packaged Release startup and shutdown, automated regression scenarios and keyboard dialog inspection passed. Manually check Windows contrast themes, Narrator, Windows Light with app Dark, focus and clipping at 125%, 150% and 200% across both workspaces and comparisons.
- Entry c4f4882 synchronized. Commit suggestion “Trace native comparison resources and protect import dialog focus”. Push and live hash verification pending at drafting, recorded in the checkpoint report.

## Phase L — local release preparation, partial

Entered on synchronized main 44dc65f. Prepared the local 1.0.0.0 x64 MSIX, distribution notices, privacy draft and listing. Clean Release build and local packaged UI exports, settings restart and shutdown passed. WACK passed overall with an optional blocked-executables failure and analyzer limitations. See RELEASE.md for evidence, hardware scope, remaining high-contrast, DPI, Narrator and focus checks, K2 risks and required follow-up.

Store association, approved artwork, public support and policy details, final distribution review, MSIXUPLOAD, clean install and uninstall testing and associated WACK remain open. Do not submit or advance to Phase M. Commit suggestion “Prepare Phase L local x64 release and document Store validation gates”. Push and live hash verification are recorded separately in the checkpoint report.
