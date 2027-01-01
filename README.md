<div align="center">
  <img src="banner1.gif" alt="Stutter Sherlock Banner" width="100%" />

  <br /><br />

  <a href="https://github.com">
    <img src="https://shields.io" alt="Latest Release" />
  </a>
  <a href="https://github.com">
    <img src="https://shields.io" alt="Total Downloads" />
  </a>
  <a href="https://github.com">
    <img src="https://shields.io" alt="License" />
  </a>
  <img src="https://shields.io" alt="Platform" />
  <img src="https://shields.io" alt=".NET 8" />

  <p align="center">
    <strong>Stop guessing why your games drop frames, freeze, or crackle.</strong><br />
    Real-time frame-time telemetry, DPC/ISR latency inspection, and root-cause diagnostics for Windows gamers.
  </p>

  <p align="center">
    <a href="#-installation"><strong>Download & Install</strong></a> •
    <a href="#-how-it-works"><strong>How It Works</strong></a> •
    <a href="#-root-cause-detection-matrix"><strong>Detection Matrix</strong></a> •
    <a href="#-privacy--safety"><strong>Safety & Transparency</strong></a>
  </p>
</div>

---

## 🎯 Overview

Your game freezes for a split second, frame times spike out of nowhere, or your audio crackles under load. Standard overlays show *that* your FPS dropped, but never **why**.

**Stutter Sherlock** continuously monitors system telemetry in the background and correlates every micro-stutter with hardware bottlenecks, background processes, driver latency, and network jitter—pinpointing the exact culprit the moment it happens.

> **Note:** Stutter Sherlock is a **precision diagnostic tool**, not snake-oil "FPS booster" bloatware. It gives you hard data so you know exactly which in-game setting, background app, or Windows configuration to adjust.

---

## ⚡ How It Works

```text
[ Fullscreen Game Detected ] ──▶ [ Telemetry Capture (FPS, CPU, GPU, RAM, DPC) ]
                                                    │
[ Actionable Root-Cause Report ] ◀── [ Stutter Event Correlated & Marked ]
```

1. **Launch & Play:** Click **Start** and jump into your game. When running in **FPS Mode** (Administrator), recording triggers automatically the instant a fullscreen game is detected.
2. **Real-Time Timeline:** The interactive chart tracks **FPS, frame times, CPU, GPU, RAM, disk I/O, and system delays**, placing visual markers on every detected stutter.
3. **Click-to-Diagnose:** Click any stutter marker on the timeline to inspect the exact system snapshot at that millisecond and view the primary bottleneck.
4. **Driver & Latency Audit:** Open the **Latency** tab to identify misbehaving drivers and active system bottlenecks.
5. **Safe Guided Fixes:** Click **Fix Problems** for automated remediation. It **always asks for confirmation first** and offers to create a **Windows System Restore Point** beforehand.

---

## 🔍 Root-Cause Detection Matrix

When a frame-time spike occurs, Stutter Sherlock evaluates multiple telemetry vectors to classify the bottleneck:

| Bottleneck Category | What Stutter Sherlock Analyzes | Typical Symptoms |
| :--- | :--- | :--- |
| **GPU Limit** | GPU core saturation, VRAM exhaustion, shader/render queue stalls | Heavy frame dips during explosions, high resolution, or ray tracing |
| **CPU Bottleneck** | Single-thread/main-thread saturation, core scheduling contention | Stutters in CPU-heavy towns, high player counts, or physics scenes |
| **Low Memory** | Physical RAM exhaustion, pagefile thrashing, working-set trims | Severe multi-second freezes when loading new map areas |
| **Busy Disk** | High storage queue depth, background reads/writes during asset streaming | Traversal stutters when moving quickly across open worlds |
| **Background Apps** | Sudden CPU/disk spikes from updaters, browsers, or overlays | Random periodic hitching unrelated to in-game action |
| **Network Lag** | Packet jitter, ICMP latency spikes, connection drops | Rubber-banding, desync, or online-only micro-freezes |

---

## 🛡️ Privacy & Safety

We believe system utilities should be completely transparent and easily reversible:

- **100% Open Source (MIT):** Audit every single line of source code in this repository.
- **Zero Game Injection:** Does **not** hook, inject DLLs, or modify game memory—completely safe with anti-cheat systems (VAC, EAC, BattlEye, Vanguard).
- **Local-Only Telemetry:** All logs and captures remain strictly on your machine in `%APPDATA%\StutterSherlock`. Nothing is ever uploaded.
- **Minimal Network Footprint:** The optional network check only sends lightweight pings to `1.1.1.1` to measure connection stability.
- **Non-Destructive Fixes:** Automated fixes are strictly scoped to creating a dedicated Windows Power Plan and disabling Xbox Game Capture. **System drivers are never modified.**
- **One-Click Undo:** Revert every change applied by the tool at any time by running:
  ```cmd
  %APPDATA%\StutterSherlock\undo.cmd
  ```

---

## 🚀 Installation

### Option 1: Official Installer (Recommended)
1. Go to the [**Releases**](https://github.com) page.
2. Download **`StutterSherlockSetup.exe`** and run it.
3. The installer automatically checks for the **.NET 8 SDK** (installing it if missing), builds the application cleanly on your machine, and creates your shortcuts.

> **Windows SmartScreen Notice:** Because this is a free, independent open-source project without a paid EV code-signing certificate, Windows SmartScreen may display an *"Unknown Publisher"* prompt. Click **More info** → **Run anyway** to proceed.

### Option 2: Build from Source
```powershell
git clone https://github.com
cd StutterSherlock
dotnet build -c Release
```

---

## ❓ FAQ

<details>
<summary><strong>Why does FPS Mode require Administrator privileges?</strong></summary>
<br />
Reading low-level ETW (Event Tracing for Windows) frame-time events, hardware performance counters, and kernel/driver DPC latency requires elevated Windows permissions. Standard user mode can still monitor basic process metrics, while Administrator mode unlocks full frame-by-frame stutter correlation.
</details>

<details>
<summary><strong>Will this get me banned in multiplayer games?</strong></summary>
<br />
No. Stutter Sherlock reads external Windows performance counters and ETW telemetry passively. It never touches game files, processes, or memory.
</details>

<details>
<summary><strong>How do I completely undo any system tweaks?</strong></summary>
<br />
Run <code>%APPDATA%\StutterSherlock\undo.cmd</code> or restore the System Restore Point created prior to applying fixes.
</details>

---

## 📄 License

Distributed under the **MIT License**. See [`LICENSE`](LICENSE) for more information.
