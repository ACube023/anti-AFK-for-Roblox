[README.md](https://github.com/user-attachments/files/35992718/README.md)
# AntiAFK for Roblox

A lightweight, standalone Windows desktop anti-AFK utility built with C# (.NET 6 WPF) and Win32 APIs, featuring a minimalist dark-gray Executor-style interface, custom animated dropdowns, visual coordinate picking, and flexible input scheduling.

---

## Features

- **Minimalist Dark-Gray Executor UI**: Frameless window with custom rounded gray-and-white dropdown menus, smooth chevron rotation and expansion animations, and Dynamic Island numeric inputs.
- **Target Window Locking**: Enumerates visible windows with a one-click filter for Roblox instances, displaying live `HWND` and client-area resolution (`Width x Height`).
- **Dual Dispatch & Action Modes**:
  - **Brief Foreground**: Briefly brings the target window to the foreground to dispatch hardware scan-code keystrokes (`Space`, `W`, `A`, `S`, `D`) or relative clicks, restores your previous active window, and optionally minimizes the target window afterward.
  - **Foreground Click**: Sends direct mouse clicks at configured `(X, Y)` client ratios with randomized pixel jitter within safe margins.
- **Visual Point Picker**: Launches a translucent crosshair overlay (**Pick Point**) directly over the target window so you can visually click to set `(X, Y)` coordinates.
- **Flexible Interval & Jitter Scheduling**: Set any non-negative interval in seconds alongside random timing jitter (`±0` to `±60s`) with real-time countdown and execution counters.
- **Global Emergency Stop Hotkey**: Customize modifier combinations (`Ctrl`, `Shift`, `Alt`) and trigger keys (default: `Ctrl + Shift + F8`) to immediately halt active schedules from anywhere in Windows.
- **Theme Customization & Auto-Save**: Switch between Dark (default), Light, or custom `#RRGGBB` palettes; all settings are automatically persisted to `config.json`.

---

## Quick Start (Pre-built Release)

1. Go to the [**Releases**](https://github.com/ACube023/anti-AFK-for-Roblox/releases) page and download **`AntiAFK.exe`** (or extract `AntiAFK_CSharp_EXE.zip`).
2. Launch **`AntiAFK.exe`** directly — it is packaged as a self-contained single-file executable and requires no separate .NET Runtime installation.
3. Select your target game window, configure the interval and action settings, and click **Start**.

> **Note**: If the target game runs with Administrator privileges, run `AntiAFK.exe` as Administrator so Windows allows foreground focus and input dispatch.

---

## Build from Source

### Prerequisites
- Windows 10 / 11 (x64)
- [.NET 6.0 SDK](https://dotnet.microsoft.com/download/dotnet/6.0)

### Build Steps
```powershell
git clone [https://github.com/ACube023/anti-AFK-for-Roblox.git](https://github.com/ACube023/anti-AFK-for-Roblox.git)
cd anti-AFK-for-Roblox
.\build_exe.bat
