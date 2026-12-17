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
