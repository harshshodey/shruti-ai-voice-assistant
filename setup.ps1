# Download pinned, unmodified open-source dependencies and build Shruti.
# Hosted AI and speech services require separate accounts; their terms and limits apply.
param([switch]$AudioDependenciesOnly, [switch]$PrivateRuntime)
$ProgressPreference='SilentlyContinue'
$ErrorActionPreference = 'Stop'
$cachePath = Join-Path $PSScriptRoot 'work'
$modelsPath = Join-Path $PSScriptRoot 'models'
$runtimePath = Join-Path $PSScriptRoot 'runtime'
New-Item -ItemType Directory -Force $cachePath,$modelsPath,$runtimePath | Out-Null
function Get-CheckedFile([string]$url, [string]$destination, [string]$sha256) {
    if ((Test-Path -LiteralPath $destination) -and (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash -eq $sha256) { return }
    $partialPath = $destination + '.partial'
    Write-Output ('Downloading ' + [IO.Path]::GetFileName($destination))
    Invoke-WebRequest -UseBasicParsing -Uri $url -OutFile $partialPath
    if ((Get-FileHash -LiteralPath $partialPath -Algorithm SHA256).Hash -ne $sha256) { throw ('Checksum mismatch: ' + $destination) }
    Move-Item -LiteralPath $partialPath -Destination $destination -Force
}
if($PrivateRuntime){
    if($AudioDependenciesOnly){throw 'Choose full setup for private runtimes.'}
    $pythonArchive=Join-Path $cachePath 'python.tar.gz'
    $nodeArchive=Join-Path $cachePath 'node.zip'
    Get-CheckedFile 'https://github.com/astral-sh/python-build-standalone/releases/download/20261215/cpython-3.12.16%2B20261215-x86_64-pc-windows-msvc-install_only_stripped.tar.gz' $pythonArchive '51ce1061f62891598a63d3adefd55d4e6381ac82f2d2dbc7fe352511789831da'
    Get-CheckedFile 'https://nodejs.org/dist/v24.24.0/node-v24.24.0-win-x64.zip' $nodeArchive '97cde0e6f2bfc44422cdb37ea507ca06f257b8bd70852ee532d44684e46561fc'
    $tar=Join-Path ([Environment]::SystemDirectory) 'tar.exe'
    & $tar -xf $pythonArchive -C $runtimePath
    if($LASTEXITCODE){throw 'Python extraction failed.'}
    & $tar -xf $nodeArchive -C $runtimePath
    if($LASTEXITCODE){throw 'Node extraction failed.'}
}
if(-not $AudioDependenciesOnly){
$wakeZip = Join-Path $cachePath 'whisper-bin-x64.zip'
Get-CheckedFile 'https://github.com/ggml-org/whisper.cpp/releases/download/b5907/whisper-bin-x64.zip' $wakeZip 'ecca07b277d943e9b9f4712856a144b857271a6b333104e511e1988e80db582b'
Get-CheckedFile 'https://huggingface.co/ggerganov/whisper.cpp/resolve/main/ggml-base.en.bin' (Join-Path $modelsPath 'ggml-base.en.bin') 'a03779c86df3323075f5e796cb2ce5029f00ec8869eee3fdfb897afe36c6d002'
Expand-Archive -LiteralPath $wakeZip -DestinationPath (Join-Path $runtimePath 'whisper') -Force
$llamaZip = Join-Path $cachePath 'llama-runtime.zip'
Get-CheckedFile 'https://github.com/ggml-org/llama.cpp/releases/download/b11510/llama-b11510-bin-win-cpu-x64.zip' $llamaZip 'e56a5c6713751e5b5943271558a8abe46e83e0602232ba32a71d2dea789d8fe9'
Expand-Archive -LiteralPath $llamaZip -DestinationPath $runtimePath -Force
Get-CheckedFile 'https://huggingface.co/Qwen/Qwen2.5-1.5B-Instruct-GGUF/resolve/main/qwen2.5-1.5b-instruct-q4_k_m.gguf' (Join-Path $modelsPath 'qwen2.5-1.5b-instruct-q4_k_m.gguf') '6a1a2eb6d15622bf3c96857206351ba97e1af16c30d7a74ee38970e434e9407e'
$voskZip = Join-Path $cachePath 'vosk-runtime.zip'
Get-CheckedFile 'https://github.com/alphacep/vosk-api/releases/download/v0.3.45/vosk-win64-0.3.45.zip' $voskZip 'F1DCC9CCA460630F81EA8F71794F69C80BED6556D2A4E6237B5785E1D2DFF34B'
Expand-Archive -LiteralPath $voskZip -DestinationPath $cachePath -Force
Get-ChildItem -LiteralPath (Join-Path $cachePath 'vosk-win64-0.3.45') -Filter '*.dll' | Copy-Item -Destination $PSScriptRoot -Force
$speechZip = Join-Path $cachePath 'speech-model.zip'
Get-CheckedFile 'https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip' $speechZip '30F26242C4EB449F948E42CB302DD7A686CB29A3423A8367F99FF41780942498'
Expand-Archive -LiteralPath $speechZip -DestinationPath $modelsPath -Force
}
$audioPackages = @(
    @('NAudio.Core', '794645DBFD30E4880663D52D9D9224D55C301FA54228FF623C95D572C7887347'),
    @('NAudio.WinMM', '48DA978D715F219489C050EE8C32C64F80FF73718EBA237EBCBC636BA5902BE3'),
    @('NAudio.Wasapi', 'C8396B8DBAB86A2619EDFD9158BEAF18C21CB86677099B5594950FD8651B9D1A')
)
foreach ($package in $audioPackages) {
    $packageId = $package[0].ToLowerInvariant()
    $packageArchive = Join-Path $cachePath ($packageId + '.zip')
    Get-CheckedFile "https://api.nuget.org/v3-flatcontainer/$packageId/2.2.1/$packageId.2.2.1.nupkg" $packageArchive $package[1]
    $packageDirectory = Join-Path $cachePath $packageId
    Expand-Archive -LiteralPath $packageArchive -DestinationPath $packageDirectory -Force
    Copy-Item -LiteralPath (Join-Path $packageDirectory ('lib/netstandard2.0/' + $package[0] + '.dll')) -Destination $PSScriptRoot -Force
}
& (Join-Path $PSScriptRoot 'build.ps1')
if($PrivateRuntime){
    $python=Join-Path $runtimePath 'python\python.exe'
    Write-Output 'Setting up local speech and PDF reading'
    & $python -I (Join-Path $PSScriptRoot 'tools\setup_heart.py')
    if($LASTEXITCODE){throw 'Voice setup failed.'}
    Write-Output 'Setting up document tools'
    & (Join-Path $PSScriptRoot 'Setup-Documents.ps1') -PythonPath $python
    & (Join-Path $runtimePath 'node-v24.24.0-win-x64\node.exe') --version
    if($LASTEXITCODE){throw 'Private Node runtime failed.'}
    Write-Output 'Shruti setup complete.'
}
elseif($AudioDependenciesOnly){Write-Output 'Developer build ready. Model/native runtime files were not downloaded; full voice/local inference is not configured by this mode.'}
else{Write-Output 'Build complete. Install Heart with python -I tools/setup_heart.py before opening Start-Shruti.vbs. Wake microphone starts enabled.'}
