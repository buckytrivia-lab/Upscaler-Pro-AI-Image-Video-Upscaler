# Upscaler Pro – AI Image & Video Upscaler

Private Windows 11 desktop project for offline image and video super-resolution. Home and Image upscaler support one image at a time. Choose or drop a PNG or JPEG. After exporting, drag the divider to compare the source and saved result. Recent opens one of the last three outputs from this session as a new source. The Settings button above Enhancement changes appearance for the session. Video and Queue are unavailable layouts. Tiling is pending.

Images up to 128 × 128 use General AI (QuickSRNetLarge) by default or Fast (QuickSRNetSmall). Both models ship with the app and run offline. The app verifies the assets automatically and uses DirectML with CPU inference fallback. Every export runs native 4× AI inference, then reduces the result for 2× or 3× output. AI-generated details may differ from the original.

Run the model regression with `dotnet run --project tests/Images -c Release -- "<path to quicksrnetlarge.onnx or quicksrnetsmall.onnx>" "<photo larger than 128 pixels>"` after restoring the solution. See PERFORMANCE.md for test sources.

Choose a local still PNG or JPEG, select 2×, 3× or 4× and PNG or JPEG, then choose an output folder. Keep transparency with PNG. Export produces 8-bit sRGB at 96 DPI without original metadata. Existing files are preserved.

Run the native image regression with `dotnet run --project tests/Images -c Release`. Run the independent provider probe with `dotnet run --project experiments/Runtime -c Release` after restoring the template packages, including Microsoft.Windows.AI.MachineLearning 2.5.103. Model experiments take a local checkpoint or ONNX path after `--`. See MODEL_LICENSES.md for exact assets. Only the two approved QuickSRNet releases and their notices belong in source control. Exclude other weights and generated data.

Manual verification remaining on packaged Debug and Release builds: check picker parenting and cancellation, keyboard navigation, reopening exported images, closing mid-export, low disk and access-denied scenarios. Inspect color-managed photos and alpha edges before broader format claims.

Open the existing .slnx in Visual Studio with WinUI, .NET 10 and Windows SDK support. Restore the template packages, select x64 and build Debug or Release. From Visual Studio Developer PowerShell run:

    msbuild (Get-Item *.slnx).FullName /restore /t:Build /p:Platform=x64 /p:Configuration=Debug

Use Release for the second configuration. Launch the packaged project from Visual Studio for manual checks. Building alone does not validate launch, publishing or Store certification.

Start with [session rules](AGENTS.md) and [shared standards](WINDOWS_APP_STANDARDS.md). See [progress and gates](ROADMAP.md), [product and architecture](ARCHITECTURE.md), [measurements](PERFORMANCE.md) and [licensing](MODEL_LICENSES.md).
