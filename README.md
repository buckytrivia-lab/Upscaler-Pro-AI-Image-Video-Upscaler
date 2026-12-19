# Upscaler Pro – AI Image & Video Upscaler

**Two workspaces.** Image Upscale opens first. Add one or more PNG or JPEG files, drop files or folders, or use Add folder. Enable Include subfolders before importing nested files. Video Upscale has its own queue. Both queues share one processing slot. Importing the same absolute path again is blocked. Copies, names in different folders and different extensions stay distinct. A single summary explains partial imports.

Upscale images starts a sequential batch of queued items. Changes affect jobs that have yet to start. Pause after current leaves remaining jobs queued. Retry requeues a failed file. X cancels an active job or removes an inactive entry. Clear all keeps the active job. Neither deletes media. Image Compare opens the saved result and source in a resizable Slider or Side-by-side window. Drag to pan, use the wheel to zoom and press Escape to exit fullscreen.
Settings above Enhancement saves System, Light or Dark appearance and a shared output folder. Clear the path to use the Windows Downloads folder under Upscaled. Save commits changes, including Reset to defaults. Cancel discards previews. Each workspace can override Save to until restart or Use default folder.

Images use Enhanced Quality (QuickSRNetLarge) by default or Fast Upscale (QuickSRNetSmall). Both models ship with the app and run offline. The app verifies the assets automatically and uses DirectML with CPU inference fallback. Every export runs native 4× AI inference, then reduces the result for 2× or 3× output. AI-generated details may differ from the original.

Phase C processes images at source resolution in overlapping tiles. Both models exported 640 × 480, 720p and 1080p at 2×, 3× and 4× on CPU and DirectML. DirectML also passed 1440p and 4K inputs at 2×. Larger outputs depend on memory, encoder and disk capacity. Full input and final image buffers must fit in memory. Tile progress covers inference only. Encoding and validation follow. See PERFORMANCE.md for measured timings.

Run the model regression with `dotnet run --project tests/Images -c Release -- "<path to quicksrnetlarge.onnx or quicksrnetsmall.onnx>" "<photo larger than 128 pixels>"` after restoring the solution. See PERFORMANCE.md for test sources.

Choose a local still PNG or JPEG, select 2×, 3× or 4× and PNG or JPEG, check Save to and click Upscale images. Open output folder uses that row’s saved export. Keep transparency with PNG. Export produces 8-bit sRGB at 96 DPI without original metadata. Existing files are preserved.

Run the native image regression with `dotnet run --project tests/Images -c Release`. Run the independent provider probe with `dotnet run --project experiments/Runtime -c Release` after restoring the template packages, including Microsoft.Windows.AI.MachineLearning 2.5.103. Model experiments take a local checkpoint or ONNX path after `--`. See MODEL_LICENSES.md for exact assets. Only the two approved QuickSRNet releases and their notices belong in source control. Exclude other weights and generated data.

Manual verification remaining on packaged Debug and Release builds: check picker parenting and cancellation, keyboard navigation, reopening exported images, closing mid-export, low disk and access-denied scenarios. Inspect color-managed photos and alpha edges before broader format claims.

Open the existing .slnx in Visual Studio with WinUI, .NET 10 and Windows SDK support. Restore the template packages, select x64 and build Debug or Release. From Visual Studio Developer PowerShell run:

    msbuild (Get-Item *.slnx).FullName /restore /t:Build /p:Platform=x64 /p:Configuration=Debug

Use Release for the second configuration. Launch the packaged project from Visual Studio for manual checks. Building alone does not validate launch, publishing or Store certification.

Start with [session rules](AGENTS.md) and [shared standards](WINDOWS_APP_STANDARDS.md). See [progress and gates](ROADMAP.md), [product and architecture](ARCHITECTURE.md), [measurements](PERFORMANCE.md) and [licensing](MODEL_LICENSES.md).

## Video Upscale · Phase F

Choose Add videos, Add folder or drop local files. Choose MP4 / AVI · Details for compatibility information. Windows checks the streams and timing in the background before adding files. Large videos can take time to check. Unsupported files stay outside the queue. A valid file can still need a lower output scale.

- Tested video inputs include progressive 8-bit SDR H.264 MP4 (Baseline, Main, High) and uncompressed RGB24 AVI. Use constant timing, square pixels and no rotation.
- Silent video stays silent. Tested audio includes mono and stereo AAC at 44.1 and 48 kHz, mono PCM at 44.1 kHz and stereo MP3 at 48 kHz. Six-channel AAC is downmixed to stereo. Audio is encoded as AAC. Native decoding, track layout and timestamps must pass validation.
- A container name alone does not guarantee support. The tested H.264 AVI, WMV and VP8 WebM files failed validation. MOV, M4V and MKV are inspected without a general support claim. HDR, interlace, unsupported bit depths, variable timing and extra tracks are excluded.
- Fast Upscale (QuickSRNetSmall) is the video default. Choose Enhanced Quality (QuickSRNetLarge) to prioritize detail. Both work offline. Video requires a successful DirectML model run. Image CPU fallback is unchanged. Processing times can substantially exceed playback time.
- Select 2×, 3× or 4×, video quality and Save to. Output is H.264 MP4 with even dimensions up to 3840 × 2160 or portrait equivalent, subject to device, encoder, memory and disk checks. Hardware encoding is requested when available. The encoder is independent of GPU AI acceleration.
- Start Upscale videos. The app checks the source, processes frames, finalizes and reopens the full output before publishing. The bar shows frame work. Estimates exclude finalization and verification. Use X to cancel a running file or remove a row. Retry requeues a failed or cancelled video. After export, choose the binoculars to compare the source and saved MP4. Restore missing or changed files to their original paths before comparing.

See PERFORMANCE.md for the measured results and ROADMAP.md for the remaining manual checks.

### Compare exported videos

Side-by-side opens paused with the original on the left. Press Play to start both videos, or seek on the shared timeline. Select Slider to move the divider during playback. Drag the picture to pan and use the wheel or +/− to zoom. Fit shows the whole frame. 100% maps enhanced pixels to display pixels and Detail uses 200%. Escape exits fullscreen.

Only the original supplies audio. Silent clips disable audio controls. Windows must be able to play and seek both files together. Comparison does not run the AI model again. The timeline stops at the shorter duration to allow for audio padding. If playback fails, verify both files still open, close other playback windows and check Windows codec and graphics driver support.

## Import and recovery

PNG and JPEG imports check the container and decode the pixels before queue admission. An incomplete download may need to finish or be downloaded again. If a file moves after export, restore the unchanged original and result to their original paths for comparison. Keep both files until comparison is finished.

Video requires a successful DirectML model run. If unavailable, check the graphics driver and restart. Images retain CPU inference. A compatible extension alone cannot establish video support. Variable frame timing outside tolerance, rotated tracks and unverified codecs remain unsupported. Export speed depends on the adapter, model and both resolutions. If free space cannot be verified, select a writable destination with sufficient space.
