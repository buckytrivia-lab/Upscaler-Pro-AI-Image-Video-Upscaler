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
