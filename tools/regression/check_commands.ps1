# Run with the game's .NET runtime. A newer system CLR may be unsupported by Harmony.
param(
    [Parameter(Mandatory)][string]$GameData,
    [Parameter(Mandatory)][string]$ModDll,
    [string]$BaseLibDll = "$HOME/.nuget/packages/alchyr.sts2.baselib/3.4.10/lib/net9.0/BaseLib.dll",
    [string]$RelicChoicesDll
)
$ErrorActionPreference = 'Stop'
$out = Join-Path $PSScriptRoot '../../../builds/review/command-tests'
New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item "$GameData/*.dll" -Destination $out -Force
Copy-Item -LiteralPath $BaseLibDll -Destination "$out/BaseLib.dll" -Force
Copy-Item -LiteralPath $ModDll -Destination "$out/StS2Mod.dll" -Force
Copy-Item -LiteralPath "$GameData/sts2.runtimeconfig.json" -Destination "$out/Commands.runtimeconfig.json" -Force
$root = Split-Path (Get-Command dotnet).Source
$csc = Join-Path $root "sdk/$(dotnet --version)/Roslyn/bincore/csc.dll"
$refs = Get-ChildItem "$out/*.dll" | Where-Object {
    $_.Name -match '^(System\.|netstandard|mscorlib|StS2Mod|sts2|BaseLib|GodotSharp|0Harmony|Microsoft.CSharp)' -and $_.Name -notmatch 'Native'
} | ForEach-Object { "/reference:$($_.FullName)" }
dotnet $csc /nologo /noconfig /nostdlib /target:exe "/out:$out/Commands.dll" @refs "$PSScriptRoot/Commands.cs.txt"
if ($LASTEXITCODE) { throw 'Command tests failed to compile' }
$optional = @()
if ($RelicChoicesDll) { $optional += (Resolve-Path -LiteralPath $RelicChoicesDll).Path }
dotnet exec --runtimeconfig "$out/Commands.runtimeconfig.json" "$out/Commands.dll" @optional
if ($LASTEXITCODE) { throw 'Command tests failed' }
