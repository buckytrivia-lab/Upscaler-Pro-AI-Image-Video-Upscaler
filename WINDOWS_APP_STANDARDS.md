# Windows app development standards

Use these checks from the first working screen onward. Apply them to features in the approved scope. Follow the project's technology, privacy and Git rules.

## Themes and controls

- Centralize colors in shared WinUI theme dictionaries. Use `ThemeResource` for values that change at runtime. Support Light, Dark, System and Windows high contrast.
- Test both mismatched combinations of Windows and app themes. Change themes while a dialog is open, cancel the preview, then save a different theme and restart.
- Check normal, pointer-over, pressed, selected, focused and disabled states. A background setter alone may be overridden by the control template. Keep primary actions visibly accented with legible text on hover and press.
- Check buttons, combo boxes and their flyouts, toggles, checkboxes, expanders, tabs, tooltips and dialogs. Use the workspace accent consistently in Settings.

## Window and layout

- For custom title bars, synchronize caption colors on load and when the root's actual theme changes. Check minimize, maximize, restore and close when active, inactive, hovered and pressed. Preserve dragging, resizing and Snap Layouts.
- Check narrow and maximized windows and 100%, 125%, 150% and 200% scaling where practical. Keep primary actions reachable. Set sensible minimum sizes, allow content to scroll when necessary and prevent clipping or overlap.
- Trim long filenames and paths with ellipses and expose full values in tooltips. Verify keyboard order, visible focus and accessible names for icon buttons.

## Queue and processing

- Support native pickers and drag-and-drop. Append new files, prevent duplicates and show thumbnails, type, size, dimensions and duration when available. Label unavailable metadata honestly.
- Offer individual removal, Clear queue and Clear finished. These actions only change lists. Recalculate counts, totals and estimates immediately.
- Separate estimates from measured results. Warn about likely size increases. Make skipping optional and keep skipped items queued.
- Cover empty, ready, processing, paused, completed, failed and cancelled states. Keep work asynchronous, disable conflicting actions and report per-file and overall progress.
- Support cancellation and pausing after the current job. Isolate batch failures, allow retry and explain recovery for corrupt, inaccessible or unsupported inputs without displaying raw exceptions.

## Settings and persistence

- Keep the Settings gear in the top-right toolbar. Use a native dialog with General, Processing, History and About sections as appropriate. Provide Save, Cancel and Reset to defaults. Revert previews on Cancel.
- Restart Debug and Release builds to verify appearance, destination, processing defaults, custom presets, history preference and history. Use source-generated System.Text.Json metadata for trimmed .NET builds.
- Distinguish missing settings from unreadable or incompatible data. Preserve unreadable data and disclose when changes cannot persist. Save atomically.
- Show output filenames, timestamps and relevant results in local history. Allow disabling recording and clearing history independently. Never delete media when clearing history.

## File safety and performance

- Preserve originals. Create exclusive temporary files, validate output before reporting success and publish with collision-safe unique names. Clean up only temporary files belonging to the current job.
- Test low disk space, missing destinations, filename collisions, cancellation, closing mid-job and recovery. Verify original files remain unchanged.
- Detect runtime capabilities, prefer supported acceleration and use controlled software fallback where feasible. Distinguish a hardware preference from verified GPU use.
- Bound concurrency and memory. Avoid repeated decoding and whole-video buffering. Dispose streams, images, media and GPU resources promptly.

## Microsoft Store

- Use an independent identity and replace all template artwork. Keep the short in-app name separate from the exact reserved product name.
- Match `Package/Properties/DisplayName` to Partner Center, including case, spaces, punctuation and Unicode characters. Preserve en dashes and XML-escape ampersands as `&amp;`. Check related visual display names.
- Use Visual Studio MSBuild for Release x64 packaging. Open the final MSIXUPLOAD, extract its MSIX and verify the actual manifest name, publisher, publisher display name, product display name, version, architecture and capabilities. Check the resource map against the package identity.
- Verify Release startup, resource loading and persistence. Run the Windows App Certification Kit against the intended package. Confirm the report identity and record optional failures even when the overall result passes.
- Never invent credentials, reuse another product's identity or weaken Windows security.

## Efficient development

- Read project instructions and relevant documentation first. Use one agent unless authorized otherwise. Reuse proven patterns, keep dependencies minimal and preserve approved UI and working features.
- Use focused checks during development and full regression tests plus Debug and Release builds at relevant milestone boundaries. Aim for zero errors and warnings. Repeat successful checks only when there is a technical reason.
- Keep progress reports concise. Record executed checks, limitations and remaining manual work separately. Keep handoff documentation current.

## Appendix for a future AI upscaler only

This section applies exclusively to a separate upscaler project. It adds no dependencies or requirements to Video Compressor Pro.

- Prove local inference on Windows 11, Ryzen 5 4600H, GTX 1650 and 16 GB RAM before investing in advanced UI. Evaluate ONNX Runtime and DirectML, CPU fallback and compatibility beyond CUDA. Avoid a mandatory Python runtime.
- Verify commercial redistribution rights for models and dependencies. Assess Store package size early and inform users before large model downloads.
- Use overlapping tiles sized to available memory. Recover gracefully from GPU memory exhaustion. Check tile seams, aspect ratio, transparency, EXIF orientation, color profiles, HDR and bit depth.
- Stream video through bounded buffers. Preserve timestamps, variable frame timing, audio and sync. Check temporal flicker and estimate disk requirements before large jobs.
- Show original and output dimensions with synchronized zoom, pan and comparison previews. Explain that generated detail may differ from the original scene.

## Shared Git and sandbox safeguards

- At session start compare working directory, repository root, branch and both remote URLs with the approved workspace. Stop on mismatch. Check effective Git author and email including configuration origins and overrides. Distinguish the Windows profile, executing sandbox account, Git author and authenticated hosting account. Never infer authentication from authorship or reveal secrets.
- Verify source write access without changing source contents. Use optional locks disabled for read-only Git checks. Before Git writes, verify the repository root, fetch and push URLs and active branch against the approved project. Execute staging, commits and pushes directly in PowerShell. Request sandbox approval whenever required. Keep branch changes, merges, configuration and credentials outside this authorization. Never weaken security or copy identities or project configuration between products.
- Require future sessions to read both AGENTS.md and WINDOWS_APP_STANDARDS.md. Retrieve shared standards read-only from approved sources and report conflicting versions.

## Autonomous correction rule

Within an approved milestone, independently fix minor syntax, XML, XAML, compilation and configuration errors and in-scope bugs. Preserve product scope, architecture, package identity, security and existing functionality. Verify the correction and document material findings. Routine fixes need no new approval. Stop for genuine blockers, security restrictions, destructive changes, significant architectural decisions or work outside authorization.

## Mandatory Git checkpoints and remote synchronization

- Verify repository, branch, remote, working tree and Git write permissions before development.
- Never begin a new development batch while previous completed work remains uncommitted or unpushed, unless the user explicitly authorizes it.
- Every completed milestone must have a Git checkpoint.
- Prefer separate commits for each milestone with meaningful commit messages.
- Push completed milestone commits to the correct remote branch.
- After pushing, compare the full local hash from `git rev-parse HEAD` with the live branch hash from `git ls-remote --exit-code origin refs/heads/<branch>`. Check working tree status and stop on any synchronization discrepancy.
- Never assume that a successful local build means the work is safely backed up.
- Stage only files in scope. Before committing, review the complete staged diff and check it for credentials, secrets, model weights, temporary files and generated build artifacts.
- Never modify unrelated repositories or force-push without explicit user approval. Never bypass security restrictions.

### Unattended development

Before authorizing multiple milestones without user supervision:

- Establish a working Git commit and push workflow.
- Verify whether the agent has the necessary Git permissions.
- If Git writes require approval, request it through the sandbox. If access remains blocked, stop at the checkpoint and report the pending steps.
- Do not silently accumulate multiple uncommitted milestones.
- Any exception must be explicitly approved by the user.

### Milestone completion reporting

Track these independently:

- Implementation completed.
- Build verification passed.
- Automated tests passed.
- Manual verification completed or pending.
- Git commit created.
- Remote push verified.

A milestone must not be described as fully secured until its remote synchronization is verified.

### Shared standards inheritance

This rule is mandatory for all current and future Windows application projects.

Every new project must inherit the latest approved WINDOWS_APP_STANDARDS.md, including lessons learned from previous projects.

Do not modify previous repositories without explicit authorization.

## Mandatory packaged startup verification

- Successful compilation does not establish that an application is functional.
- Packaged application deployment, activation and startup verification are mandatory milestone acceptance checks.
- Test affected features end-to-end whenever applicable.
- Verify application startup after changes to manifests, dependencies, runtime configuration or packaging.
- Never report runtime verification as passed based solely on automated unit tests or successful builds.
- Explicitly distinguish compilation, deployment, activation and functional verification.
- Validate the native executable's embedded app.manifest separately from Package.appxmanifest. Check SideBySide and AppModel-Runtime events if registration succeeds but activation fails.

- When new managed code becomes reachable in trimmed Release, check the deployed .deps.json as well as DLL presence. An incremental layout may retain stale dependency metadata. If startup or first use fails, rebuild the affected configuration, redeploy and exercise the failing path again.

## Reusable tiled processing checks

Verify boundaries against an independent single-window reference and a shifted grid. Test odd dimensions, alpha and partial edges. Separate cold setup, inference and publication timings. Label process working set and device-wide memory separately. Distinguish completed tiles from completed files. Test cancellation and provider recovery after actual work has begun and document fault injection separately from hardware failures.

## Native media import and export lessons

- Use normalized full paths with Windows case-insensitive comparison per queue. Reserve a path only after inspection succeeds. Never report a metadata or decoder failure as a duplicate. Consolidate batch errors by reason and avoid popups on all-success imports.
- A picker extension and Shell properties are not stream validation. Distinguish container recognition, readable metadata, decodable streams and safe export. Inspect native metadata before conversion. Reject unverified transformations, preserve audio and timing, and reopen completed media before publication.
- Test real containers separately from renamed extension probes. When changing a named XAML control's type, regenerate stale XAML bindings if the incremental compiler retains an old cast. Keep packaged test drivers opt-in and out of normal builds.

## Import feedback and native dialogs

- Validate actual streams off the UI thread before reserving a queue path. Keep source rejection separate from output settings that can be corrected. Never count rejected items. Report detected metadata, unknown fields and corrective actions in one scrollable summary. Avoid exposing unnecessary paths.
- Share one compatibility description between guidance and errors. Acknowledge successful imports through the queue without a modal dialog.
- Assign the themed native accent style explicitly to the relevant ContentDialog action, including a sole Close action. Check the rendered button, hover, press, keyboard focus, disabled state and contrast themes in the packaged application. App-level accent brushes alone do not prove the effective dialog style.

## Media reliability checks

Validate the encoded test fixture itself before relying on a negative test. Native encoders may normalize intended variable timestamps. Check cancellation after final validation at each collision-safe publication attempt. Test shutdown through the native window close request while processing, since direct programmatic close may bypass the cancellable closing event. Keep diagnostic logs free of personal paths and native error strings containing media names.

## Packaged UI verification lessons

- Resolve native dialog actions with application-specific theme keys. Inspect effective button brushes after the template loads, including an explicit app theme opposite the system appearance. Use Windows highlight and highlight-text colors in high contrast.
- Verify Windows accessibility event subscriptions in the packaged desktop process. If an event is unavailable, sample current settings on activation and theme changes. Never make startup depend on an optional notification.
- Isolate UI test preferences from user settings. Test preview, Cancel, Save and restart using the real dialog and store. Keep screenshots and diagnostic output outside tracked files.
- Measure repeated media window opens and closes after warm-up. Include pending seeks, recovery time, settled handle counts and exclusive file reopen checks. Report forced collection separately and never add forced collection to production as a leak remedy.

## Endurance diagnostics and window ownership

- Register cleanup before asynchronous loading begins. After each await, verify that the destination is still live and owned by the same request. A stale failed request must never remove a newer window for the same item.
- In isolated packaged tests, timestamp individual native cleanup calls. Use a watchdog independent of the dispatcher and bound each wait. Never terminate a normal user process as a test timeout.
- For playback checks, observe the media clock advancing with a deadline. An enabled Play button or a fixed sleep is insufficient. Record player and buffering state on timeout.
- Compare warm, repeated and idle resource counts. Report private memory, handles and threads separately. Exclusive file reopen and weak references provide additional evidence about ownership. A successful rerun alone cannot identify an earlier crash.
