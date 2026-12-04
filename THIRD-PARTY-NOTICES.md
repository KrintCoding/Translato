# Third-party notices

Translato is distributed under the GNU General Public License v3.0 or later (see [LICENSE](LICENSE)). Release builds include the following third-party components.

| Component | License | Source |
|---|---|---|
| Windows App SDK runtime, including WinUI 3 and Windows ML | Microsoft Software License Terms for the Windows App SDK (the source code on GitHub is MIT) | https://github.com/microsoft/WindowsAppSDK |
| WebView2 SDK (included by the Windows App SDK) | BSD-3-Clause | https://www.nuget.org/packages/Microsoft.Web.WebView2 |
| .NET runtime and libraries, including System.Drawing.Common | MIT | https://github.com/dotnet/runtime |
| Windows Community Toolkit (SettingsControls, Primitives) | MIT | https://github.com/CommunityToolkit/Windows |
| RapidOcrNet | Apache-2.0 | https://github.com/BobLd/RapidOcrNet |
| ONNX Runtime | MIT | https://github.com/microsoft/onnxruntime |
| SkiaSharp | MIT | https://github.com/mono/SkiaSharp |
| Clipper2 | BSL-1.0 | https://github.com/AngusJohnson/Clipper2 |
| Mozilla root certificates (`Assets\cacert.pem`, extracted by curl), used when Windows lacks a root certificate | MPL-2.0 | https://curl.se/docs/caextract.html |
| PaddleOCR models: PP-OCRv6 small (detection and multilingual recognition), PP-OCRv5 East Slavic and Korean recognition, text line orientation. ONNX conversion by RapidOCR. | Apache-2.0 | https://github.com/PaddlePaddle/PaddleOCR, https://github.com/RapidAI/RapidOCR |

The license texts for the Windows App SDK, Windows ML, WebView2 SDK, .NET, Windows Community Toolkit, ONNX Runtime, SkiaSharp, Clipper2 and Apache-2.0 (RapidOcrNet and the PaddleOCR models) ship with Translato in the `licenses` folder next to `Translato.exe`. In an installed copy, that is `app\licenses` inside the installation folder. The Apache-2.0 text is also in this repository under [licenses/](licenses/). The NuGet packages and their versions are listed in `src/Translato/Translato.csproj`.

The installer is built with [Inno Setup](https://jrsoftware.org/isinfo.php), which is free software under its own license.

## Media

`src/Translato/Assets/PreviewScene.jpg` is a frame from *Tears of Steel*, © Blender Foundation | [mango.blender.org](https://mango.blender.org), licensed under [Creative Commons Attribution 3.0](https://creativecommons.org/licenses/by/3.0/). It was cropped and resized for the style preview.

## Online services

Translato can send recognized text to translation services that the user selects. These services are not part of Translato and have their own terms. The default service, MyMemory, is provided by Translated: https://mymemory.translated.net/terms-and-conditions
