# Builds aiko_tinyasr.dll, the library that reads speech with tinyasr, into artifacts/tinyasr.
#
# Only the person who makes a new version of the library runs this: it needs Rust (cargo in PATH, or
# its path in -Cargo). Everybody else gets the ready files from our release, with fetch-tinyasr.ps1.
#
# tinyasr is Apache 2.0 (THIRD-PARTY-NOTICES.md). Its sources come from one commit, and each file is
# checked against native/tinyasr/sources.sha256: the code that is built is the code that was read.
#
#   pwsh -NoProfile -File tools/build-tinyasr.ps1
#   pwsh -NoProfile -File tools/build-tinyasr.ps1 -Cargo <folder>\bin\cargo.exe

param([string]$Cargo = 'cargo')

$ErrorActionPreference = 'Stop'

$commit = 'c2e03f26442ab2e4b9e14c3919a85eede2f86d84'
$origin = "https://raw.githubusercontent.com/dkaraush/tinyasr/$commit"

# Tells speech from silence. The library reads it unpacked, from the folder of the app.
$silence = @{
    Url      = "$origin/models/silero_vad.onnx.gz"
    Sha256   = '4f4fd094f7d05a852d037c5c190c91fd2c0b87047f4f788da63ad7322e7fbc13'
    Unpacked = 'f6f4407b41e05e277e7f5cfd9b9ae957b1dfe763c6076a934734c0b448e09b31'
    Name     = 'silero_vad.onnx'
}

$repo = Split-Path -Parent $PSScriptRoot
$crate = Join-Path $repo 'native/tinyasr'
$build = Join-Path $repo 'artifacts/tinyasr-build'
$sources = Join-Path $build 'tinyasr'
$target = Join-Path $repo 'artifacts/tinyasr'

function Assert-Hash($path, $sha256) {
    $actual = (Get-FileHash -Algorithm SHA256 $path).Hash.ToLowerInvariant()
    if ($actual -ne $sha256) {
        [IO.File]::Delete($path)
        throw "SHA256 of $path is $actual, expected $sha256"
    }
}

foreach ($line in Get-Content (Join-Path $crate 'sources.sha256')) {
    $sha256, $name = $line -split '  ', 2
    $path = Join-Path $sources $name
    if (-not (Test-Path $path)) {
        New-Item -ItemType Directory -Force (Split-Path -Parent $path) | Out-Null
        Invoke-WebRequest -Uri "$origin/$name" -OutFile $path -UseBasicParsing
    }
    Assert-Hash $path $sha256
}

$env:CARGO_TARGET_DIR = Join-Path $build 'target'
# A panic keeps the path of its source file: without this the folder of this machine is in the library.
# The encoded form, because a path may have spaces.
$env:CARGO_ENCODED_RUSTFLAGS = "--remap-path-prefix=$repo=aiko"
foreach ($step in 'test', 'build') {
    & $Cargo $step --release --locked --offline --manifest-path (Join-Path $crate 'Cargo.toml')
    if ($LASTEXITCODE -ne 0) { throw "cargo $step failed" }
}

New-Item -ItemType Directory -Force $target | Out-Null
Copy-Item (Join-Path $env:CARGO_TARGET_DIR 'release/aiko_tinyasr.dll') $target -Force
Copy-Item (Join-Path $sources 'LICENSE') (Join-Path $target 'tinyasr-LICENSE.txt') -Force

$packed = Join-Path $build "$($silence.Name).gz"
if (-not (Test-Path $packed)) { Invoke-WebRequest -Uri $silence.Url -OutFile $packed -UseBasicParsing }
Assert-Hash $packed $silence.Sha256
$from = [IO.Compression.GZipStream]::new([IO.File]::OpenRead($packed), [IO.Compression.CompressionMode]::Decompress)
$to = [IO.File]::Create((Join-Path $target $silence.Name))
try { $from.CopyTo($to) } finally { $to.Dispose(); $from.Dispose() }
Assert-Hash (Join-Path $target $silence.Name) $silence.Unpacked

Get-ChildItem $target | ForEach-Object { "{0,12}  {1}  {2}" -f $_.Length, (Get-FileHash -Algorithm SHA256 $_.FullName).Hash.ToLowerInvariant(), $_.Name }
