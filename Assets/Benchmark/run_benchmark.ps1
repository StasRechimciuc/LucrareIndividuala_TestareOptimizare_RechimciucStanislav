# Ruleaza build-ul etichetat $Label de N ori (implicit 3), colecteaza frames.csv/summary.json/profiler
# in 03_Performance/<Label>/run<N>/, copiaza Player.log, scrie conditii.txt cu starea sistemului.
#
# Exemplu: .\run_benchmark.ps1 -Label baseline -Runs 3

param(
    [Parameter(Mandatory = $true)][string]$Label,
    [int]$Runs = 3,
    [int]$ScreenWidth = 1920,
    [int]$ScreenHeight = 1080
)

$ErrorActionPreference = "Stop"

$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path          # .../05_Project/Assets/Benchmark
$projectRoot = (Resolve-Path (Join-Path $scriptDir "..\..")).Path     # .../05_Project
$deliverablesRoot = (Resolve-Path (Join-Path $projectRoot "..")).Path # .../LucrareIndividuala...

$exePath = Join-Path $deliverablesRoot "04_Builds\$Label\FPSMicrogame.exe"
if (-not (Test-Path $exePath)) {
    Write-Error "Nu gasesc build-ul la $exePath. Ruleaza BuildScript.Build pentru eticheta '$Label' mai intai."
    exit 1
}

# Daca monitorul principal e mai mic decat rezolutia ceruta, adaptam automat (fereastra, nu fullscreen).
Add-Type -AssemblyName System.Windows.Forms
$screen = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
if ($screen.Width -lt $ScreenWidth -or $screen.Height -lt $ScreenHeight) {
    Write-Warning "Monitorul principal ($($screen.Width)x$($screen.Height)) e mai mic decat $ScreenWidth x $ScreenHeight. Adaptez la rezolutia monitorului."
    $ScreenWidth = $screen.Width
    $ScreenHeight = $screen.Height
}

# Citim CompanyName/productName din ProjectSettings ca sa gasim Player.log
$projSettingsPath = Join-Path $projectRoot "ProjectSettings\ProjectSettings.asset"
$companyName = "DefaultCompany"
$productName = "FPS-Microgame"
if (Test-Path $projSettingsPath) {
    $content = Get-Content $projSettingsPath -Raw
    if ($content -match "companyName:\s*(.+)") { $companyName = $matches[1].Trim() }
    if ($content -match "productName:\s*(.+)") { $productName = $matches[1].Trim() }
}
$playerLogPath = Join-Path $env:USERPROFILE "AppData\LocalLow\$companyName\$productName\Player.log"

$perfRoot = Join-Path $deliverablesRoot "03_Performance\$Label"
New-Item -ItemType Directory -Force -Path $perfRoot | Out-Null

for ($i = 1; $i -le $Runs; $i++) {
    $runDir = Join-Path $perfRoot "run$i"
    New-Item -ItemType Directory -Force -Path $runDir | Out-Null

    $profLog = Join-Path $runDir "${Label}_run${i}.raw"
    $argList = @(
        "-force-d3d12",
        "-screen-width", $ScreenWidth,
        "-screen-height", $ScreenHeight,
        "-screen-fullscreen", "0",
        "-benchmark",
        "-benchOut", "`"$runDir`"",
        "-profiler-enable",
        "-profiler-log-file", "`"$profLog`"",
        "-profiler-maxusedmemory", "256MB"
    ) -join " "

    Write-Host "=== Run $i/$Runs ($Label) ===" -ForegroundColor Cyan
    $startTime = Get-Date
    $proc = Start-Process -FilePath $exePath -ArgumentList $argList -PassThru -NoNewWindow -Wait
    $endTime = Get-Date
    $exitCode = $proc.ExitCode

    if (Test-Path $playerLogPath) {
        Copy-Item $playerLogPath (Join-Path $runDir "Player.log") -Force
    }
    else {
        Write-Warning "Nu am gasit Player.log la $playerLogPath"
    }

    $summaryPath = Join-Path $runDir "summary.json"
    $ok = (Test-Path $summaryPath) -and ($exitCode -eq 0)
    if (-not $ok) {
        Write-Warning "Run $i marcat NECOMPARABIL (exitCode=$exitCode, summary.json prezent=$(Test-Path $summaryPath)). Repeta aceasta rulare."
        "necomparabil: exitCode=$exitCode, summary_present=$(Test-Path $summaryPath)" | Out-File (Join-Path $runDir "STATUS.txt")
    }
    else {
        "ok" | Out-File (Join-Path $runDir "STATUS.txt")
    }

    # --- conditii.txt ---
    $cpu = (Get-CimInstance Win32_Processor | Select-Object -First 1).Name
    $gpu = (Get-CimInstance Win32_VideoController | Select-Object -First 1).Name
    $ramBytes = (Get-CimInstance Win32_ComputerSystem).TotalPhysicalMemory
    $ramGB = [math]::Round($ramBytes / 1GB, 1)
    $os = (Get-CimInstance Win32_OperatingSystem).Caption

    @"
Data/ora start: $startTime
Data/ora stop : $endTime
Build label   : $Label
Build exe     : $exePath
Rezolutie     : ${ScreenWidth}x${ScreenHeight}, fereastra (nu fullscreen)
Graphics API  : Direct3D12 (-force-d3d12; necesar ca FrameTimingManager sa raporteze CPU/GPU - pe D3D11 implicit returneaza mereu 0)
Quality       : (default proiect, nemodificat)
VSync         : 0 (fortat de PerfRecorder.cs)
targetFrameRate: 300 (fortat de PerfRecorder.cs)
Random seed   : 12345 (fortat de PerfRecorder.cs)
GPU           : $gpu
CPU           : $cpu
RAM           : $ramGB GB
OS            : $os
ExitCode      : $exitCode
Status        : $(if ($ok) { "ok" } else { "NECOMPARABIL" })
"@ | Out-File (Join-Path $runDir "conditii.txt")

    Write-Host "Run $i terminat (exitCode=$exitCode, status=$(if ($ok) {'ok'} else {'NECOMPARABIL'}))" -ForegroundColor $(if ($ok) { "Green" } else { "Red" })
}

Write-Host "Toate rularile pentru '$Label' s-au terminat. Rezultate in $perfRoot" -ForegroundColor Cyan
