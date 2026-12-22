param(
    [Parameter(Mandatory)]
    [string]$GameDirectory
)

$ErrorActionPreference = 'Stop'
$game = (Resolve-Path -LiteralPath $GameDirectory).Path
$sdk = dotnet --list-sdks | Where-Object { $_ -match '^8\.' } | Select-Object -Last 1
if (-not $sdk -or $sdk -notmatch '^(\S+) \[(.+)\]') { throw 'Install .NET SDK 8' }
$compiler = Join-Path $Matches[2] ($Matches[1] + '\Roslyn\bincore\csc.dll')
$references = @(
    'dotnet/System.Private.CoreLib.dll'
    'dotnet/System.Runtime.dll'
    'dotnet/System.Diagnostics.Process.dll'
    'dotnet/System.ComponentModel.Primitives.dll'
    'dotnet/System.Threading.Tasks.dll'
    'dotnet/netstandard.dll'
    'dotnet/mscorlib.dll'
    'BepInEx/core/BepInEx.Core.dll'
    'BepInEx/core/BepInEx.Unity.IL2CPP.dll'
    'BepInEx/core/0Harmony.dll'
    'BepInEx/core/Il2CppInterop.Runtime.dll'
    'BepInEx/interop/Assembly-CSharp.dll'
    'BepInEx/interop/Henley.dll'
    'BepInEx/interop/Il2Cppmscorlib.dll'
    'BepInEx/interop/UnityEngine.CoreModule.dll'
    'BepInEx/interop/UnityEngine.AudioModule.dll'
) | ForEach-Object {
    $path = Join-Path $game $_
    if (-not (Test-Path -LiteralPath $path -PathType Leaf)) {
        throw "Missing local game reference: $path"
    }
    "/r:$path"
}

# Restore managed decoders on the developer machine only.
$deps = Join-Path $PSScriptRoot 'decoder-deps'
& dotnet restore (Join-Path $PSScriptRoot 'Decoders.csproj') --packages $deps
if ($LASTEXITCODE -ne 0) { throw 'Decoder restore failed' }
$decoderFiles = @(
    (Join-Path $deps 'nlayer/1.11.0/lib/netstandard2.0/NLayer.dll'),
    (Join-Path $deps 'nvorbis/0.10.5/lib/netstandard2.0/NVorbis.dll')
)
foreach ($file in $decoderFiles) {
    if (-not (Test-Path $file)) {
        $name = Split-Path $file -Leaf
        $found = Get-ChildItem $deps -Recurse -Filter $name | Where-Object { $_.FullName -match '[\\/]lib[\\/]' } | Select-Object -First 1
        if (-not $found) { throw "Missing decoder: $name" }
    }
}
$decoderFiles = @('NLayer.dll','NVorbis.dll') | ForEach-Object {
    $name = $_
    (Get-ChildItem $deps -Recurse -Filter $name | Where-Object { $_.FullName -match '[\\/]lib[\\/]' } | Select-Object -First 1).FullName
}
$references += $decoderFiles | ForEach-Object { "/r:$_" }
$output = Join-Path $PSScriptRoot 'dist'
New-Item -ItemType Directory -Path $output -Force | Out-Null
$dll = Join-Path $output 'HxHCustomMusic.dll'
$source = Join-Path $PSScriptRoot 'HxHCustomMusic.cs'
$cryptoDir = Split-Path ((($references | Where-Object { $_ -match "System\.Runtime\.dll" } | Select-Object -First 1) -replace "^/(?:r|reference):","").Trim('"'))

foreach ($name in @(
    "System.Security.Cryptography.Algorithms.dll",
    "System.Security.Cryptography.Primitives.dll",
    "System.Security.Cryptography.dll"
)) {
    $path = Join-Path $cryptoDir $name
    if (Test-Path $path) {
        $references += "/reference:$path"
    }
}
& dotnet $compiler /langversion:latest /nologo /noconfig /nostdlib+ /target:library "/out:$dll" $references $source
if ($LASTEXITCODE -ne 0) { throw "Compiler exited with code $LASTEXITCODE" }
Copy-Item $decoderFiles $output -Force
Write-Output $dll


