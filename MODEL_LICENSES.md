# Dependency and model register

## Template inventory

Direct floating references resolved locally at M1. Reconfirm versions, transitive dependencies and redistribution terms before shipping. No new production dependency approved.

| NuGet source | Resolved version | Role |
|---|---|---|
| [Microsoft.WindowsAppSDK](https://www.nuget.org/packages/Microsoft.WindowsAppSDK/2.7.2) | 2.7.2 | WinUI runtime |
| [Microsoft.Windows.SDK.BuildTools](https://www.nuget.org/packages/Microsoft.Windows.SDK.BuildTools/10.0.28000.3231) | 10.0.28000.3231 | build |
| [Microsoft.Windows.SDK.BuildTools.WinApp](https://www.nuget.org/packages/Microsoft.Windows.SDK.BuildTools.WinApp/0.8.0) | 0.8.0 | packaged launch tooling |

## Research only

Windows ML, ONNX Runtime, DirectML and Microsoft VideoScaler require feasibility review. Prioritize Real-ESRGAN General x4v3. Alternatives include Real-ESRGAN x2plus, x4plus and AnimeVideo v3, ESRGAN, Real-CUGAN, Anime4K and BasicVSR++. No weights approved.

For each artifact record exact version, official source, code license, separate pretrained weight terms, commercial redistribution evidence, notices, conversion source/tool/options, SHA-256, bytes and approval. Unrecorded fields remain unresolved. Software without weights has no weight license. Block redistribution pending evidence. Compare bundling against optional downloads including package impact, advance size disclosure, integrity and offline restart.

## M2 probe

[Microsoft.Windows.AI.MachineLearning 2.5.103](https://www.nuget.org/packages/Microsoft.Windows.AI.MachineLearning/2.5.103) from existing cache, 52,171,159 bytes SHA-256 DABF9237C01A9A4801009ED1A099BC9704AE46CE531A3FC74CADA77AEBEC5097. Includes ORT and DirectML. Probe also uses [System.Numerics.Tensors 9.0.0](https://www.nuget.org/packages/System.Numerics.Tensors/9.0.0). Local test only, generated weights. No redistribution decision.

## M3 model evidence, 2026-12-17

- [Real-ESRGAN code](https://github.com/xinntao/Real-ESRGAN/blob/master/LICENSE) is BSD-3-Clause with notice, disclaimer and non-endorsement conditions. The [author's inference script](https://github.com/xinntao/Real-ESRGAN/blob/master/inference_realesrgan.py) identifies [General x4v3 v0.2.5.0](https://github.com/xinntao/Real-ESRGAN/releases/download/v0.2.5.0/realesr-general-x4v3.pth), 4,885,111 bytes, SHA-256 8DC7EDB9AC80CCDC30C3A5DCA6616509367F05FBC184AD95B731F05BECE96292. No separate grant verified for these weights. Do not redistribute. Local C# probe reads fixed tensor storage directly, constructs opset 13 Conv/PReLU, CRD pixel shuffle and nearest residual in memory. Graph 4,857,746 bytes, SHA-256 0416188BDDB36A35C9DF949A5D4F0BDAF88ED24BC88C095FA88F4EA9E8C494F5. No PyTorch parity claim.
- [Qualcomm model card](https://huggingface.co/qualcomm/QuickSRNetSmall) declares BSD-3-Clause for the published model including the linked pre-exported assets. [Original implementation license](https://github.com/quic/aimet-model-zoo/blob/develop/LICENSE.md) separately permits commercial redistribution under BSD terms. Initial feasibility selection. Preserve copyright, conditions and disclaimer with binaries and source, no endorsement. Before bundling archive the matching license and confirm release-specific applicability to the external data file as the ZIP includes no license text. No model shipped.
- [QuickSRNetSmall v0.69.0 FP32](https://qaihub-public-assets.s3.us-west-2.amazonaws.com/qai-hub-models/models/quicksrnetsmall/releases/v0.69.0/quicksrnetsmall-onnx-float.zip), publisher export QAIRT 2.51.0.260929181845 and ORT 1.30.0 per metadata, no local conversion. ZIP 129,160 bytes SHA-256 E839F18712DBACE998CC0DC17933C5F2AC45036F6AA87A6178ED9AE344F61F7D. ONNX 21,632 bytes 5A1399C3AA685F3F904B7CA3BC1FDCE110AFF3D905915A732AB4B11D4AB3BC75. External weights 132,480 bytes E377C1BFC040561B28B4931E7C4B27E6DF39D8848ADDB25EBDEEE3071B45DD64. Hashes measured locally.

## Package evidence

Windows ML Runtime and Windows App SDK license.txt distribution sections allow WindowsAppSDK NuGet-deployed files subject to significant app functionality, protective downstream terms, indemnity and restrictions. Retain notices including ThirdPartyNotices.txt and review final packaging. Standalone probe copies are not shipping assets. Tensors and WinApp package metadata specify MIT, preserve notices. SDK BuildTools is development-only under https://aka.ms/WinSDKLicenseURL, no redistribution assumed.

Local nupkg bytes and SHA-256 in inventory order:
- WindowsAppSDK 72437 CB8D6CA32448C9E4CAE374FA2FD85599221F8D816ED88BDF0399615B6A05133C
- BuildTools 22427665 8A4264AE5B6294FBE74718F954FE276A5EE88C0DF2B2483A6E5F53CE2BE963D0
- WinApp 60696485 85FC175F3101A4EA51E82F8EA3AF98F2AFF166F7DF0E1C82D3FE7B876B1BB6ED
- Tensors 453618 B750243C36002A62B28B1AC5D3FBC284AD340BA1494CC36ACA110611A0B1F959

## M5 distribution decision (historical, superseded in Phase A)

Local developer selection only. The [Qualcomm model card](https://huggingface.co/qualcomm/QuickSRNetSmall) declares BSD-3-Clause but its license section points to the original implementation. Release-specific coverage for the separately supplied data remains unresolved. Keep the graph, weights and Real-ESRGAN out of Git and MSIX. No download occurs in the app. Use the exact v0.69.0 FP32 hashes above. No new production package reference.

## Phase A bundled models — supersedes M5

Both official v0.69.0 FP32 model manifests explicitly declare MODEL_LICENSE_BSD_3_CLAUSE and name the [AIMET license](https://github.com/quic/aimet-model-zoo/blob/develop/LICENSE.md). Qualcomm's [contribution policy](https://github.com/qualcomm/ai-hub-models/blob/main/CONTRIBUTING.md) ties license_type to the source weights. This is model-specific evidence separate from the [AI Hub implementation license](https://github.com/qualcomm/ai-hub-models/blob/v0.69.0/LICENSE). Commercial binary redistribution permitted subject to reproducing notices, conditions and disclaimer and avoiding endorsement. Preserve both complete notices in Assets/QuickSRNetSmall-0.69.0 for both variants in every package. Recheck final Store layout at release.

- [QuickSRNetSmall manifest](https://github.com/qualcomm/ai-hub-models/blob/v0.69.0/src/qai_hub_models/models/quicksrnetsmall/manifest.yaml) and [asset list](https://github.com/qualcomm/ai-hub-models/blob/v0.69.0/src/qai_hub_models/models/quicksrnetsmall/release-assets.yaml). Fast uses M3 graph and external data, unchanged hashes above.
- [QuickSRNetLarge manifest](https://github.com/qualcomm/ai-hub-models/blob/v0.69.0/src/qai_hub_models/models/quicksrnetlarge/manifest.yaml) and [publisher export](https://qaihub-public-assets.s3.us-west-2.amazonaws.com/qai-hub-models/models/quicksrnetlarge/releases/v0.69.0/quicksrnetlarge-onnx-float.zip). General AI. Unmodified FP32 ZIP 1,638,739 bytes SHA-256 1E502571294303218CD1C821888FEF24D2BAA01C1FE8295B0C58CE28137EEE07. ONNX 73,194 bytes 596DC76793299F0FFBFDA2C249C3617CE36B83B58A3AF9D89A6E5B82D5D40876. External weights 1,739,520 bytes 1022618A3C90F686155E9F8591967EC557583E530849FD56C7000C5A15355DBA.
- The upstream Small metadata references a 3× checkpoint in its model history. The actual pinned release tensors and tests establish native 4× for both FP32 exports. Only these exact verified artifacts are approved. No model download, paid service or external installation. Real-ESRGAN remains local experiment only. Its 128² test conversion is 4,857,748 bytes SHA-256 167F385EEFE53D0079904F22EE07C09CFBA8CAE2F7FC9E854C923C1E2EDC246B.

## Phase H · Investigation only, 2026-12-19

No production or redistribution approval added. The following files are local under experiments/Runtime/obj. Sizes are bytes and hashes are SHA-256. License evidence is specific to the listed release and does not transfer to arbitrary conversions.

- **XLSR**. [Qualcomm v0.69.0 model manifest](https://github.com/qualcomm/ai-hub-models/blob/v0.69.0/src/qai_hub_models/models/xlsr/manifest.yaml) explicitly declares MODEL_LICENSE_BSD_3_CLAUSE and points to the [AIMET implementation license](https://github.com/quic/aimet-model-zoo/blob/develop/LICENSE.md). The [model card](https://huggingface.co/qualcomm/XLSR) also lists BSD-3-Clause. Commercial binary distribution under those terms requires retaining notices and disclaimers and avoiding endorsement. No advantage demonstrated for this product.
- **Real-ESRGAN x4plus**. The [Qualcomm v0.69.0 model manifest](https://github.com/qualcomm/ai-hub-models/blob/v0.69.0/src/qai_hub_models/models/real_esrgan_x4plus/manifest.yaml) separately declares MODEL_LICENSE_BSD_3_CLAUSE, linking the [upstream code license](https://github.com/xinntao/Real-ESRGAN/blob/master/LICENSE). The [general model card](https://huggingface.co/qualcomm/Real-ESRGAN-x4plus) labels the license “other”. The pinned publisher manifest supports commercial redistribution subject to BSD notice, disclaimer and non-endorsement terms. Reconcile the card and verify upstream weight provenance and notices before shipping. Not approved.
- **AnimeVideo v3**. [Upstream release](https://github.com/xinntao/Real-ESRGAN/releases/download/v0.2.5.0/realesr-animevideov3.pth), 2,504,012 B8A8376811077954D82CA3FCF476F1AC3DA3E8A68A4F4D71363008000A18B75D. Same BSD code as General x4v3, no separate commercial grant confirmed for either original PTH. Do not distribute. [Upstream configuration](https://github.com/xinntao/Real-ESRGAN/blob/master/inference_realesrgan.py) uses 16 inner convolutions for Anime and 32 for General. Local fixed-shape converter reads raw tensors by identifier from pinned archives without executing pickle. Anime opset 13 graph 2,488,208 D3740392E4274C22EE5B1EE7339A6CB0B6008BFA2D30C7C9D89658D105247D76. General graph as documented above. Independent PyTorch parity not established.
- **Real-CUGAN**. [Bilibili code](https://github.com/bilibili/ailab/blob/main/Real-CUGAN/LICENSE) is MIT with notice retention. No independent redistribution grant verified for a specific [pretrained release](https://github.com/bilibili/ailab/tree/main/Real-CUGAN). Screened out before weight acquisition. No compatibility or timing claim.

Unmodified FP32 publisher exports, no local model conversion for these two archives:

| Artifact | Bytes | SHA-256 |
|---|---:|---|
| [XLSR ZIP](https://qaihub-public-assets.s3.us-west-2.amazonaws.com/qai-hub-models/models/xlsr/releases/v0.69.0/xlsr-onnx-float.zip) | 110184 | CC9BDA4CB78652B897675E2AF32E7A45398DB598531DC500FF0A0961519A8F1C |
| xlsr.onnx | 53633 | 2EF465D28D7823DC02E9D5C208279EB224B6C451B2B764A6AA2B8066151AC3A3 |
| xlsr.data | 110656 | D1B1DE67ED1729774719030E71E45C0A453C3ADF9664479548E29E34F5D7EABA |
| [x4plus ZIP](https://qaihub-public-assets.s3.us-west-2.amazonaws.com/qai-hub-models/models/real_esrgan_x4plus/releases/v0.69.0/real_esrgan_x4plus-onnx-float.zip) | 62176233 | C3FA2805B924272FC881DE98CFBBEB343E9D1192FA93F2B1DFE8753B9AB65018 |
| real_esrgan_x4plus.onnx | 3318007 | 880D0E5C6C805F4EA9B46603AA765C54B510990CB5377597FD0BE414ED5FC16B |
| real_esrgan_x4plus.data | 66737664 | 28FADA125730D3C87D504D48DD8332837F65811EC431A570EA4919BA3EEE3287 |

## Phase L — 1.0.0.0 x64 local package audit

The controlling model decision is the Phase A entry above. Re-read both publisher manifests at tag v0.69.0 and the [tagged onboarding rules](https://github.com/qualcomm/ai-hub-models/blob/v0.69.0/CONTRIBUTING.md). Each explicitly uses MODEL_LICENSE_BSD_3_CLAUSE based on source weights and links AIMET. Commercial binary distribution is permitted under those notice and non-endorsement conditions. All four graph and data SHA-256 values inside the local MSIX match the registered values. Both associated notices match the repository. No new model, conversion or transfer of rights is assumed.

Distribution review uses the actual package files, not the licenses of benchmark projects. THIRD_PARTY_NOTICES.md maps the sources. The audit is scoped to these versions and must be refreshed for any different restore.

- Windows App SDK 2.7.2 and its Foundation, WinUI, Interactive Experiences, AI, Widgets, Search and ML components. Windows ML 2.5.103 supplies native ONNX Runtime 1.28.3, its managed binding and DirectML 1.15.4. Microsoft package licenses section 3 covers SDK-deployed binaries as components of an application with substantive functionality. Retain all notices, comply with redistribution restrictions, downstream protections and indemnity obligations. This is not a standalone DirectML redistribution grant. Verify publisher acceptance and applicable end-user terms before distribution.
- Microsoft .NET runtime 10.0.16 win-x64 and System.Numerics.Tensors 9.0.0 have identical MIT texts and distinct third-party notices. ONNX Runtime and C#/WinRT carry Microsoft MIT notices. WebView2 SDK 1.0.3719.77 loader and bindings carry Microsoft BSD-style terms. Retain the accompanying notices and disclaimers. No separate browser installer is bundled.
- [Windows SDK redistribution list](https://learn.microsoft.com/en-us/legal/windows-sdk/redist) permits unmodified projection files to enable WinRT calls. Confirmed byte identity of both projection DLLs against Microsoft.Windows.SDK.NET.Ref 10.0.26100.87. Included SDK terms and third-party notices. Windows Media Foundation and OS codecs remain external. Confirm distributor obligations for codecs in intended markets. No patent clearance is implied.
- BuildTools, WinApp build tooling, experimental models and test harnesses are outside the production payload. Template package images are not cleared as final branding. Replace with publisher-owned artwork and document provenance before release.
