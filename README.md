<p align="center">
  <img src="logo.png" width="128" alt="Stutter Sherlock logo">
</p>
 
<h1 align="center">Stutter Sherlock</h1>
 
<p align="center">Find out why your games stutter, freeze or crackle.</p>
 
## What it does
Your game freezes for a moment, FPS suddenly drops, or your headphones crackle. Stutter Sherlock records what your PC was doing at that moment and shows the likely cause.
 
## How it works
1. Press **Start** and play. In FPS mode (administrator), recording starts by itself when a fullscreen game is detected.
2. The chart tracks FPS, CPU, GPU, RAM and delays, and marks every stutter.
3. Click a stutter to see the likely cause: GPU limit, CPU bottleneck, low memory, busy disk, background apps or network lag.
4. Open **Latency** to list current problems and slow drivers.
5. Press **Fix problems** if you want help. It always asks first and offers a restore point.
 
## Why use it for games
- See *when* FPS dropped and what else was happening, instead of guessing.
- Tell apart hardware limits, background programs, drivers and network problems.
- Know which in-game settings or apps to change first.
 
It is a diagnostic tool, not an FPS booster. Causes are estimates, and it cannot fix every problem.
 
## Is it safe?
- Open source under the MIT license, so you can read every line.
- It does not inject code into games.
- Logs stay on your PC, in `%APPDATA%\StutterSherlock`. They are not uploaded.
- The optional network check pings `1.1.1.1`.
- Fixes are limited to a separate power plan and turning off Xbox game capture. Drivers are never changed.
- To undo fixes, run `%APPDATA%\StutterSherlock\undo.cmd`.
- The installer is not code-signed, so Windows SmartScreen may warn you.
 
## Install
Download `StutterSherlockSetup.exe` from Releases and run it. It builds the app on your PC, so it needs an internet connection and installs the .NET 8 SDK if missing.
 
