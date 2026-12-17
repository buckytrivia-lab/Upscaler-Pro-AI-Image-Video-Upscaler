# Upscaler Pro product and architecture

## Current product contract — phases A through E

This section supersedes conflicting historical notes below. All user-facing image and future video upscaling must run a validated AI model. Conventional scaling is internal only. Never offer it after inference failure. The image workspace calls UpscaleAsync with the selected enhancement. General AI uses QuickSRNetLarge, Fast uses QuickSRNetSmall. A failed DirectML session retries genuine CPU inference. Output status identifies the actual model and provider.

Use pinned v0.69.0 package resources, no network. Resolve the chosen graph and external weights into versioned LocalCache/Models storage on demand. Reuse valid copies and repair missing or damaged files via exclusive temporary writes and atomic moves. Validate file lengths, SHA-256 and tensor contract before inference. An invalid package and invalid cache require repair. No file picker or user runtime configuration.

Apply limited RGB edge-preserving smoothing before inference for coarse baseline JPEG quantization tables. This reduces block artifacts at the cost of some texture. Never alter the comparison original. Native 4× output is coverage-averaged for 2× and 3×. Up to 128² per source until C. Settings is a gear plus text above Enhancement on image and video pages. Phase B adds persistent General settings and visible Save to controls before export. Phase D adds pre-export previews and inspection modes. Queue rows and their rightmost X remain M11.

## Baseline and boundaries

One packaged C# WinUI 3 XAML project, net10.0-windows10.0.26100.0, template minimum 17763, target Windows 11 x64. App activates MainWindow and navigates RootFrame to MainPage. Release publish enables trimming and ReadyToRun. Preserve the template identity until authorized Store association. Review existing runFullTrust and systemAIModels declarations before distribution. Neither establishes runtime capabilities.

Build a free, independent, offline desktop app with all validated initial features unlocked. No ads, watermarks, artificial limits, cloud inference, paid requirements, FFmpeg or required Python, CUDA, RTX, NPU or Copilot+ hardware. Only genuine model inference qualifies as AI. Label conventional resizing separately. Target quality, detail preservation, temporal stability, audio sync and transparent costs across diverse PCs.

## Proposed boundaries

Use modular MVVM within one project until separation has measurable value. Views handle interaction and native window ownership. ViewModels manage commands, state and cancellation. Domain job specifications describe immutable inputs, settings and output intent. Keep decoding, encoding, capability discovery, model management, inference, tiling, scheduling, file publication, settings and metrics independent of views. Share inference between images and frames where practical. Justify native interop individually.

- Image path. Import, validate signature and dimensions, inspect metadata, decode, normalize EXIF orientation and color representation, preprocess, scale conventionally or infer, reassemble tiles, apply supported postprocessing, encode, reopen and validate before publication. Preserve alpha, profiles and bit depth where supported. Reject or explain unsupported transformations before loss.
- Video path. Inspect tracks, stream decoded frames or surfaces through bounded buffers, preprocess, infer, reassemble, postprocess and encode in timestamp order. Preserve variable timing and aspect ratio. Copy compatible audio or re-encode, mux and validate duration, sync and decodability. Never silently tone-map HDR or reduce depth. Prove correctness before GPU surface sharing.
- File safety. Preflight free space and destination access. Create exclusive per-job temporary files in destination, validate dimensions, format and readable pixels or streams, then move without overwrite and retry unique suffixes on collision. Examples include Beach photo-upscaled-4x.png and Family trip-upscaled-4K.mp4. Preserve originals and completed outputs. On failure, cancellation or close, drain work and clean only owned temporary data. Isolate batch errors.
- Resource policy. One active job initially. Bound queues, allocations and caches, minimize copies, reuse sessions and buffers and release handles promptly. Measure available VRAM and shared memory. Benchmark overlap and 128/256/512 tiles per model. On exhaustion reduce tile size where safe, recover from device loss or incompatible drivers and report fallback or unsupported operators. Verify decode, image processing, inference and encode acceleration independently. Test NVIDIA, AMD and Intel where available.

## UI contract

Reviewed all four numbered PNGs in `%USERPROFILE%\Downloads\AI Upscaler – WinUI Mockup (Image + Video)-png`. Use the left navigation rail with an orange selection bar, paired Home cards above Recent, large comparison panes beside stacked controls, and queue rows beside overall progress and destination cards. Preserve hierarchy, spacing and responsive rounded cards, charcoal dark surfaces, Fluent controls, clear typography and orange #FF801D. Centralize ThemeResource dictionaries for Light, Dark, System and high contrast. Verify all control states, keyboard access, focus, scaling and accessible names per shared standards. Use Upscaler Pro in the finished shell. Native navigation has Home, Image upscaler, Video upscaler, Queue and Presets. Settings uses the top-right gear.

1. **Home.** Two prominent illustrated image and video cards with short explanations, validated formats, Choose images or Choose videos and drop targets. Keep decorative art distinct from results. Recent shows only real jobs with thumbnail when available, filename, type, scale, status and navigation. Use an honest empty state.
2. **Image upscaler.** Large comparison, filename, thumbnail strip, Add images, native picker, drop, deduplication and individual removal. Enhancement panel offers validated models or conventional mode, 2×/3×/4× or custom dimensions with aspect lock by default. Show denoise, detail, sharpening and model options only when supported. Output panel shows validated PNG/JPEG, optional validated WebP or others, relevant quality, dimensions, reliable size estimate and destination. Upscale selected or all. Defer 8× and face restoration until approved and validated.
3. **Video upscaler.** Filename, dimensions, frame rate, duration, codec and Change video. Large timestamp-selectable comparison with matching frames and short processed sequence where feasible. Same validated scaling choices plus standard resolution targets, supported denoise and sharpening. Output settings target MP4 H.264/AAC, optional HEVC, acceleration preference, encoding quality, video bitrate, audio bitrate on re-encode and destination. Summarize output dimensions and reliable size/time estimates. Start upscaling or Add to queue. Validate 4K per device and encoder. No unverified 8K claims.
4. **Queue.** Shared image/video rows show thumbnail, filename or batch, type, scale, output dimensions, status, measurable progress and reliable remaining time. Add an X in a dedicated final column on every queue row, after the status and any Open, Pause or Retry action. Keep it visible at narrow widths, keyboard accessible and labelled with a state-specific accessible name and tooltip. Each X operates only on its own item. Waiting, completed, failed, cancelled or skipped entries use Remove from queue, affecting only the list. Processing and paused entries use Cancel job with confirmation where appropriate. Keep cancellation separate from removal. Wait for safe shutdown and temporary cleanup before removing active entries. Never delete media.

Comparison uses actual selected content, model and settings. Align aspect-correct original and enhanced views with dimension labels, draggable divider, synchronized zoom/pan, Fit, 100% and side-by-side inspection. Show progress, cancel obsolete requests and reject stale results. Cache by source revision, frame timestamp, model version and settings with bounded retention. Never blur the original. Explain that generated detail may differ from the scene. Inspect sequences for flicker.

Queue states include Waiting, Processing, Paused, Completed, Failed, Cancelled and applicable Skipped. Support retry, reorder waiting, clear queue or finished, pause after current, pause/resume/cancel all and open completed output or folder. Expose active pause/resume only after validation. No implied interrupted recovery. Recompute total, completed, running and waiting counts, elapsed time, speed and measured GPU utilization/memory where available. Weight overall progress by predicted work time from measured throughput for each configuration and pixel/frame count. Label the estimate and use counts plus current progress when weights are unavailable.

Presets require validated configurations, distinguished as image, video or shared. Candidates include fast, balanced, maximum quality, photo, anime, old footage, 720p to 1080p or 4K and 1080p to 4K. Support custom save, edit, rename and delete.

Native Settings dialog has General, Processing, History and About. Include theme, separate output folders, default format/model, acceleration, adapter, memory, tile and temporary storage preferences when supported. Include history opt-out and clearing without media deletion, version, notices and Store review integration. Save atomically, Cancel reverts previews and Reset restores defaults. Preserve unreadable settings and test trimmed Release persistence.

## Open decisions

Evaluate Windows ML, ONNX Runtime, DirectML, CPU and optional providers with isolated tests. Compare Microsoft VideoScaler and model candidates in MODEL_LICENSES.md. Assess WIC and Windows.Graphics.Imaging, Media Foundation Source Reader/Sink Writer, Windows.Media.Transcoding, D3D11/12 and justified Win2D. Resolve operator coverage, provider deployment offline, quality, overlap, model distribution, color fidelity, encoder availability, audio passthrough, preview caching and pause boundaries with evidence. No production selection at M1. Development-only Python conversion requires separate justification and approval.

Store association must use the exact reserved Upscaler Pro – AI Image & Video Upscaler name. Use independent branding, transparent hardware and privacy disclosures and verified Partner Center values only. Follow shared MSIX inspection and certification checks.

## M2 runtime choice

Use Windows ML's packaged ONNX Runtime with explicit DirectML and CPU sessions for model evaluation. These are complementary layers per [Microsoft's runtime overview](https://learn.microsoft.com/en-us/windows/ai/models). This path reuses the template cache, supports offline operation here and avoids an extra standalone ORT distribution. Dynamic provider acquisition is unnecessary and the development OS build 22631 predates 24H2. Use sequential execution and disable memory patterns for DML. Validate operator placement with fallback disabled, then retry explicitly on CPU if justified. Skip the Microsoft software adapter (invalid DML handle during discovery). No production integration or claims for other devices yet.

## M3 feasibility selection

QuickSRNetSmall FP32 4× is the initial M5 candidate given local CPU/DML compatibility, published model license and chart results. Fixed 128² RGB input to 512² RGB output requires explicit boundary handling. Limit initial tests to supported dimensions until tiling. Verify photos, seams and release rights before production. General x4v3 is excluded pending weight rights and quality review.

## M4 implementation

MainWindow passes its owner to MainPage for HWND-bound Windows.Storage pickers. Page event handlers coordinate selection, busy state and close cancellation. No full workspace or navigation redesign. Extract view state into MVVM when building the multi-item workspace. Imaging/ImageProcessor.cs is UI-independent. It inspects the actual codec, guards PNG depth and animation headers, uses Windows.Graphics.Imaging Fant scaling with EXIF orientation and sRGB conversion, and exports to an exclusive same-directory temporary file. Re-decode and verify codec and dimensions before non-overwriting publication. Cancellation is cooperative until the final move. Source and destination can share a directory.

One active resize, one whole-frame path. Reject output buffers above the smaller of 512 MiB and one eighth of GC-reported available memory. This is a per-buffer safeguard, not a total memory bound. Local free-space check estimates uncompressed bytes plus 16 MiB. Network free space, crash cleanup, ICC fidelity, physical DPI preservation and metadata round-trip are outside verified coverage. PNG supports transparency. JPEG rejects nonopaque PNG pixels and uses the platform default quality. Export converts to 8-bit sRGB at 96 DPI and drops source metadata as disclosed in the UI.

## M5 single-image inference

ImageProcessor accepts optional AiOptions and shares its single-job gate, decoder, validation, cancellation and publication with conventional resizing. The app uses the Windows ML runtime delivered by the existing App SDK. The separate regression executable resolves the same 2.5.103 package from the restored cache. Model selection is explicit and session-local. Verify the graph and external data by size and SHA-256 before loading. Require the expected FP32 input and output names and dimensions.

Decode orientation-correct straight BGRA in sRGB, convert RGB to normalized NCHW, replicate right/bottom edges up to 128², run native 4×, crop to oriented dimensions times four, reject nonfinite values, clamp and round. Replicate alpha separately without neural interpolation. Transparent edges and hidden RGB need further inspection. Larger inputs use conventional scaling until M6. No automatic substitution of conventional output for AI.

DirectML adapter 0 uses sequential execution with implicit CPU fallback disabled. On provider errors dispose the session and explicitly retry CPU unless cancelled. Cancellation signals RunOptions and checks conversion and publication boundaries. UI reports processing stages and final engine. One session per export in M5. Measure reuse and memory in M6.

## M7A shell and mockup implementation

Native NavigationView and TitleBar host four reference layouts. XAML theme dictionaries provide shared surfaces and local control-state brushes. The gear previews Light, Dark and System for this session. Save keeps the selection until exit, Cancel reverts it and Reset selects System. Persistent settings remain M12.

Home uses decorative vector artwork and up to three real session exports. One source is active at a time. The image workspace uses the existing M5 processor and compares the original with the decoded published file using a clipped layer and keyboard-accessible slider. Changing source, scale, format or model clears the comparison. Pre-export inference, zoom/pan, multiple images and batch controls remain for M7 after M6.

Video and Queue are unavailable views, with no fake jobs or model results. Implement the final right-edge X on every real row at M11, after other actions, with the cancellation and media safety rules above.
