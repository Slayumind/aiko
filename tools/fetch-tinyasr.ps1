# Fetches aiko_tinyasr.dll and its model of silence into artifacts/tinyasr, for voice input.
#
# The files are not kept in git. The build of Aiko.App runs this script when the folder is empty, so
# a fresh clone and the release build get the same files, checked against the SHA256 written here.
# They are ours: tools/build-tinyasr.ps1 makes them from the sources of tinyasr at one commit.

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$target = Join-Path $repo 'artifacts/tinyasr'
$release = 'https://github.com/Slayumind/aiko/releases/download/voice-model-2'

$files = [ordered]@{
    'aiko_tinyasr.dll'    = '1ccce56d58a04e7edbf56570de296d6297839e606b6067a00c9cd3c929da7014'
    'silero_vad.onnx'     = 'f6f4407b41e05e277e7f5cfd9b9ae957b1dfe763c6076a934734c0b448e09b31'
    'tinyasr-LICENSE.txt' = 'cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30'
}

$work = Join-Path ([IO.Path]::GetTempPath()) ("aiko-tinyasr-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work | Out-Null
try {
    foreach ($name in $files.Keys) {
        $path = Join-Path $work $name
        Invoke-WebRequest -Uri "$release/$name" -OutFile $path -UseBasicParsing
        $actual = (Get-FileHash -Algorithm SHA256 $path).Hash.ToLowerInvariant()
        if ($actual -ne $files[$name]) { throw "SHA256 of $name is $actual, expected $($files[$name])" }
    }

    # Only a whole set goes in place: the build looks at the library alone.
    New-Item -ItemType Directory -Force $target | Out-Null
    foreach ($name in $files.Keys) { Copy-Item (Join-Path $work $name) $target -Force }
}
finally {
    Remove-Item -Recurse -Force $work
}

Write-Host "tinyasr: $($files.Count) files in $target"
