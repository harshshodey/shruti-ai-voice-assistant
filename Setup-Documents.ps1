param([string]$PythonPath)
$ErrorActionPreference = 'Stop'
$environment = Join-Path $PSScriptRoot 'runtime\documents'
$interpreter = Join-Path $environment 'Scripts\python.exe'
if (-not (Test-Path -LiteralPath $interpreter)) {
    if (-not $PythonPath) {
        $PythonPath = Join-Path $PSScriptRoot 'runtime\kokoro-python\Scripts\python.exe'
        if (-not (Test-Path -LiteralPath $PythonPath)) { $PythonPath = 'python.exe' }
    }
    & $PythonPath -I -m venv $environment
    if ($LASTEXITCODE) { throw 'Use -PythonPath with a working Python 3.12 installation.' }
}
& $interpreter -I -m pip --isolated install --disable-pip-version-check --only-binary=:all: --require-hashes -r (Join-Path $PSScriptRoot 'tools\documents.lock')
if ($LASTEXITCODE) { throw 'Could not install the document tools.' }
& $interpreter -I -m pip check
if ($LASTEXITCODE) { throw 'The document tools need repair.' }
