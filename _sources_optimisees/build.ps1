# Compilation des mods optimises de DesktopGoose v0.31.
# Utilise le compilateur Roslyn (csc.exe) present dans le dossier temporaire.
# Ce script ne lance PAS GooseDesktop.exe.

$ErrorActionPreference = "Stop"

$Src       = $PSScriptRoot
$Root      = Split-Path $Src -Parent
$Bin       = Join-Path $Src "bin"
$Refs      = Join-Path $Src "resources"
$Mods      = Join-Path $Root "Assets\Mods"
$Api       = Join-Path $Root "GooseModdingAPI.dll"
$Csc       = "C:\Users\Eleve\AppData\Local\Temp\opencode\goose-tools\roslyn\tasks\net472\csc.exe"
$Framework = "C:\Windows\Microsoft.NET\Framework\v4.0.30319"

New-Item -ItemType Directory -Force -Path $Bin | Out-Null

$FrameworkRefs = @(
    (Join-Path $Framework "mscorlib.dll"),
    (Join-Path $Framework "System.dll"),
    (Join-Path $Framework "System.Core.dll"),
    (Join-Path $Framework "System.Drawing.dll"),
    (Join-Path $Framework "System.Windows.Forms.dll")
)

function Invoke-Compile {
    param(
        [string]$Name,
        [string]$OutputAssembly,
        [string[]]$Sources,
        [string[]]$ExtraRefs = @(),
        [string[]]$Resources = @()
    )

    $arguments = @(
        "/nologo",
        "/target:library",
        "/optimize+",
        "/nostdlib+",
        "/noconfig",
        "/langversion:7.3",
        "/deterministic+",
        "/out:$OutputAssembly"
    )
    foreach ($reference in $FrameworkRefs) { $arguments += "/r:$reference" }
    $arguments += "/r:$Api"
    foreach ($reference in $ExtraRefs) { $arguments += "/r:$reference" }
    foreach ($resource in $Resources) { $arguments += "/resource:$resource" }
    $arguments += $Sources

    Write-Host "=== Compilation de $Name ===" -ForegroundColor Cyan
    & $Csc @arguments
    if ($LASTEXITCODE -ne 0) {
        throw "Echec de compilation pour $Name (code $LASTEXITCODE)"
    }
}

# --- AcidGoose : assembly d'origine "DefaultMod" ---
Invoke-Compile -Name "AcidGoose" `
    -OutputAssembly (Join-Path $Bin "DefaultMod.dll") `
    -Sources @((Join-Path $Src "AcidGoose\ModEntryPoint.cs"), (Join-Path $Src "AcidGoose\AssemblyInfo.cs"))

# --- Autumn : assembly d'origine "GooseAutumn" ---
Invoke-Compile -Name "Autumn" `
    -OutputAssembly (Join-Path $Bin "GooseAutumn.dll") `
    -Sources @(
        (Join-Path $Src "Autumn\ModEntryPoint.cs"),
        (Join-Path $Src "Autumn\ChaseLeafPile.cs"),
        (Join-Path $Src "Autumn\LeafPile.cs"),
        (Join-Path $Src "Autumn\Easings.cs"),
        (Join-Path $Src "Autumn\sks92j3qSIIS.cs"),
        (Join-Path $Src "Autumn\AssemblyInfo.cs")
    )

# --- CageCtrl (Ctrl+Maj+clic droit : cage / liberation) ---
Invoke-Compile -Name "CageCtrl" `
    -OutputAssembly (Join-Path $Bin "CageCtrl.dll") `
    -Sources @((Join-Path $Src "CageCtrl\ModEntryPoint.cs"), (Join-Path $Src "CageCtrl\AssemblyInfo.cs"))

# --- GoosePlus (mod principal : limiteur de honks + cacardement en poursuite) ---
Invoke-Compile -Name "GoosePlus" `
    -OutputAssembly (Join-Path $Bin "GoosePlus.dll") `
    -Sources @((Join-Path $Src "GoosePlus\ModEntryPoint.cs"), (Join-Path $Src "GoosePlus\AssemblyInfo.cs")) `
    -ExtraRefs @((Join-Path $Framework "System.Management.dll"))

# --- SilenceGoose (Ctrl+Maj+M : oie muette / son reactive) ---
Invoke-Compile -Name "SilenceGoose" `
    -OutputAssembly (Join-Path $Bin "SilenceGoose.dll") `
    -Sources @((Join-Path $Src "SilenceGoose\ModEntryPoint.cs"), (Join-Path $Src "SilenceGoose\AssemblyInfo.cs"))

# --- Honcker ---
Invoke-Compile -Name "Honcker" `
    -OutputAssembly (Join-Path $Bin "Honcker.dll") `
    -Sources @((Join-Path $Src "Honcker\ModMain.cs"), (Join-Path $Src "Honcker\AssemblyInfo.cs"))

# --- VitesseEtCage ---
Invoke-Compile -Name "VitesseEtCage" `
    -OutputAssembly (Join-Path $Bin "VitesseEtCage.dll") `
    -Sources @((Join-Path $Src "VitesseEtCage\ModEntryPoint.cs"), (Join-Path $Src "VitesseEtCage\AssemblyInfo.cs"))

# --- HatGoos (reference Nett.dll, ressource embarquee) ---
Invoke-Compile -Name "HatGoos" `
    -OutputAssembly (Join-Path $Bin "HatGoos.dll") `
    -Sources @(
        (Join-Path $Src "HatGoos\HatGoosMod.cs"),
        (Join-Path $Src "HatGoos\Config.cs"),
        (Join-Path $Src "HatGoos\Resources.cs"),
        (Join-Path $Src "HatGoos\AssemblyInfo.cs")
    ) `
    -ExtraRefs @((Join-Path $Mods "HatGoos\Nett.dll")) `
    -Resources @("$(Join-Path $Refs 'HatGoos.Resources.resources'),HatGoos.Resources.resources")

# --- OnePunchGoose (ressource embarquee) ---
Invoke-Compile -Name "OnePunchGoose" `
    -OutputAssembly (Join-Path $Bin "OnePunchGoose.dll") `
    -Sources @(
        (Join-Path $Src "OnePunchGoose\ModEntryPoint.cs"),
        (Join-Path $Src "OnePunchGoose\FollowMouseLowAccelerationTask.cs"),
        (Join-Path $Src "OnePunchGoose\ParticleEngine.cs"),
        (Join-Path $Src "OnePunchGoose\Particles.cs"),
        (Join-Path $Src "OnePunchGoose\Environment.cs"),
        (Join-Path $Src "OnePunchGoose\Config.cs"),
        (Join-Path $Src "OnePunchGoose\Resources.cs"),
        (Join-Path $Src "OnePunchGoose\AssemblyInfo.cs")
    ) `
    -Resources @("$(Join-Path $Refs 'OnePunchGoose.Properties.Resources.resources'),OnePunchGoose.Properties.Resources.resources")

Write-Host "Toutes les compilations ont reussi." -ForegroundColor Green
Write-Host "Les DLL sont dans : $Bin"
