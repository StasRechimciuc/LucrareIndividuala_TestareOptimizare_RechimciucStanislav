# FPS Microgame — Testare și Optimizare

Lucrare individuală — Rechimciuc Stanislav, grupa DJ2401, Facultatea de Matematică și Informatică, USM.

## Sursa proiectului
Template oficial **Unity Technologies "FPS Microgame" (ediția URP)**. Asset-ul a fost delistat de pe Unity Asset Store (confirmat — nu mai e disponibil pentru achiziție/download nou); conținutul a fost obținut printr-o copie comunitară GitHub (`allorans/FPS-Microgame`), verificată ca fiind identică structural cu originalul (scripturi, scene, manifest de pachete, URP 12.1.7). Toate asset-urile (modele, texturi, sunete, scripturi din `Assets/FPS/`) aparțin template-ului original Unity Technologies.

## Deschiderea proiectului
1. Unity Hub → Add → selectează acest folder (`05_Project`).
2. Editor necesar: **2021.3.45f1** (LTS). Dacă nu e instalat, Hub oferă instalarea automată.
3. Deschide proiectul — la primul import va reconstrui Library (câteva minute).

## Tag-uri git
- `original` — template-ul FPS Microgame nemodificat, commit inițial.
- `baseline` — după instrumentarea de măsurare (`Assets/Benchmark/`), fără modificări de gameplay.
- `final` — după ciclul de experimente de optimizare (0 din 3 acceptate — vezi `03_Performance/experimente/`).

Branch `optimization` conține istoricul complet al celor 3 experimente (fiecare commit urmat de revert dacă a fost respins).

## Build
```
Unity.exe -batchmode -nographics -quit -projectPath <cale_proiect> ^
  -executeMethod Benchmark.Editor.BuildScript.Build ^
  -bundleVersion 0.2.0 -buildLabel <eticheta> -logFile build.log
```
Scrie în `../04_Builds/<eticheta>/FPSMicrogame.exe`.

## Benchmark
```powershell
.\Assets\Benchmark\run_benchmark.ps1 -Label <eticheta> -Runs 3
```
Rulează build-ul de 3 ori cu `-benchmark`, scrie rezultate (CSV per cadru, `summary.json`, capturi de ecran, `.raw` Profiler, `Player.log`, `conditii.txt`) în `../03_Performance/<eticheta>/run<N>/`.

Necesită `-force-d3d12` (deja inclus în script) — pe D3D11, `FrameTimingManager` nu raportează CPU/GPU (verificat empiric).

## Analiză
```
pip install pandas matplotlib numpy
python ../03_Performance/analyze.py --compare baseline <eticheta>
python ../03_Performance/analyze.py --bottleneck baseline
```
Generează tabele Markdown/CSV și grafice în `../03_Performance/analysis/`.

## Structura instrumentării (`Assets/Benchmark/`)
- `PerfRecorder.cs` — pornește automat cu flag-ul `-benchmark`, 30s încălzire + 60s înregistrare, scrie metrici per-cadru + sumar.
- `Autopilot.cs` / `AutopilotInputHandler.cs` — scenariu determinist, input scriptat injectat în sistemul real de input (nu teleportare).
- `Editor/BuildScript.cs`, `Editor/SceneAnalysis.cs`, `Editor/SetupAutopilot.cs`, `Editor/SetupBuildSettings.cs`, `Editor/DiagRenderScale.cs` — utilitare de build și diagnostic.
- `run_benchmark.ps1` — orchestrare rulări.

Singura modificare pe cod de gameplay pentru instrumentare: `PlayerInputHandler.cs` — metodele publice au primit `virtual` (zero schimbare de comportament în joc normal).
