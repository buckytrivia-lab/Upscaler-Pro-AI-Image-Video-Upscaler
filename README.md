# Upscaler Pro – AI Image & Video Upscaler

Private Windows 11 desktop project for offline image and video super-resolution. M4 supports conventional single-image resizing. AI tests are isolated from the app. Video and production AI processing are not implemented.

Choose a local still PNG or JPEG, select 2×, 3× or 4× and PNG or JPEG, then choose an output folder. Keep transparency with PNG. Export produces 8-bit sRGB at 96 DPI without original metadata. Existing files are preserved.

Run the native image regression with `dotnet run --project tests/Images -c Release`. Run the independent provider probe with `dotnet run --project experiments/Runtime -c Release` after restoring the template packages, including Microsoft.Windows.AI.MachineLearning 2.5.103. Model experiments take a local checkpoint or ONNX path after `--`. See MODEL_LICENSES.md for exact assets. Keep weights and generated data out of source control.

Manual verification remaining on packaged Debug and Release builds: check picker parenting and cancellation, keyboard navigation, reopening exported images, closing mid-export, low disk and access-denied scenarios. Inspect color-managed photos and alpha edges before broader format claims.

Open the existing .slnx in Visual Studio with WinUI, .NET 10 and Windows SDK support. Restore the template packages, select x64 and build Debug or Release. From Visual Studio Developer PowerShell run:

    msbuild (Get-Item *.slnx).FullName /restore /t:Build /p:Platform=x64 /p:Configuration=Debug

Use Release for the second configuration. Launch the packaged project from Visual Studio for manual checks. Building alone does not validate launch, publishing or Store certification.

Start with [session rules](AGENTS.md) and [shared standards](WINDOWS_APP_STANDARDS.md). See [progress and gates](ROADMAP.md), [product and architecture](ARCHITECTURE.md), [measurements](PERFORMANCE.md) and [licensing](MODEL_LICENSES.md).
