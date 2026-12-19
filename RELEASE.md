# Phase L release record

## 1.0.0.0 x64 — local checkpoint, Store upload blocked

Baseline main 44dc65f. Release build using Visual Studio MSBuild x64 with GenerateAppxPackageOnBuild=true, UapAppxPackageBuildMode=SideloadOnly, AppxBundle=Never and AppxPackageSigningEnabled=false. Final build had zero warnings and errors. This unsigned artifact is for local inspection only. Do not submit it or install an untrusted certificate.

- Local file under artifacts/Local/Upscaler Pro – AI Image & Video Upscaler_1.0.0.0_x64_Test/Upscaler Pro – AI Image & Video Upscaler_1.0.0.0_x64.msix
- 72,039,068 bytes. SHA-256 0E3F7612EAC147251AB3712A7B6994D2100B041694B2DB3D1A66605F3409F56A. Artifacts and diagnostic reports stay out of Git.
- Development identity be706ace-daf2-4730-a08d-062f58af1f3b, CN=Latheef, display publisher Latheef. No Partner Center association verified. Display name and visual name decode to Upscaler Pro – AI Image & Video Upscaler. Embedded executable identity UpscalerPro.app. XML parsed, MakeAppx extraction succeeded and MakePri resource map matched the development identity.
- Windows.Desktop and Universal declare minimum 10.0.17763.0. Desktop MaxVersionTested 10.0.26100.0. This is a manifest floor only. Tested Windows 11 Pro x64 build 22631. Do not claim Windows 10 coverage. Framework dependency Microsoft.WindowsAppRuntime.2 minimum 2.7.2.0. Self-contained .NET 10.0.16. Full-trust desktop entry point with runFullTrust and systemAIModels. Desktop access supports native media and local files. Confirm whether systemAIModels is needed for the ML package before submission. No system AI model download is part of the app workflow.
- Direct build references pinned to previously resolved versions. Release disables trimming and excludes both SDK projections from ReadyToRun to retain unmodified Microsoft binaries. Check the hashes again on every packaging machine. Review notice paths when updating any package or SDK. The 26100 SDK license files and the audited runtime pack are required on the build host.
- Inspected extracted payload. One executable, no standalone dump tool, harness, benchmark media, external codecs or experimental weights. Microsoft runtime support DLLs remain. Four model files verified against MODEL_LICENSES.md. Both BSD notices matched source and all 17 license-directory entries were present. See THIRD_PARTY_NOTICES.md and MODEL_LICENSES.md for distribution conditions.
- All nine artwork files were inherited from the blank app. StoreLogo and square logos still show template artwork. Replace the template set with approved publisher-owned assets and verify the taskbar, Start, splash and Store renderings. Passing a technical branding check does not clear this requirement.

## Local verification

Windows retained the existing development registration. Copied extracted payload files to its Release layout and compared their hashes. No signed MSIX installation was performed. Three stale layout files (createdump.exe, runtimeconfig.dev.json and vs.appxrecipe) were isolated outside the registration before WACK. None were in the MSIX.

Normal app activation, picker imports and genuine AI exports succeeded. The 128-pixel fixture produced a 512 × 512 PNG of 482,154 bytes. A short 640 × 480 clip produced 1280 × 960 MP4 of 213,108 bytes. The UI reported Fast Upscale, DirectML and 4.14 processing FPS for this short fixture. This is not a speed forecast. A native picker left open during automation was dismissed. Both normal closes then returned exit code zero. A temporary default folder survived restart. Original settings were restored and matched their original hash after WACK.

Windows App Certification Kit 10.0.26100.9457 reported overall PASS for the local development identity, version 1.0.0.0 x64. Report artifacts/Local/WACK-Local.xml. Of 24 tests, 23 passed. Optional Blocked executables failed with 33 static findings including ShellExecuteW in the .NET app host, process APIs in Microsoft components and string matches in DirectML and other libraries. Production source uses Windows Launcher to open a folder. Static findings do not demonstrate a child process launch. Debug configuration passed with 190 FailedToLoad analyzer entries including the app assembly. Review those coverage limits and rerun WACK against the actual associated build. This is not Microsoft Store certification.

## Remaining gates

1. Confirm the reserved title and publisher in Partner Center. Use Visual Studio Associate App with the Store on the correct product. Review the identity, display names and generated association changes. Do not reuse another app's credentials.
2. Complete branding, public privacy and support links, rights review, final listing and screenshots per STORE.md. Resolve any outstanding license, codec, capability or downstream terms questions before distribution.
3. Generate the associated x64 1.0.0.0 MSIXUPLOAD. Extract and inspect the inner package and dependencies, compare manifest and PRI to Partner Center, recheck all hashes and notices, then test clean signed installation, offline exports, restart, output preservation, shutdown and uninstall in an isolated profile. Never remove a user's existing installation to simulate a clean install. Repeat WACK and inspect optional results.
4. Preserve K2 risks. Event and composition handles grew through 200 comparisons. One post-stress import was rejected intermittently. Historical Release exit and Debug timeout remain unattributed. Recheck under the associated identity before submission.

### Manual accessibility

- Turn on a Windows contrast theme and check both queues, dialogs, selection, disabled states and comparisons.
- At 125%, 150% and 200%, check narrow and maximized windows for clipped controls, paths and playback timelines.
- With Narrator, confirm row actions, progress, import reasons, slider values and playback controls are announced.
- In Windows Light with application Dark, verify dialog contrast, previews, Cancel and restart.
- Use Tab, Shift+Tab, arrow keys and Escape in each comparison. Check focus visibility, fullscreen exit and focus return.

No submission or subsequent phase is authorized.
