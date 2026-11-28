param([string]$Dir = (Join-Path $PSScriptRoot "..\src\Translato\OcrModels"))

$ErrorActionPreference = "Stop"
$base = "https://www.modelscope.cn/models/RapidAI/RapidOCR/resolve/v3.10.0"
$files = @(
    @{ Name = "PP-OCRv6_det_small.onnx"; Url = "$base/onnx/PP-OCRv6/det/PP-OCRv6_det_small.onnx"; Sha = "090f04abcd9d9a7498bc4ebf677e4cb9bdce1fe4197ddb7e529f1ef44e1ff94f" },
    @{ Name = "PP-OCRv6_rec_small.onnx"; Url = "$base/onnx/PP-OCRv6/rec/PP-OCRv6_rec_small.onnx"; Sha = "6f327246b50388f3c176ae304bd95767ea6dc0c9ae92153ef8cbe210b3c14884" },
    @{ Name = "ppocrv6_dict.txt"; Url = "$base/paddle/PP-OCRv6/rec/PP-OCRv6_rec_small/ppocrv6_dict.txt"; Sha = "b5f2bfe2bdd9448429e3e82b51c789775d9b42f2403d082b00662eb77e401c5d" },
    @{ Name = "ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx"; Url = "$base/onnx/PP-OCRv5/cls/ch_PP-LCNet_x0_25_textline_ori_cls_mobile.onnx"; Sha = "54379ae5174d026780215fc748a7f31910dee36818e63d49e17dc598ecc82df7" },
    @{ Name = "eslav_PP-OCRv5_rec_mobile.onnx"; Url = "$base/onnx/PP-OCRv5/rec/eslav_PP-OCRv5_rec_mobile.onnx"; Sha = "08705d6721849b1347d26187f15a5e362c431963a2a62bfff4feac578c489aab" },
    @{ Name = "ppocrv5_eslav_dict.txt"; Url = "$base/paddle/PP-OCRv5/rec/eslav_PP-OCRv5_rec_mobile/ppocrv5_eslav_dict.txt"; Sha = "3e95f1581557162870cacdba5af91a4c6be2890710d395b0c3c7578e7ee5e6eb" },
    @{ Name = "korean_PP-OCRv5_rec_mobile.onnx"; Url = "$base/onnx/PP-OCRv5/rec/korean_PP-OCRv5_rec_mobile.onnx"; Sha = "cd6e2ea50f6943ca7271eb8c56a877a5a90720b7047fe9c41a2e541a25773c9b" },
    @{ Name = "ppocrv5_korean_dict.txt"; Url = "$base/paddle/PP-OCRv5/rec/korean_PP-OCRv5_rec_mobile/ppocrv5_korean_dict.txt"; Sha = "a88071c68c01707489baa79ebe0405b7beb5cca229f4fc94cc3ef992328802d7" }
)

New-Item -ItemType Directory -Force $Dir | Out-Null
foreach ($f in $files) {
    $path = Join-Path $Dir $f.Name
    $ok = (Test-Path $path) -and ((-not $f.Sha) -or ((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -eq $f.Sha))
    if ($ok) { continue }
    Write-Host "Downloading $($f.Name)"
    $tmp = "$path.part"
    Invoke-WebRequest -UseBasicParsing -Uri $f.Url -OutFile $tmp
    if ($f.Sha -and (Get-FileHash -LiteralPath $tmp -Algorithm SHA256).Hash -ne $f.Sha) {
        Remove-Item $tmp -Force
        throw "SHA-256 mismatch for $($f.Name)"
    }
    Move-Item -Force $tmp $path
}
Write-Host "OCR models are in $Dir"
