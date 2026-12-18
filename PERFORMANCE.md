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
