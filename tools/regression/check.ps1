$ErrorActionPreference = 'Stop'
$code = Join-Path $PSScriptRoot '../../StS2ModCode'
$out = Join-Path $PSScriptRoot '../../../builds/review/tests'
New-Item -ItemType Directory -Force $out | Out-Null
$root = Split-Path (Get-Command dotnet).Source
$sdk = dotnet --version
$csc = Join-Path $root "sdk/$sdk/Roslyn/bincore/csc.dll"
$runtime = Get-ChildItem "$root/shared/Microsoft.NETCore.App" -Directory | Sort-Object { [version]$_.Name } -Descending | Select-Object -First 1
$refs = Get-ChildItem "$root/packs/Microsoft.NETCore.App.Ref/$($runtime.Name)/ref/net$(([version]$runtime.Name).Major).0" -Filter '*.dll' | ForEach-Object { "/reference:$($_.FullName)" }
$sources = 'Spices/SpiceSaveData.cs','Spices/BlendSession.cs','Spices/BlendSlotsMessage.cs','Spices/BlendRetryMessage.cs','Spices/FreeBlendRestSiteState.cs','BardCode/Utils/AutoPlayEnergySnapshot.cs','Animation/SequenceClock.cs' | ForEach-Object { Join-Path $code $_ }
dotnet $csc /nologo /nullable:enable /target:exe "/out:$out/Check.dll" @refs @sources "$PSScriptRoot/Check.cs.txt"
if ($LASTEXITCODE) { throw 'Compilation failed' }
@{ runtimeOptions = @{ framework = @{ name = 'Microsoft.NETCore.App'; version = $runtime.Name } } } | ConvertTo-Json -Depth 4 | Set-Content "$out/Check.runtimeconfig.json"
dotnet "$out/Check.dll"
if ($LASTEXITCODE) { throw 'Regression failed' }

