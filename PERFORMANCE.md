# Performance and quality

## Measured

M1 has no processing benchmarks. Build times are not processing measurements.

## Planned protocol

Record hardware, driver, Windows build, runtime/provider evidence, model hash, inputs, dimensions, settings, warm-up, repetitions and failures. Separate cold start, inference and end-to-end time. Track FPS, CPU and GPU utilization, dedicated/shared GPU memory, peak and retained RAM and output bytes. Check idle recovery after repeated jobs. Derive estimates only from measured matching workloads.

- Compare low-resolution photos, portraits, illustrations, anime, text/screenshots, transparency and large images at different scales and tile sizes 128, 256 and 512 with overlap. Inspect seams, artifacts, detail, alpha, orientation, color and depth against conventional baselines.
- Test 480p to 1080p, 720p to 1080p and 4K, 1080p to 4K. Include fast motion, talking heads, animation, screen capture and variable frame rates. Inspect flicker, timestamps, frame order and audio drift.
- Combine controlled reference pairs with real-world visual inspection. Investigate PSNR, SSIM, LPIPS and VMAF as appropriate. Report unsupported cases and avoid extrapolating across hardware.

## M2 measured 2026-12-17

Windows build 22631, Ryzen 5 4600H, 16 GB class (16,505,966,592 bytes visible), GTX 1650 4096 MiB driver 576.80. Run dotnet run --project experiments/Runtime -c Release with Windows ML 2.5.103 cached. Native ORT file version 1.28.3.20261013.1.1b92d6e. Generated FP32 opset 13 single 3×3 Conv, 512² one channel, deterministic input. All 260,100 values matched independent sums on both paths. One validation run then 30 profiled synchronous runs, including host transfer and disposal.

| ORT profile | Session creation ms | Mean run ms |
|---|---:|---:|
| CPUExecutionProvider | 10.58 | 2.158 |
| DmlExecutionProvider, DXGI 0 GTX 1650, CPU fallback disabled | 149.23 | 2.310 |

Final run after excluding Microsoft Basic Render Driver. This smoke graph tests provider execution only. No model quality, throughput advantage or production memory claim.

## M3 measured on M2 hardware

Pass the official .pth or extracted .onnx path to the Release probe with adjacent external data. RGB FP32 NCHW [0,1]. A 256² procedural diagonal, sinusoid and bar chart repeated to fit, box downsampled 4×. PSNR over clamped RGB. One validation and five timed synchronous inferences, session setup separate. Process peak working set is cumulative within each CPU then GPU run, not VRAM.

| Model/input | CPU setup / mean ms | GPU setup / mean ms | CPU / later GPU peak MiB | PSNR dB model / nearest / bilinear |
|---|---:|---:|---:|---:|
| General 64² | 21.81 / 35.270 | 493.29 / 5.472 | 106.4 / 348.9 | 21.15 / 24.14 / 22.30 |
| QuickSRNetSmall 128² | 12.45 / 6.185 | 241.37 / 3.121 | 79.8 / 321.2 | 24.24 / 24.14 / 22.05 |

DML fallback disabled. Max CPU/GPU absolute differences 1.91e-6 and 1.14e-6 respectively or less. Visual red-channel inspection showed halo and boosted stripe contrast on General, softer stripes and some edge stair-stepping on QuickSRNetSmall. Different input sizes preclude direct latency comparison. Single synthetic test, no photographic, seam or general quality claims.

## M4 functional regression

Release x64 tests/Images uses the app processor source directly with generated fixtures. 13 checks passed, including three concurrent requests serialized through one gate. No full-resolution performance or retained memory benchmark performed. Verify sustained loads separately.

## M5 end-to-end comparison, 2026-12-17

Same development PC as M2. Release x64 processor test, one export per path per photo, 128² PNG to 512² PNG. Includes session creation, file checks, inference or conventional scaling, encoding, validation and publication. Excludes fixture preparation and scoring. Each process first ran deterministic checks. Compare reopened RGB against the original photo independently reduced to a 512² central square using Windows Fant. No general speed claim.

| Test photo | Conventional ms / dB | CPU AI ms / dB | DirectML AI ms / dB |
|---|---:|---:|---:|
| [PIA00405](https://images-assets.nasa.gov/image/PIA00405/PIA00405~medium.jpg) | 31.84 / 25.19 | 52.44 / 28.29 | 597.33 / 28.29 |
| [PIA01492](https://images-assets.nasa.gov/image/PIA01492/PIA01492~medium.jpg) | 26.17 / 35.28 | 41.52 / 42.11 | 529.86 / 42.11 |

Courtesy NASA/JPL-Caltech. Local evaluation only, see [usage policy](https://www.jpl.nasa.gov/jpl-image-use-policy/). Both providers agreed within one 8-bit code value. The first photo was square. For the second, the harness was extended to crop scaled rectangular fixtures. DirectML setup dominates these small jobs relative to the M3 warm runs. Test session reuse before selecting a default for tiled work.

## Phase A — AI quality, 2026-12-17

Ryzen 5 4600H, GTX 1650 4 GB. Release experiment quality mode. 512² center-square references → 128² high-quality bicubic source → 512² RGB. Portrait, rocket, brick and grass from [scikit-image](https://scikit-image.org/docs/stable/api/skimage.data.html) v0.22.0 (NASA astronaut, SpaceX rocket and CC0 textures). JPEG uses quality 15 and blur uses a 3×3 box on the portrait. Synthetic UI text and an original anime-style illustration. No benchmark assets distributed. Real photographs of buildings, wide landscapes and broader anime coverage remain for M13.

Numbers per cell in order are RGB PSNR dB, mean nonoverlapping 8×8 channel SSIM, mean horizontal gradient absolute error and mean absolute per-channel color bias in 8-bit units. Lower is better for the last two. Raw predictions before optional JPEG cleanup. Lanczos-3 is the internal baseline.

| Case | Lanczos | Small | Large | General x4v3 |
|---|---|---|---|---|
| astronaut.png | 25.55 / 0.8396 / 6.26 / 0.14 | 26.95 / 0.8794 / 5.86 / 0.08 | 27.51 / 0.8938 / 5.48 / 0.02 | 22.86 / 0.7940 / 6.90 / 0.96 |
| jpeg | 21.33 / 0.6022 / 7.42 / 0.58 | 21.09 / 0.5884 / 7.74 / 0.42 | 20.99 / 0.5828 / 7.87 / 0.47 | 20.32 / 0.6356 / 7.74 / 2.30 |
| blur | 21.54 / 0.6666 / 7.07 / 0.13 | 21.47 / 0.6646 / 7.14 / 0.07 | 21.42 / 0.6617 / 7.17 / 0.10 | 22.31 / 0.7118 / 6.93 / 0.97 |
| rocket.jpg | 29.73 / 0.9088 / 2.42 / 0.11 | 30.56 / 0.9259 / 2.31 / 0.13 | 31.96 / 0.9412 / 2.16 / 0.11 | 28.53 / 0.8955 / 2.66 / 0.26 |
| brick.png | 27.88 / 0.8175 / 5.34 / 0.01 | 31.30 / 0.9329 / 3.88 / 0.04 | 30.48 / 0.9415 / 4.63 / 0.03 | 21.30 / 0.8280 / 8.21 / 2.15 |
| grass.png | 19.97 / 0.5461 / 18.41 / 0.01 | 20.14 / 0.6079 / 18.46 / 0.47 | 20.18 / 0.6180 / 18.36 / 0.13 | 19.34 / 0.5260 / 19.06 / 3.62 |
| text | 14.33 / 0.5852 / 19.02 / 1.90 | 14.71 / 0.6790 / 18.94 / 1.28 | 15.19 / 0.7249 / 17.96 / 0.24 | 12.93 / 0.7476 / 21.24 / 5.83 |
| illustration | 26.59 / 0.9235 / 3.16 / 0.31 | 31.31 / 0.9672 / 2.14 / 0.25 | 33.83 / 0.9759 / 1.48 / 0.23 | 29.38 / 0.9633 / 1.75 / 0.79 |

| Model | CPU ms | DML ms | DML session setup ms |
|---|---:|---:|---:|
| QuickSRNetSmall | 11.09 | 4.17 | 272.62 |
| QuickSRNetLarge | 46.50 | 10.51 | 482.04 |
| Real-ESRGAN General | 158.31 | 21.83 | 404.94 |

Eight runs per provider including first inference and output copy. Process peak working set 450.7 MiB across the harness, not per-model VRAM. These are not export times. Cold setup can make CPU faster for a single small image. Session reuse remains Phase C.

Inspected matching crops in quality.png (reference, Lanczos, Small, Large, General). Large clarified hair contours, facial outlines, suit edges and illustration lines, but fine hair and small lettering were not reliably reconstructed. Both Quick models sharpened JPEG blocks. Grass gained texture without reproducing individual blades. General produced high contrast and sharp masonry but severely distorted the compressed face and changed text shapes. Keep Large as default and Small as Fast. No face recovery claim.

Separate General AI (Large) JPEG evaluation with matched 512² reference. After edge-aware preprocessing, quality 15 improved from 20.99 dB / 0.5828 to 21.57 / 0.6259, and quality 45 from 22.74 / 0.6719 to 23.18 / 0.7078. The user's 128² JPEG had less visible block structure but still soft hair, eyes and suit texture. No paired ground-truth claim for this file. Packaged export matched the processor result byte-for-byte.

Reproduce via experiments/Runtime Release with arguments: quality, official General x4v3 checkpoint, Small ONNX path, Large ONNX path, folder of scikit-image fixtures, and optionally jpeg for the cleanup comparison. The benchmark graph uses the M3 conversion at 128². No Python required.

## Two-workspace regression — 2026-12-17

55 checks passed in the Release image harness with the bundled QuickSRNetLarge graph and an oversized Neptune fixture. Packaged Debug imported three copies of the 128 × 128 compressed astronaut JPEG including a nested file. All three completed on DirectML at 512 × 512. Packaged Release cancelled the first of two jobs and completed the next on DirectML. The repeated sample output had a distinct collision suffix and matched the earlier PNG SHA-256 0EA221B50B0AEE2FC8764B83CF105FA86567FD5872861354C860E947DE7E4137. All three input copies retained the source checksum. No new timing or memory benchmark. Stage activity and settled-job counts are distinct from percentage of compute work.

## Phase C — 2026-12-18

Ryzen 5 4600H, GTX 1650, 16 GB. Release image harness, single observations in execution order. Fixtures are resized center crops of the scikit-image astronaut photograph prepared before timing. These measure workload size, not native high-resolution detail. PNG input and output. Total includes decode, session work, inference, assembly, encode, full validation and publication. Excludes UI, folder selection and model installation. Run measures synchronous ONNX Run calls including output transfer. General is QuickSRNetLarge with 16 px minimum halo. Fast is QuickSRNetSmall with 8 px. Both accept only 128² input and return 512². Larger tensor benchmarks would require different graphs.

Setup 0 means session reuse. First call for each provider/model group initializes the session. CPU 3×/4× ran separately after the first matrix. RAM is sampled process working set at 40 ms intervals. GPU is sampled device-wide used memory from nvidia-smi every 200 ms, including other programs, even on CPU rows. Samples can miss peaks or include previous allocations. No per-process VRAM claim.

Reproduce with dotnet run --project tests/Images -c Release -- --bench followed by the app Assets directory, astronaut PNG and a fresh output directory. Repeat with UPSCALER_CPU_EXTRA=1 for CPU 3×/4×. Requires nvidia-smi for this benchmark only.

| Model | Provider | Source | Scale | Output | Tiles | Setup ms | Run ms | Total ms | RAM MiB | Device MiB | PNG bytes |
|---|---|---|---:|---|---:|---:|---:|---:|---:|---:|---:|
| General | DirectML | 128×128 | 2 | 256×256 | 1 | 1113.6 | 17.0 | 1177.8 | 323 | 1715 | 146400 |
| General | DirectML | 128×128 | 3 | 384×384 | 1 | 0.0 | 7.7 | 41.3 | 325 | 1715 | 292859 |
| General | DirectML | 128×128 | 4 | 512×512 | 1 | 0.0 | 7.5 | 67.6 | 328 | 1758 | 482154 |
| General | DirectML | 640×480 | 2 | 1280×960 | 35 | 0.0 | 251.6 | 523.1 | 343 | 1758 | 1920734 |
| General | DirectML | 640×480 | 3 | 1920×1440 | 35 | 0.0 | 228.6 | 682.5 | 358 | 1758 | 3682448 |
| General | DirectML | 640×480 | 4 | 2560×1920 | 35 | 0.0 | 230.7 | 858.5 | 391 | 1758 | 5826036 |
| General | DirectML | 1280×720 | 2 | 2560×1440 | 104 | 0.0 | 670.0 | 1229.7 | 408 | 1758 | 4209523 |
| General | DirectML | 1280×720 | 3 | 3840×2160 | 104 | 0.0 | 673.9 | 1759.6 | 431 | 1758 | 8045896 |
| General | DirectML | 1280×720 | 4 | 5120×2880 | 104 | 0.0 | 670.3 | 2184.6 | 482 | 1758 | 12917115 |
| General | DirectML | 1920×1080 | 2 | 3840×2160 | 220 | 0.0 | 1413.2 | 2461.9 | 493 | 1758 | 6537767 |
| General | DirectML | 1920×1080 | 3 | 5760×3240 | 220 | 0.0 | 1426.7 | 3521.0 | 559 | 1758 | 12776579 |
| General | DirectML | 1920×1080 | 4 | 7680×4320 | 220 | 0.0 | 1418.9 | 4327.2 | 597 | 1758 | 20379773 |
| General | DirectML | 2560×1440 | 2 | 5120×2880 | 405 | 0.0 | 2778.0 | 4475.4 | 501 | 1758 | 8539898 |
| General | DirectML | 3840×2160 | 2 | 7680×4320 | 920 | 0.0 | 5913.9 | 9293.5 | 647 | 1758 | 11970410 |
| General | CPU | 128×128 | 2 | 256×256 | 1 | 17.8 | 43.5 | 77.3 | 300 | 1758 | 146406 |
| General | CPU | 640×480 | 2 | 1280×960 | 35 | 0.0 | 1526.1 | 1729.1 | 316 | 1758 | 1920725 |
| General | CPU | 1280×720 | 2 | 2560×1440 | 104 | 0.0 | 4471.2 | 4988.6 | 316 | 1702 | 4209498 |
| General | CPU | 1920×1080 | 2 | 3840×2160 | 220 | 0.0 | 9346.2 | 10341.7 | 229 | 1702 | 6537774 |
| Fast | DirectML | 128×128 | 2 | 256×256 | 1 | 434.1 | 5.0 | 454.5 | 397 | 1715 | 146939 |
| Fast | DirectML | 128×128 | 3 | 384×384 | 1 | 0.0 | 2.3 | 32.3 | 404 | 1715 | 292462 |
| Fast | DirectML | 128×128 | 4 | 512×512 | 1 | 0.0 | 2.2 | 44.4 | 406 | 1746 | 475693 |
| Fast | DirectML | 640×480 | 2 | 1280×960 | 30 | 0.0 | 64.7 | 276.2 | 416 | 1746 | 1908866 |
| Fast | DirectML | 640×480 | 3 | 1920×1440 | 30 | 0.0 | 64.9 | 457.8 | 403 | 1746 | 3630651 |
| Fast | DirectML | 640×480 | 4 | 2560×1920 | 30 | 0.0 | 67.5 | 665.3 | 426 | 1746 | 5685919 |
| Fast | DirectML | 1280×720 | 2 | 2560×1440 | 84 | 0.0 | 184.5 | 695.8 | 402 | 1746 | 4303525 |
| Fast | DirectML | 1280×720 | 3 | 3840×2160 | 84 | 0.0 | 212.0 | 1379.5 | 437 | 1746 | 8025752 |
| Fast | DirectML | 1280×720 | 4 | 5120×2880 | 84 | 0.0 | 296.0 | 1846.3 | 509 | 1746 | 12478618 |
| Fast | DirectML | 1920×1080 | 2 | 3840×2160 | 170 | 0.0 | 434.2 | 1476.9 | 457 | 1746 | 7493567 |
| Fast | DirectML | 1920×1080 | 3 | 5760×3240 | 170 | 0.0 | 434.2 | 2557.0 | 548 | 1746 | 13837062 |
| Fast | DirectML | 1920×1080 | 4 | 7680×4320 | 170 | 0.0 | 637.4 | 3737.4 | 695 | 1746 | 21434276 |
| Fast | DirectML | 2560×1440 | 2 | 5120×2880 | 299 | 0.0 | 785.6 | 2463.9 | 461 | 1746 | 10408678 |
| Fast | DirectML | 3840×2160 | 2 | 7680×4320 | 700 | 0.0 | 1740.3 | 4990.3 | 618 | 1746 | 14426830 |
| Fast | CPU | 128×128 | 2 | 256×256 | 1 | 4.0 | 8.3 | 28.2 | 618 | 1746 | 146939 |
| Fast | CPU | 640×480 | 2 | 1280×960 | 30 | 0.0 | 184.2 | 390.5 | 618 | 1746 | 1908880 |
| Fast | CPU | 1280×720 | 2 | 2560×1440 | 84 | 0.0 | 520.8 | 1046.5 | 366 | 1702 | 4303510 |
| Fast | CPU | 1920×1080 | 2 | 3840×2160 | 170 | 0.0 | 1047.1 | 2084.5 | 246 | 1702 | 7493598 |
| General | CPU | 128×128 | 3 | 384×384 | 1 | 100.3 | 50.4 | 350.4 | 81 | 1707 | 292845 |
| General | CPU | 128×128 | 4 | 512×512 | 1 | 0.0 | 45.3 | 94.7 | 82 | 1707 | 482143 |
| General | CPU | 640×480 | 3 | 1920×1440 | 35 | 0.0 | 1593.3 | 2053.6 | 112 | 1707 | 3682446 |
| General | CPU | 640×480 | 4 | 2560×1920 | 35 | 0.0 | 1616.3 | 2254.9 | 131 | 1685 | 5825996 |
| General | CPU | 1280×720 | 3 | 3840×2160 | 104 | 0.0 | 4890.1 | 6109.3 | 158 | 1695 | 8045889 |
| General | CPU | 1280×720 | 4 | 5120×2880 | 104 | 0.0 | 5369.5 | 6985.2 | 245 | 1680 | 12917187 |
| General | CPU | 1920×1080 | 3 | 5760×3240 | 220 | 0.0 | 10033.8 | 12265.8 | 330 | 1692 | 12776610 |
| General | CPU | 1920×1080 | 4 | 7680×4320 | 220 | 0.0 | 10523.2 | 13574.3 | 431 | 1718 | 20379814 |
| Fast | CPU | 128×128 | 3 | 384×384 | 1 | 5.8 | 8.7 | 51.5 | 352 | 1627 | 292458 |
| Fast | CPU | 128×128 | 4 | 512×512 | 1 | 0.0 | 7.8 | 54.1 | 352 | 1627 | 475693 |
| Fast | CPU | 640×480 | 3 | 1920×1440 | 30 | 0.0 | 187.0 | 616.1 | 376 | 1627 | 3630648 |
| Fast | CPU | 640×480 | 4 | 2560×1920 | 30 | 0.0 | 179.6 | 798.4 | 274 | 1644 | 5685928 |
| Fast | CPU | 1280×720 | 3 | 3840×2160 | 84 | 0.0 | 597.7 | 1765.9 | 173 | 1644 | 8025739 |
| Fast | CPU | 1280×720 | 4 | 5120×2880 | 84 | 0.0 | 515.1 | 2048.8 | 280 | 1644 | 12478666 |
| Fast | CPU | 1920×1080 | 3 | 5760×3240 | 170 | 0.0 | 1041.5 | 3166.3 | 394 | 1627 | 13837126 |
| Fast | CPU | 1920×1080 | 4 | 7680×4320 | 170 | 0.0 | 1049.7 | 4117.7 | 532 | 1611 | 21434323 |

Both models agreed within one channel level with an untiled 128² crop across a tile junction. A 197 × 311 random portrait compared against a second grid with 29 px halo had maximum difference 1, summed squared byte error 22 Large and 27 Small. Exact alpha coverage and 2×/3× area reduction passed. The harness astronaut 128² to 512² RGB PSNR was 26.63 dB Large and 26.97 Small on both providers versus 21.85 conventional. This uses the image harness sampling method, distinct from Phase A. No new SSIM measurement.

At native pixel scale, face, hair, suit, rocket structure and UI text crops showed no obvious grid discontinuities. Fine text edges remain uneven and colored edge artifacts remain on the rocket. Skin can look smoothed. No separate real building or wide landscape assessment. Cancellation immediately after tile two took 0.54 ms Large and 0.45 ms Small to unwind, excluding any wait inside an active GPU call. Injecting an allocation failure after two real GPU tiles produced a full CPU retry identical to direct CPU inference. Actual device removal and physical exhaustion were not induced.

## Phase E · isolated harness repair, 2026-12-18

Captured stderr from the failed runs. The generic CLR dialog 0xe0434352 hid separate unhandled exceptions. Original stack locations before edits:

- COMException 0xC00D36B4 (MF_E_INVALIDMEDIATYPE) in Media.Open line 110 → Inspect line 47 → Main line 38. The reader exposed audio first. Selecting by video/audio aliases and mapping actual indices by major type also fixes InvalidDataException "Unexpected RGB stride" in Media.Read line 177.
- InvalidDataException "Reader flags 20" in Media.Read line 178 → Inspect line 75. The hexadecimal 0x20 is a current type change, not a failed HRESULT. Ignoring it exposed ArgumentException "Destination is too short" in Media.Copy line 137 → Read line 200 → Inspect line 76. For the generated 1920 × 1080 fixture the decoder supplied 1920 × 1088. Check the padded height and byte count and exclude trailing rows. This is fixture-specific, not general crop or stride support.

Harness now defaults to a single 480p case. Managed failures write stderr and tests/Video/obj/failure-*.log and exit 1. Missing-argument test confirmed HRESULT and stack logging. Post-repair check only: six frames at 10 fps, 640 × 480 to 1280 × 960 QuickSRNetLarge DirectML, five session reuses, 227.20 ms inference/frame, 3.062 s including validation, 1.96 processing fps, 206856 bytes. Marker order and timestamps passed. Tone started at 200.10 ms and decoded audio ended at 618.67 ms in both files vs 600 ms video. No long-run sync claim. Full suite paused. No production export enabled.

### Phase E partial checkpoint · preliminary runs before the final error handler

Six-frame generated clips at 10 playback fps. Each row used DirectML and reused the session for five frames. These runs span harness revisions, including a separate 1080p run after the padding fix. They are not a completed regression suite. Total time includes opening, setup, processing, finalization and output inspection, excluding fixture generation and model file resolution.

| Input → output | QuickSRNet | Inference ms/frame | Read ms | Write + finish ms | Total s | Processing fps | Sampled process MiB | Output bytes |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 640×480 → 1280×960 | Large | 226.36 | 56.9 | 9.0 | 3.660 | 1.64 | 415.9 | 206856 |
| 640×480 → 1280×960 | Small | 56.19 | 55.9 | 9.3 | 1.521 | 3.94 | 447.0 | 213107 |
| 1280×720 → 2560×1440 | Large | 655.70 | 110.3 | 22.5 | 6.595 | 0.91 | 532.2 | 704528 |
| 1280×720 → 2560×1440 | Small | 167.09 | 103.4 | 16.7 | 3.194 | 1.88 | 573.2 | 650058 |
| 1920×1080 → 3840×2160 | Large | 1466.38 | 246.7 | 52.0 | 14.515 | 0.41 | 704.6 | 1654619 |
| 1920×1080 → 3840×2160 | Small | 389.53 | 235.8 | 35.7 | 6.724 | 0.89 | 776.0 | 1613786 |

Read and write measure API call time across both streams, not isolated codec costs. Memory samples are process working sets during the loop, not GPU peaks. All clips had 600 ms video and the same 618.67 ms decoded audio end as their sources. The timed tone alone cannot establish long-term sync. Forced CPU cancellation after the first frame preserved the prior output and removed the partial file. Automatic provider recovery and full CPU video export remain unverified.

Remaining evidence includes per-run GPU memory, active encoder identification, longer real motion, flicker, color and orientation, audio drift, variable timing and unsupported HDR, depth and codec handling. No real-time claim. The harness needs the existing Phase C photo fixtures in addition to bundled model assets. Generated clips, caches and logs are excluded from Git.

## Phase E · resumed from 198b48a · GTX 1650 4 GB, Ryzen 5 4600H

Release x64 harness. One sequential pass per case. Each row below uses six 10 fps frames (0.6 s), a compressed portrait, moving marker and 48 kHz stereo cue. Large and Small mean the bundled QuickSRNet models with DirectML. Native 4× tiled inference, 128 px tiles with 16/8 px halos respectively, then the existing area integration for smaller scales. Five session reuses per job.

| Input → output | Model | Setup ms | First / warm AI ms per frame | Other frame work ms/frame | Read / write ms per clip | Total s | Processing FPS | WS MiB | MP4 bytes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
|640×480 → 1280×960|Large|684.6|249.15 / 219.86|69.59|46.3 / 8.9|3.104|1.93|393|206856|
|640×480 → 1280×960|Small|313.1|57.55 / 55.68|57.94|54.4 / 8.7|1.539|3.90|418|213107|
|1280×720 → 2560×1440|Large|609.3|689.11 / 652.21|181.81|122.2 / 21.6|6.645|0.90|478|704528|
|1280×720 → 2560×1440|Small|316.2|158.94 / 169.70|171.77|102.7 / 14.7|3.202|1.87|520|650058|
|1920×1080 → 3840×2160|Large|519.9|1428.39 / 1381.96|388.42|238.9 / 42.3|12.705|0.47|620|1654618|
|1920×1080 → 3840×2160|Small|315.8|334.84 / 370.05|367.57|244.0 / 30.9|6.183|0.97|657|1613785|
|640×480 → 1920×1440|Large|655.5|257.86 / 219.52|117.85|48.2 / 12.7|3.525|1.70|412|442287|
|640×480 → 1920×1440|Small|305.1|57.57 / 57.59|109.23|51.3 / 12.3|2.028|2.96|446|479424|
|640×480 → 2560×1920|Large|657.3|255.85 / 218.93|113.68|43.5 / 19.2|3.745|1.60|449|762101|
|640×480 → 2560×1920|Small|300.0|57.55 / 58.10|103.16|48.3 / 21.8|2.223|2.70|501|799069|

Setup measures session creation and reuse checks summed within one job. Warm AI excludes the first frame. AI includes provider execution, synchronization and any implicit transfers. Separate upload/download timings were unavailable. Other frame work is the measured residual including alpha fill, packing, planning, quantization, area integration and stitching. Read includes RGB conversion and copies. Write includes both streams and finalization. Asynchronous codec activity overlaps these calls. Total includes open, full decode validation and publish but excludes fixture generation, model installation and diagnostic sampling outside the job. WS is the largest sampled process working set during the loop.

### Optimization and endurance

- Warm 12-frame Small 480p 2× A/B with the same session and input. Per-frame output allocation vs reuse measured 58.0 vs 1.8 MiB managed allocations inside the loop, 424.6 vs 407.9 MiB sampled WS, 2.264 vs 2.230 s, 5.30 vs 5.38 FPS. Both files 631332 bytes. Single paired run supports the allocation saving. Speed difference may be noise.
- 30 s generated 640×480 → 1280×960 Small. All 300 frames passed at 10 playback FPS. 299 session reuses, setup 442 ms, warm AI 79.14 ms/frame, other work 60.93 ms/frame, read/write 1681/279 ms. Finalized in 51.018 s, validated in 56.977 s total (5.27 processing FPS), 14576216 bytes. WS at 50-frame intervals 408, 407, 407, 382, 382, 382 MiB. Process GPU samples 64 MiB dedicated and 47 MiB shared. No monotonic growth in this run. Different jobs can retain allocator pools.
- All 30 decoded cues within 0.10 ms of their target, decoded audio end 30.016 s in source and result. Six-frame cases ended at 618.67 ms audio in both files vs 600 ms video. Marker and presentation time checks passed. Test tones are not lip-sync verification.
- First-frame DirectML cancellation in the scene test took 53.45 ms from request through cleanup. No partial file remained and existing destination survived. Injecting an allocation exception after two real GPU tiles retried Large on CPU and completed six 480p frames at 0.55 FPS. No actual device removal or physical memory exhaustion was induced.
- Estimates only at 30 source FPS. At sustained Small 480p 5.27 FPS, 1 / 5 / 10 minutes of footage would take about 5.7 / 28.5 / 56.9 minutes. Using short cold-job rates for 1080p to 4K gives about 31 / 155 / 309 minutes Small and 64 / 319 / 638 minutes Large. Calculated as source minutes × 30 / measured processing FPS. Cold-job extrapolations include disproportionate setup cost. Content, throttling and codec load can change throughput.

### Real footage, timing and quality

Local-only test inputs in tests/Video/obj, excluded from Git. [MDN CC0 flower](https://interactive-examples.mdn.mozilla.net/media/cc0-videos/flower.mp4) SHA-256 0CD83D944A6CA7822B4A8306CECC60A36E859B041F6702C6A1AD9EAD78924451. [OpenCV building photo](https://raw.githubusercontent.com/opencv/opencv/4.x/samples/data/building.jpg) SHA-256 742A1BAAD62AC82E91E718E77EEDF7E85C2EDDC4BADFB8C87C6CBC86C45A8B07.

- Original flower MP4, 960×540 → 1920×1080 DirectML. Both retained 150 ordered frames at 30000/1001 playback FPS, 149 session reuses. Max PTS difference 50 ticks (5 µs). Decoded video end 5.0049999 → 5.0050050 s. Decoded audio end 5.0559999 s in all three files. The source already had a longer audio track.
- Large setup 1755.8 ms, first/warm AI 435.02/400.85 ms, other work 112.16 ms/frame, read/write 1396/354 ms, 83.803 s to finalize, 90.735 s validated, 1.65 FPS, 429 MiB sampled WS, 5569043 bytes. Small setup 390.3 ms, first/warm AI 105.54/117.09 ms, other work 108.09 ms/frame, read/write 1370/355 ms, 38.753 s to finalize, 45.713 s validated, 3.28 FPS, 458 MiB sampled WS, 5650433 bytes.
- Active transform vtables identified msmpeg2vdec.dll (Microsoft decoder), msvproc.dll and nvEncMFTH264x.dll. The encoder's hardware URL identified NVIDIA H.264 Encoder MFT. Three process samples during Large showed ~0.39% video encode, 0% video decode, ~76.6 MiB dedicated and ~49 MiB shared GPU memory. These are samples, not peaks. No evidence of accelerated decode. No measured contention comparison.
- Separate sampled motion test used every third flower frame, 20 frames at 10 fps with marker and two cues. Large 1.69 FPS and Small 3.46 FPS. Generated building/text cut used panning crops from building.jpg and the Phase C text fixture. All passed timing checks.
- Native-size decoded crops of face, badge, flower, roof edges and text showed similar results with no obvious regular tile grid. Large retained harder edges. Small looked slightly softer. Both left blockiness on skin and illegible badge detail. Flower texture changed with motion. Sampled mean absolute B/G/R differences against decoded input after box averaging the 2× result were 1.49/1.04/1.37 Large vs 1.34/0.85/1.24 Small on portrait, 1.38/0.70/1.19 vs 1.37/0.68/1.15 on sampled flower and 1.76/0.89/1.40 vs 1.73/0.88/1.40 on building/text, in 8-bit levels. This measures low-frequency color agreement, not restored detail.
- Mean absolute adjacent-frame blue-channel change on a static 64×64 sample grid in the 30 s portrait rose from 0.083 to 0.162 levels. A motion or compression difference is not necessarily flicker. No temporal model, perceptual playback certification, broad landscape or fast human-motion coverage. The 12-frame allocation A/B and warmup MP4s had matching mdat SHA-256 42CBA98876E8A854A26DB2406825080BAA2BC9AFB5824A138AF90C1DD99DEFE4. Container hashes differed.

Run the Release tests/Video executable from the repository root with the app Assets path and existing tests/Images/obj/Tiles directory as arguments. Use one switch per invocation. --suite runs the 2× grid, --3x and --4x cover 480p, --long exercises 300 frames, --pair compares allocations, --fault injects GPU failure, --native and --real require flower.mp4, --scene needs building.jpg and tests/Images/obj/PhaseC/text.png. For saved crops use --inspect followed by the generated 2× directory and source width 640 or 960. No extra software or distributed footage.

## Phase E2 · DirectML policy and video conversion

GTX 1650, Ryzen 5 4600H, x64 Release, same Phase E fixtures and timing boundaries. Device discovery runs before the timer and performs a separate DirectML inference. Each job then measures a fresh session, decode, inference, encode, finalize, full validation and publication. Comparison is against the recorded Phase E results, not a controlled multi-run average. Processing FPS, not playback FPS. Each short job has six frames at 10 playback FPS. Long jobs have 300. Other work includes tile packing, reduction, alpha fill, stitching and bookkeeping outside measured initialization and inference. WS is sampled process working set.

| Input / 2× output | Model | Phase E → E2 FPS | Setup ms | Warm AI ms/frame | Other ms/frame E → E2 | Read / write ms | Total s | WS MiB | MP4 bytes |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
|640×480 / 1280×960|Large|1.93 → 1.90|694|233.72|69.59 → 26.33|50 / 11|3.154|405|206856|
|640×480 / 1280×960|Small|3.90 → 3.33|435|66.14|57.94 → 11.23|55 / 11|1.802|431|213107|
|1280×720 / 2560×1440|Large|0.90 → 0.92|717|706.89|181.81 → 37.95|127 / 31|6.492|506|704528|
|1280×720 / 2560×1440|Small|1.87 → 1.85|463|197.90|171.77 → 41.24|132 / 29|3.244|489|650058|
|1920×1080 / 3840×2160|Large|0.47 → 0.46|740|1570.03|388.42 → 102.92|266 / 49|13.041|588|1654618|
|1920×1080 / 3840×2160|Small|0.97 → 1.11|502|376.46|367.57 → 81.70|290 / 40|5.390|669|1613785|
|480p 30 s|Large|unmeasured → 3.23|657|228.24|unmeasured → 12.57|1773 / 395|92.923|426|15174641|
|480p 30 s|Small|5.27 → 7.31|368|59.37|60.93 → 9.63|1752 / 297|41.020|418|14576216|

- Direct paired check in the same harness after a warmup, 12-frame Small 480p with fresh sessions and reused output buffers. Scalar 3.77 FPS (3184 ms, 62.40 ms/frame other work), AVX2 4.72 FPS (2543 ms, 11.00 ms/frame other work). Warm AI also varied from 66.93 to 63.86 ms/frame. Keep the SIMD path. Short cold jobs did not consistently improve. Sustained Small throughput increased 39% versus Phase E, partly from faster inference, not solely conversion.
- All six short mdat SHA-256 values and the sustained Small mdat matched the corresponding Phase E encoded media payloads. Both 30 s cases reused the session 299 times, passed 300 ordered marker checks and 30 audio pulses within 0.10 ms. Audio ended at 30.016 s in sources and results. Static central blue delta 0.191 Large, 0.162 Small. Sampled WS frame 50 → 300 was 426 → 421 MiB Large, 418 → 413 MiB Small. No multi-hour memory or A/V guarantee. Spot process GPU memory at a job transition reached 43.7 MiB dedicated and 38.6 MiB shared. Not peaks. Video encode samples around 1%, decode zero. These do not isolate contention.
- D3D11 device manager plus advanced reader conversion (--decode tests/Video/obj/flower.mp4) vs normal RGB32 reader, 150 native frames. Sum of read calls improved 1322 → 967 ms, then 1308 → 991 ms with normalized alpha for hashing. Decoded RGB hashes differed even with alpha normalized. A video decode counter sample was zero. Additional msvproc transform observed. Keep this test-only until conversion fidelity and hardware execution are established. Production baseline remains unchanged.
- Estimated host tensor traffic per tile from shape and FP32 size is 192 KiB input and 3 MiB output. Actual PCIe bytes, individual transfer time and GPU-resident execution were not measured. No claim of zero-copy. Codec API calls were about 6% of the short Small 4K job. A second in-flight frame or parallel inference would increase memory without a demonstrated payoff.
- First-frame cancellation through cleanup 49.37 ms. Empty inventory and injected GPU allocation failure after tile two rejected video, left no partial output and preserved source and existing destination. Physical device loss remains untested. Native source and saved Phase E results rechecked with the new guards, 150 frames per output at 30000/1001, maximum PTS deviation 5 µs. No new native clip speed claim.
- Reproduction switches for tests/Video are --suite, --long (Small), --long --both, --pair (now reused buffer scalar vs SIMD), --scalar and --fault (now GPU-only failure isolation). --verify-native takes the Phase E native output directory as second argument. The decoder-only command does not run AI.

## Phase F · integrated video processing

GTX 1650, x64, DirectML, balanced quality unless indicated. The service now includes a complete source preflight decode, hardware check, new exclusive temporary output and full output validation. The console driver uses the production service and the packaged check uses the WinUI scheduler. Console timings include service activation but exclude model installation. Compare like-for-like carefully. Earlier experimental timings did not include all production checks.

| Execution | Model | Source → output | Frames | Elapsed | Effective FPS |
|---|---|---|---:|---:|---:|
|Release service|Small|640×480 → 1280×960|6|2.428 s|2.47|
|Release service|Large|640×480 → 1920×1440|6|4.703 s|1.28|
|Release service|Small|640×480 → 2560×1920|6|3.219 s|1.86|
|Release service|Small|1280×720 → 2560×1440|6|3.533 s|1.70|
|Release service|Small|1920×1080 → 3840×2160|6|5.525 s|1.09|
|Release service|Small|960×540 → 1920×1080 real motion|150|25.737 s|5.83|
|Release service|Small|640×480 → 1280×960 sustained|300|32.355 s|9.27|
|Packaged Debug|Small|640×480 → 1280×960 batch|6 each|2.3 s each|2.65 / 2.61|
|Packaged Debug|Large|640×480 → 1920×1440|6|5.9 s|1.02|
|Packaged Debug|Small|960×540 → 1920×1080 real motion|150|64.9 s|2.31|

Effective console FPS is frames divided by measured wall time. Packaged FPS is reported by the service. Packaged Debug also passed 4× and cancellation. The real clip retained 30000/1001 fps, 150 ordered frames and a maximum PTS difference of 50 Windows ticks (5 µs) in an independent lockstep comparison of the packaged output. Audio ended at 5.0559999 s in both files, video at 5.0049999 and 5.0050050 s. Audio was re-encoded, not bit-identical. This is not a lip-sync guarantee for arbitrary content. The 30 s case used the existing synthetic AAC marker clip. The measured 9.27 FPS differs from 7.31 in E2 under different load and validation boundaries. No causal optimization claim.

Actual inspection-only samples included raw RGB AVI 64×48, Windows-transcoded VC-1 WMV 800×480 and the [MDN VP8 WebM](https://interactive-examples.mdn.mozilla.net/media/cc0-videos/flower.webm) at 960×540. A genuine H.264 MP4 retained its stream classification under .mov, .m4v, .mkv, .webm, .avi and .wmv names. This only verifies extension independence. No native MOV or MKV container claim. Silent H.264 MP4 passed without adding an audio track. Both empty-adapter enumeration and failure injected after two GPU tiles preserved the input and pre-existing destination and left no temporary video. No physical device removal or disk exhaustion induced. The encoder preference is unchanged from Phase E2. No new proof of hardware decoding or universal hardware encoding.

## Phase F2 · local media checks

| Sample | Native inspection and result |
|---|---|
| big-buck-bunny-480p-30sec.mp4 | MP4, AVC High 854×480 at 24 fps, AAC 48 kHz six channels. Former stereo gate rejected it. Native stereo conversion passed. |
| file_example_AVI_1280_1_5MG.avi | RIFF AVI, AVC 1280×720 at 30 fps, raw AAC tag FF 48 kHz stereo. In-band SPS 67 64 00 1F indicates High level 3.1. No verified native profile or depth. Isolated probe bypassing profile gate failed negotiation with 0xC00D36B4. |
| file_example_WMV_1280_4_9MB.wmv | ASF WMV2 1280×720 nominal 30 fps, WMA2 48 kHz stereo. Unverified profile/depth. Isolated decode failed constant timing, as did VC-1 WMV fixture. |
| file_example_WMV_1280_4_9MB_Clip.mp4 | MP4 brand mp42, 1,196,572 bytes. ftyp, uuid and open-ended mdat, no moov. MF 0xC00D36C4. Streams unidentified. Not a duplicate. |
| Safari conversions | MP4 AVC Main 720p30 or 1080p25 with 48 kHz stereo AAC passed metadata. 1080p30 Clip and parts had 44.1 kHz stereo AAC, previously rejected. Not every variant fully decoded or exported. |
| sample_960x540.mp4 | Silent MP4 AVC High 960×540 at 30000/1001 fps. Full decode passed. |

Accepted AVC syntax checks require 8-bit 4:2:0. The Bunny export reader returned 0x80004005 after all 720 frames and 1,407 audio packets. Stopping at verified preflight counts under the same source lock fixed this. Production service QuickSRNetSmall DirectML 2× produced 1708×960 at 24 fps, 24,066,995 bytes in 99.646 s (7.23 processing FPS). Output passed frame count and A/V timing validation.

Ten-frame 160×96 AAC fixtures passed mono and stereo 2× exports at 44.1 and 48 kHz. Six-frame RGB24 AVI 64×48 passed silent, mono PCM 44.1 kHz and stereo MP3 48 kHz exports. MP3 had a 528-sample initial decoder gap. A separate bottom-up red/blue AVI with changing green passed channel order, orientation and frame sequence checks. Initial absolute cycle-count check failed with 258 positive crossings versus 264 nominal. AAC priming and padding affect the active interval. The revised test checks pitch and timing separately. Measured 439.96 Hz for a 440 Hz source, first crossing at 11.7 ms and last 7.9 ms before decoded end.

Test-only --crops compared three consecutive frames per region, decoded original, bilinear 2× and both DirectML 2× models before encoding. Bunny grass at frame 300 had slightly sharper tips. Water ripples at frame 90 of the silent sample changed very little. Safari 720p at frame 15 showed clearer icons, lettering edges and shoes but an indistinct moving face. Large emphasized some blocky outlines. No clear seam in these crops or consistent advantage for Large. No matched reference, long-term flicker assessment or claim of recovered authentic detail. Recommend a separate restoration-model evaluation with reference footage.

The 407.33-second Safari 1080p30 Clip with 44.1 kHz AAC passed full production import validation. Full decoding makes long imports expensive. The packaged Debug Bunny job took 262.1 s at 2.75 processing FPS and produced 24,066,996 bytes. Different build and concurrent workloads preclude direct speed comparisons with the console service. Packaged MP3 AVI passed at 6.07 processing FPS. No Release UI timing claim.

Local MFTEnumEx returned one registered decoder each for H264, HEVC, WMV2, WVC1, MP4V, VP80 and VP90. Registration alone is insufficient. The VP8 WebM fixture also had an unsupported audio subtype. No new support claim for HEVC, MPEG-4 Part 2, VP8, VP9, WMV, VC-1, MOV, M4V or MKV.

## Phase G · Packaged comparison measurements

Debug x64 opt-in WinUI test, GTX 1650 system. The timer sampled both MediaPlaybackSession.Position values consecutively about every 100 ms. This measures Windows session clocks, including read skew. It cannot establish frame presentation accuracy at the display or decoder hardware use. Ready time runs from window activation to observing both sessions seekable with positive durations, polled at 100 ms. No video frame readback or inference during comparison.

| Actual saved output | Time to ready | Peak observed session difference |
|---|---:|---:|
| 1280×960 short batch | 608 ms | 0.009 ms |
| 1280×720 silent moving bar | 427 ms | 0.017 ms |
| 1920×1080 motion sample | 407 ms | 0.010 ms |
| 3840×2160 short fixture | 399 ms | 0.014 ms |
| 1708×960 Big Buck Bunny, sustained run | 516 ms | 0.020 ms |

Big Buck Bunny ran for 120 samples (about 13 seconds), including divider movement. Session timestamps matched to the printed millisecond at 0.182, 2.360, 4.540, 6.731, 8.905 and 11.087 seconds. Paused seeks to 50%, 90% and 10% matched at 15.008, 27.014 and 3.002 seconds when sampled after 650 ms. That delay is a test window, not measured seek latency. Seeking near the end and resuming reached replay state. Only the original player was unmuted initially. Physical audio output and visual synchronization remain manual checks.

After six consecutive motion comparisons, process private memory at 600 ms after close was 398, 394, 400, 403, 397 and 407 MiB. Process handle counts were 1965, 1983, 1993, 2017, 2024 and 2024. After 4K, private memory was 425 MiB. Both files permitted exclusive read access after every measured close. The short run shows memory fluctuation and an initial handle increase. It does not establish long-term leak freedom. Further soak testing is recommended. No 8K playback test because the production encoder limits output to 4K.

## Phase H · Local restoration experiments

GTX 1650 4 GB, Ryzen 5 4600H, Windows x64, Release. One process per graph, DirectML adapter 0 with ORT CPU provider fallback disabled. All six completed FP32 NCHW 1×3×128×128 → 1×3×512×512 inference. Setup excludes graph conversion. Warm means seven still-image runs after the first, including tensor readback. Peak working set includes the harness and native libraries. GPU figures are sampled per-process Windows GPU Process Memory dedicated usage maxima during full-frame testing. Sampling can miss peaks and does not establish a minimum VRAM requirement.

| Graph | Setup ms | First ms | Warm ms | Crop run peak MiB | Full run peak MiB | GPU sampled MiB | Full frames/s |
|---|---:|---:|---:|---:|---:|---:|---:|
| QuickSRNetSmall | 311 | 120 | 4.19 | 382 | 470 | missed | 3.427 |
| QuickSRNetLarge | 486 | 26 | 9.75 | 385 | 469 | 56.1 | 1.589 |
| XLSR | 503 | 20 | 5.78 | 383 | 472 | 43.7 | 2.921 |
| General x4v3 | 408 | 34 | 21.65 | 476 | 431 | 56.2 | 0.347 |
| AnimeVideo v3 | 376 | 24 | 9.94 | 424 | 528 | 49.9 | 1.050 |
| x4plus | 1486 | 264 | 218.64 | 491 | skipped | — | — |

**Boundaries.** Full-frame timings cover eight consecutive 960×540 flower frames decoded through Media Foundation, RGB packing, overlapping tiles, GPU inference, readback, clipping and 3840×2160 assembly. Excludes session initialization, encoding, disk publication and audio. This is a sequential experimental path with per-tile output allocations. Do not compare directly with Phase F export FPS. Small, Large, XLSR, General and Anime used 8, 16, 8, 34 and 20 input pixels of context on each side. Respectively 360, 480, 360, 1152 and 616 total tiles in 2.334, 5.036, 2.739, 23.027 and 7.621 seconds. First-to-last frame working set in MiB was 382→390, 386→397, 385→393, 418→413 and 395→403. No failures in these short runs. No prolonged stability claim.

**Edges and motion.** Compared the same grass columns in two tiles shifted by 64 pixels. At a 32-pixel margin max 8-bit channel differences were zero for both Quick models, XLSR and Anime, one for General and ten for Plus. Plus averaged 0.982 levels there and 2.407 at eight pixels. Do not assume 32 pixels removes seams. Excluded Plus from full frames because of both boundary error and tile latency.

For each graph sampled 12 successive 128² center patches from the Phase E flower motion fixture and 12 from Big Buck Bunny starting at frame 300. Mean absolute output red change where corresponding input red was unchanged, in 8-bit levels (flower / Bunny): Small 1.327 / 0.170, Large 1.404 / 0.183, XLSR 1.403 / 0.197, General 1.417 / 0.466, Anime 1.860 / 0.547, Plus 2.114 / 1.034. This flags sensitivity to nearby motion and compression, not a motion-compensated flicker score. No candidate demonstrated improved temporal stability.

**Inspection.** The astronaut reference favored Large (27.51 dB, block SSIM 0.8938) over General (22.86, 0.7940) and Plus (23.60, 0.7900). On JPEG quality 15, Plus scored higher SSIM than Large (0.6343 vs 0.5828) despite destroying facial structure. Both restoration models sharpened brickwork and roof edges but changed characters and invented texture. Plus added detail to rocket hardware and grass, with unnatural eyes and distorted mouths on blurry input. General made the blurred beach silhouette very hard-edged. Anime flattened photographic textures. XLSR resembled Small without a clear quality advantage. Local comparison sheets include full-resolution crops only. No facial recovery or general image-quality claim.

**Repeatability.** Build experiments/Runtime in Release. Run Runtime.exe restore LABEL MODEL tests/Images/obj tests/Video/obj/G experiments/Runtime/obj/H, using Small, Large, XLSR, General, Anime or Plus and the corresponding pinned graph or PTH. Append a numeric context margin for full-frame processing. Append extra followed by the local beach clip and building.jpg for the facade and three downsampled box-blurred frames. Use Reference with the Small path for the extra Lanczos column. Run Runtime.exe sheets experiments/Runtime/obj/H to combine the columns. Input fixtures, weights, logs, final assembled frames and PNG sheets stay local.

## Phase I — reliability, GTX 1650 / Ryzen 5 4600H

Production VideoProcessor in the Release test harness, DirectML, 2× from 640×360 to 1280×720. Six repeats of five seconds of real motion sampled at 10 fps with generated flash/tone markers, 300 frames total. Export wall clock includes preflight and validation, excludes fixture construction, model file resolution and independent readback. Each model started with a separate session. Working sets are process samples at 25/50/75/100% of frames, not peaks or VRAM.

| Model | Seconds | Processing fps | Output bytes | Working set MiB |
|---|---:|---:|---:|---|
| QuickSRNetSmall | 24.81 | 12.09 | 14,494,251 | 402/403/402/400 |
| QuickSRNetLarge | 65.87 | 4.55 | 14,496,324 | 428/422/422/422 |

Both exports had monotonic progress, 300 decoded frames, zero maximum PTS deviation from the fixture clock and correct flash cadence. All six detected tone onsets were +0.10 ms from target in source and both outputs. No measurable accumulated offset in this test. This does not establish subjective lip sync, texture stability or uninterrupted long-form performance.

Packaged Release with opt-in VideoSmoke exercised Light and Dark, image export and comparison load, video exports, pause after current, shared scheduler, missing/restored files, 720p through 4K playback, slider, seeks, volume/mute, detail, pan, fit and fullscreen through live controls. Peak sampled session-clock separation across runs was 0.024 ms, not measured screen presentation skew. Six motion window closes left 393/414/413/414/412/415 MiB private memory and 1931/1983/1979/2001/2026/2048 handles. Exclusive file reopens passed. Handle growth merits a longer soak before concluding there is no leak. Native close with a comparison and active export left zero tracked comparisons, scheduler idle, state Cancelled, no partial output and the process exited.

Local compatibility spot checks found AVI H.264/raw AAC without validated profile, WMV2/WMA2, MKV H.264 with uncertain scan and VP9/Opus outside verified support. No representative MOV available. No new format approved. Generated rotated and variable-timing MP4s rejected. The fixture encoder normalized timestamps, so the test splits the fixture's MP4 timing table into unequal intervals before import.

## Phase J — packaged UI and comparison endurance

On the GTX 1650 system at 100% scaling with Windows Dark, the opt-in Release driver used real WinUI controls, an isolated preference file and existing test media. Light preview, Cancel, Dark Save and restart with saved folder passed. System resolved to Dark. Settings Save initially resolved to #4CC2FF in Dark. After switching to app-owned keys, Save resolved to #FF801D. Import Close resolved to #AA4400 in Light and #FF801D in Dark. Normal accent text/background contrast calculated from resource colors is 5.94:1 Light and 7.32:1 Dark. These checks do not cover every native interaction state.

The Release run exercised both model defaults and help, genuine DirectML exports, pause after current, shared scheduling, duplicate and mixed import dialogs, missing/restored output, image comparison load and video playback. Peak sampled session-clock gap was 0.014 ms on the short pair. Both paused positions tracked three seeks. This measures session clocks only.

For the 30-second motion pair, each cycle opened both players, started playback and closed during playback or immediately after requesting a seek. After every pair the driver waited two seconds and opened both media files exclusively. Six warm-up closes yielded 2132/2171/2214 process handles. Subsequent pair samples through close 30 were 2099/2143/2196/2179/2231/2269/2308/2214/2250/2301/2328/2374. Private memory ranged 388–419 MiB after warm-up. The 30 close calls including alternate seek requests took 19–39 ms (mean 27.5 ms). After eight additional idle seconds, 2232 handles and 290 MiB remained. A test-only managed collection and three more seconds yielded 2134 handles and 276 MiB. Counts rose during churn and returned near warm-up after settling. No persistent handle leak established. No production collection or playback redesign.

A separate Debug run stalled after 20 closes, recovered, then stopped responding after 24 and required termination of the test process. An earlier Release smoke run exited during mixed import after immediate programmatic dialog dismissal. With the test waiting 400 ms after dialog opening for template inspection, mixed import passed in both configurations. Neither incident has a proven root cause. Retest rapid dismissal and prolonged repeated closes interactively. No claim of a complete hang fix.

## Phase K — stability investigation

The original import incident has a Windows Error Reporting signature of 0x8000FFFF (StackHash12_41a, WinUI stowed exception 0xC000027B). The record identifies no failing application frame. The opt-in driver now timestamps imports and native teardown, captures unhandled exceptions, tests immediate dialog dismissal as well as delayed inspection and reports liveness off the UI thread. The test watchdog reports inactivity after 15 s and bounds a stalled test at approximately 45–50 s. It is absent in production.

On the GTX 1650 system, initial instrumented Debug and Release each completed 50 cycles. The first Release run included a 1,147 ms close with 1,128 ms between clearing the original source and starting disposal. On a subsequent Release run with both surfaces already detached, cycle 6 (pending seek) blocked for 26,830 ms inside the second player Source reset. The watchdog logged two stalls with unchanged process CPU time. The operation eventually returned, with a 26,870 ms close. Removing the explicit resets alone reproduced a block inside disposal of the second player in Debug. The watchdog stopped that isolated test after 45.58 s without progress. The final change also moves player and source disposal off the dispatcher after both visual surfaces detach. The evidence localizes this reproduced stall. There is no stack proving the original Phase J Debug stall was identical.

A separate test assumption also failed. The short transport check sampled a paused clock at 300 ms. A successful run required 390 ms before observing 50 ms of playback. The test now waits up to five seconds for clock advancement with diagnostics on failure. This changes test timing only.

### Phase K final packaged results

Each configuration completed 50 consecutive real-motion playback closes, alternating playing and seeking. Both files reopened exclusively after release. UI close and additional native drain times in milliseconds are range (mean).

| x64 | UI close | Additional drain | Close 6 | Close 50 | Idle 8 s | Test GC + 3 s | Additional 24 s idle |
|---|---|---|---|---|---|---|---|
| Debug | 25–35 (27.76) | 10–88 (14.26) | 387/2197/84 | 424/2612/78 | 311/2453/56 | 293/2421/57 | 291/2377/53 |
| Release | 27–44 (30.44) | 10–16 (12.22) | 400/2151/78 | 415/2568/76 | 295/2434/57 | 288/2396/58 | 288/2369/54 |

Samples give private MiB / handles / threads. Zero of 50 comparison windows remained reachable after collection in either configuration. Handles fell during idle but remained 180 and 218 above warm-up respectively. A longer run with handle-type tracing is needed to establish a plateau or identify a leak. Production does not force collection.

Three rounds of mixed valid, duplicate and invalid imports per workspace did not reproduce the historical Release exit. Its cause remains unknown. Release passed the combined run including repeated exports, both models in both workspaces, comparison during active processing and shutdown cancellation. Two Fast Upscale 2× fixture exports measured 3.93 and 4.11 processing FPS. Short-pair peak player clock differences were 0.020 ms Debug and 0.021 ms Release. These measure reported positions only.

After Debug cycle 50 the separate shutdown scenario exceeded a 30 s wait for active tile progress. The app exited cleanly. A focused rerun with progress logging checked 599 frames in 4.4 s, played comparisons during GPU processing and shut down with the job cancelled, scheduler idle and zero tracked comparisons. The initial timeout remains unexplained. No incomplete output remained.

Normal Debug and Release x64 builds each had zero errors and warnings. Packaged tests ran in both configurations. Normal Release startup and shutdown passed after restoring the production build. All 71 image checks and 11 video safety cases passed, including pixel-identical image CPU recovery after injected GPU loss and video failure without CPU fallback. Verified all 15 production assets including four model file hashes and two license notices. No personal media or experimental models found. Network disconnection was not physically tested.

At 100% scaling on Windows Dark, keyboard navigation switched workspaces, opened format guidance and returned focus on Escape. UI Automation exposed names and model help. System resolved Dark. Light preview, Cancel, Dark Save, folder persistence and restart passed. Dialog accents were #AA4400 in Light and #FF801D in Dark. Physical high contrast, Narrator speech, Windows Light with app Dark, visual focus and pointer states and 125%, 150% and 200% scaling remain manual checks.

## Phase K2 — Native ownership and import diagnostics

The packaged Release harness sampled its own x64 process handle table after warm-up and every ten closes. Each pair played the same motion comparison and closed once during playback and once during a seek. Samples include a two-second pause and exclusive reopen of both files. Thread and handle snapshots are adjacent, not atomic.

| Stage | Private MiB | Threads | Handles | Event | Composition | File |
|---|---:|---:|---:|---:|---:|---:|
| Warm 6 | 406 | 81 | 2157 | 697 | 20 | 84 |
| 50 | 441 | 74 | 2554 | 1106 | 64 | 76 |
| 100 | 453 | 81 | 3116 | 1571 | 114 | 81 |
| 150 | 443 | 78 | 3668 | 2034 | 164 | 80 |
| 200 | 450 | 79 | 4114 | 2475 | 214 | 81 |
| 56 s natural idle | 326 | 56 | 3939 | 2429 | 214 | 59 |
| Test collection and 27 s idle | 313 | 55 | 3898 | 2406 | 214 | 59 |

Private memory and threads settled. Handles continued growing during the run and stayed elevated at idle. No managed comparison windows survived test collection. Empty WinUI windows in a separate Release process without players also retained a composition handle per close (18 at 10, 68 at 60) and roughly one event per close (429 to 470). This accounts for only part of the playback slope. No production GC or manual closing of framework-owned handles.

All 20 rounds of mixed image and video imports with rapid dismissal and workspace switching passed before the 200 closes. The subsequent cancellation scenario rejected the motion clip on import. The test then attempted Single on an empty queue. This test failure is distinct from the historical WinUI process exit. The harness now records fixture rejection details and checks the queue before proceeding.

The earlier Release crash dump contains two XAML-associated stowed failures (0x8000FFFF and 0x80040111) under 0xC000027B. Neither stack was recoverable from the captured memory ranges. No causal application frame or specific unavailable class was established.

A separate packaged Debug run accepted that clip. Progress reported 591 frames checked at 4.4 s and the first processed frame of 720 at 6.213 s. Maximum observed interval between 100 ms dispatcher polls was 117 ms. Playback during processing, shutdown cancellation, idle scheduler and zero open comparisons passed. The prior watchdog logged gaps between test messages, which do not establish dispatcher deadlock. The original timeout remains unattributed.

The original 200 UI closes averaged 29.685 ms and peaked at 39 ms. In a second Release experiment, explicitly detaching both timeline controllers before disposal produced 4,154 handles at 200 closes and 4,009 after 56 seconds idle (2,451 Event, 214 Composition). This did not improve the trend and was reverted. All 20 additional mixed-import rounds passed. This run accepted the same motion clip, reached frame one in 6.031 s and passed concurrent playback and shutdown cancellation. No causal link between rejection and handle count was established.

Clearing blank window content before close in Debug still yielded 18 to 68 Composition handles between closes 10 and 60. Constructing and disposing players without playback gave 507 events at player 10 and 506 at 40. The additional events seen during actual playback remain unattributed. Future tracing should capture native allocation stacks for playback, decoding and visual attachment separately before changing ownership. No confirmed app-owned native handle was safe to close directly.

A second Debug run cancelled five active motion imports while switching tabs. No cancelled entry appeared. First export frame arrived after 6.106 s with maximum dispatcher poll interval 116 ms. Both Debug runs completed cancellation with idle scheduler and no tracked comparisons. The historical exit did not recur. These targeted tests included both model choices, shared scheduling, image and video comparison, duplicate filtering and collision-safe exports.

Normal Debug and Release x64 builds each had zero warnings and errors. Normal packaged Release started and closed successfully. At 100% on Dark, the guidance dialog focus rectangle previously touched the text. A six-unit inset cleared the text in a fresh keyboard capture. Escape restored focus to Supported video formats. UI Automation exposed 12 focusable comparison controls including playback, seek, mute and volume. High contrast resources use system colors. Actual contrast mode, Narrator speech, other scaling factors and visual comparison focus at those settings remain manual.
