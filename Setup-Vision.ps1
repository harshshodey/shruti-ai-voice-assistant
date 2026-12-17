# Optional local vision weights. Never replace an existing file with unknown contents.
$ErrorActionPreference='Stop'
$directory=Join-Path $PSScriptRoot 'models\vision'
[IO.Directory]::CreateDirectory($directory) | Out-Null
$base='https://huggingface.co/unsloth/Qwen3.5-0.8B-GGUF/resolve/6ab461498e2023f6e3c1baea90a8f0fe38ab64d0'
$files=[ordered]@{
    'mmproj-F16.gguf'='56e4c6cfe73b0c82e3e82bc518d7591997e61d81f723fc41a586f4fa69ea2453'
    'Qwen3.5-0.8B-Q4_K_M.gguf'='bd258782e35f7f458f8aced1adc053e6e92e89bc735ba3be89d38a06121dc517'
}
foreach($name in $files.Keys){
    $path=Join-Path $directory $name
    if(Test-Path -LiteralPath $path){
        if((Get-FileHash -LiteralPath $path).Hash -ne $files[$name]){throw "Unexpected file at $path. Left unchanged."}
    }else{
        $tmp=$path+'.'+[guid]::NewGuid()+'.partial'
        try{
            & curl.exe --proto '=https' --proto-redir '=https' --silent --show-error --fail --location --connect-timeout 15 --max-time 900 --output $tmp "$base/$name"
            if($LASTEXITCODE -ne 0){throw "Download failed for $name"}
            if((Get-FileHash -LiteralPath $tmp).Hash -ne $files[$name]){throw "Checksum mismatch for $name"}
            [IO.File]::Move($tmp,$path)
        }finally{if(Test-Path -LiteralPath $tmp){Remove-Item -LiteralPath $tmp}}
    }
    Write-Output "Verified $name"
}
