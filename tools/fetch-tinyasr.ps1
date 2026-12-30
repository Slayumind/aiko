# Fetches tinyasr for voice input into artifacts/tinyasr: our library around it, the speech model and
# the model of silence.
#
# The files are not kept in git. The build of Aiko.App runs this script when one of them is missing, so
# a fresh clone and the release build get the same files. native/tinyasr/release.sha256 names every file
# of our release and its SHA256; mac/Scripts/make-app.sh reads the same list. The libraries are ours:
# tools/build-tinyasr.ps1 and tools/build-tinyasr-mac.sh make them from the sources of tinyasr at one
# commit.

$ErrorActionPreference = 'Stop'

$repo = Split-Path -Parent $PSScriptRoot
$target = Join-Path $repo 'artifacts/tinyasr'
$release = 'https://github.com/Slayumind/aiko/releases/download/voice-model-2'

$work = Join-Path ([IO.Path]::GetTempPath()) ("aiko-tinyasr-" + [Guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force $work, $target | Out-Null
try {
    foreach ($line in Get-Content (Join-Path $repo 'native/tinyasr/release.sha256')) {
        $sha256, $name = $line -split '  ', 2
        if ($name -like '*.dylib') { continue }

        $ready = Join-Path $target $name
        if ((Test-Path $ready) -and (Get-FileHash -Algorithm SHA256 $ready).Hash -eq $sha256) { continue }

        $path = Join-Path $work $name
        Invoke-WebRequest -Uri "$release/$name" -OutFile $path -UseBasicParsing
        $actual = (Get-FileHash -Algorithm SHA256 $path).Hash.ToLowerInvariant()
        if ($actual -ne $sha256) { throw "SHA256 of $name is $actual, expected $sha256" }
        Move-Item $path $ready -Force
    }
}
finally {
    Remove-Item -Recurse -Force $work
}

Write-Host "tinyasr is in $target"
