param(
    [Parameter(Mandatory=$true)][string]$GamePath,
    [string]$BepInExCore='',
    [ValidateSet('Slim','Curvy')][string]$BodyType='Slim',
    [string]$Dotnet='dotnet',
    [string]$SdkVersion='8.0.404'
)
$ErrorActionPreference='Stop'
$managed=Join-Path $GamePath 'valheim_Data\Managed'
if(-not $BepInExCore){$BepInExCore=Join-Path $GamePath 'BepInEx\core'}
$sdk=@(& $Dotnet --list-sdks)|Where-Object{$_ -match ('^'+[regex]::Escape($SdkVersion)+' \[')}|Select-Object -First 1
if(-not $sdk){throw "Install .NET SDK $SdkVersion or pass -SdkVersion for an installed SDK."}
if($sdk -notmatch '^\S+ \[(.+)\]$'){throw 'Could not read the installed SDK path'}
$compiler=Join-Path $matches[1] "$SdkVersion\Roslyn\bincore\csc.dll"
$names=@('mscorlib.dll','System.dll','System.Core.dll','netstandard.dll','UnityEngine.dll','UnityEngine.CoreModule.dll','UnityEngine.AnimationModule.dll','UnityEngine.PhysicsModule.dll','UnityEngine.ClothModule.dll','UnityEngine.JSONSerializeModule.dll','UnityEngine.InputLegacyModule.dll','UnityEngine.ScreenCaptureModule.dll','UnityEngine.ImageConversionModule.dll','UnityEngine.IMGUIModule.dll','assembly_valheim.dll','assembly_utils.dll','Splatform.dll','MagicaClothV2.dll','Unity.Mathematics.dll')
$refs=@($names|ForEach-Object{Join-Path $managed $_})+@((Join-Path $BepInExCore 'BepInEx.dll'),(Join-Path $BepInExCore '0Harmony.dll'))
$refs+=Join-Path $managed 'UnityEngine.AssetBundleModule.dll'
foreach($ref in $refs){if(-not(Test-Path -LiteralPath $ref)){throw "Missing local reference: $ref"}}
$sources=@(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -Filter '*.cs'|Sort-Object Name)
if($sources.Count -ne 25){throw 'Expected the complete 25-file source snapshot'}
$output=Join-Path $PSScriptRoot "build\$BodyType\Astra.FemaleOverhaul.dll"
New-Item -ItemType Directory -Path (Split-Path $output) -Force|Out-Null
$compileArgs=@($compiler,'/nologo','/noconfig','/nostdlib+','/optimize+','/target:library','/langversion:latest','/deterministic+',"/pathmap:$PSScriptRoot=AstraFemaleOverhaul","/out:$output")
if($BodyType -eq 'Slim'){$compileArgs+='/define:SLIM_DOWNLOAD'}
$compileArgs+=@($refs|ForEach-Object{'/reference:'+$_})
$compileArgs+=@($sources.FullName)
& $Dotnet @compileArgs
if($LASTEXITCODE -ne 0){throw 'Compilation failed'}
Write-Output $output
Write-Output ('SHA256 '+(Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant())
Write-Output 'Build only; the mod has not been installed.'
