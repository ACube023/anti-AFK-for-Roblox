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
```

---

# 中文說明
基於 C# (.NET 6 WPF) 與 Windows Win32 API 開發的輕量化獨立版防閒置桌面工具，採用極簡深灰圓角介面設計。

核心功能
極簡深灰圓角介面：無邊框視窗設計，搭配自訂圓角灰底白字下拉選單、展開動畫與動態島數值輸入框。

目標視窗鎖定：自動偵測可見視窗（支援一鍵僅顯示 Roblox 視窗），即時顯示 HWND 與客戶區解析度。

雙傳送與動作模式：

瞬切模擬：短暫切換至目標視窗發送硬體掃描碼按鍵（Space / W / A / S / D）或指定座標點擊，完成後自動切回原工作視窗並支援發送後最小化。

純點擊：針對目標視窗內指定比例座標執行點擊，內建安全邊界與隨機像素微幅偏移。

視覺化座標選取器：點擊「選取位置」可開啟半透明十字準星覆蓋層，直接在遊戲畫面上點擊設定目標座標。

彈性排程與全域停止快捷鍵：支援自訂觸發間隔、隨機浮動秒數、即時倒數計時顯示，以及自訂全域緊急停止快捷鍵（預設 Ctrl + Shift + F8）。

主題色彩自訂：內建深色（黑白灰預設）、淺色與自訂 #RRGGBB 色碼模式，所有設定自動儲存至 config.json。

使用與編譯方式
直接從右側 Releases 下載 AntiAFK.exe 即可免安裝執行（若遊戲以系統管理員身分執行，請同樣以管理員身分開啟本程式）。

若需自行編譯，安裝 .NET 6.0 SDK 後執行 build_exe.bat 即可於 dist\AntiAFK.exe 產出單檔執行檔。
### 更新至 GitHub 指令

將上方內容儲存為專案根目錄（`C:\Users\user\Downloads\AntiAFK_CSharp_WPF_v3\AntiAFK_CSharp`）下的 **`README.md`** 後，在 PowerShell 執行：

```powershell
git add README.md
git commit -m "Add README.md"
git push
```
