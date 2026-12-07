using System;
using System.Threading;
using System.Threading.Tasks;

namespace AntiAFK;

public class KeepAliveEngine
{
    private CancellationTokenSource? _cts;
    private Task? _loopTask;
    private int _execCount;

    public bool IsRunning => _loopTask is { IsCompleted: false };
    public bool IsZh { get; set; }

    public event Action<string>? OnLog;
    public event Action<int, int, int>? OnTick; // remainingSec, totalSec, execCount
    public event Action? OnStopped;

    public void Start(
        IntPtr hwnd,
        int intervalSec,
        int jitterSec,
        string dispatchMode,
        string actionMode,
        string keyName,
        double xRatio,
        double yRatio,
        int holdMs,
        bool minimizeAfter)
    {
        if (IsRunning)
            return;

        _execCount = 0;
        _cts = new CancellationTokenSource();
        var token = _cts.Token;

        _loopTask = Task.Run(async () =>
        {
            string modeLabel = dispatchMode == "fg_click"
                ? (IsZh ? "純點擊" : "Direct Click")
                : (IsZh ? "瞬切模擬" : "Pulse Focus");

            OnLog?.Invoke(IsZh
                ? $"排程已啟動［{modeLabel}］（HWND: {hwnd}，間隔: {intervalSec}s，浮動: ±{jitterSec}s）"
                : $"Schedule started [{modeLabel}] (HWND: {hwnd}, Interval: {intervalSec}s, Jitter: ±{jitterSec}s)");

            try
            {
                while (!token.IsCancellationRequested)
                {
                    int delta = jitterSec > 0 ? Random.Shared.Next(-jitterSec, jitterSec + 1) : 0;
                    int waitSeconds = Math.Max(1, intervalSec + delta);
                    OnLog?.Invoke(IsZh
                        ? $"等待 {waitSeconds} 秒後觸發..."
                        : $"Waiting {waitSeconds}s until next pulse...");

                    var deadline = DateTime.UtcNow.AddSeconds(waitSeconds);
                    while (!token.IsCancellationRequested)
                    {
                        int rem = Math.Max(0, (int)Math.Round((deadline - DateTime.UtcNow).TotalSeconds));
                        OnTick?.Invoke(rem, waitSeconds, _execCount);
                        if (rem <= 0)
                            break;

                        await Task.Delay(250, token);
                    }

                    if (token.IsCancellationRequested)
                        break;

                    if (!NativeWin32.IsWindow(hwnd))
                    {
                        OnLog?.Invoke(IsZh
                            ? "偵測到目標視窗已關閉，自動停止。"
                            : "Target window closed. Stopping automatically.");
                        break;
                    }

                    try
                    {
                        string detail = DispatchOnce(
                            hwnd, dispatchMode, actionMode, keyName, xRatio, yRatio, holdMs, minimizeAfter, IsZh);
                        _execCount++;
                        OnTick?.Invoke(0, waitSeconds, _execCount);
                        OnLog?.Invoke($"#{_execCount} -> HWND {hwnd}: {detail}");
                    }
                    catch (Exception ex)
                    {
                        OnLog?.Invoke(IsZh ? $"執行錯誤：{ex.Message}" : $"Error: {ex.Message}");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Normal stop
            }
            finally
            {
                OnLog?.Invoke(IsZh ? "防閒置已停止。" : "Anti-AFK stopped.");
                OnStopped?.Invoke();
            }
        }, token);
    }

    public void Stop()
    {
        _cts?.Cancel();
    }

    public void ExecuteTestOnce(
        IntPtr hwnd,
        string dispatchMode,
        string actionMode,
        string keyName,
        double xRatio,
        double yRatio,
        int holdMs,
        bool minimizeAfter)
    {
        if (!NativeWin32.IsWindow(hwnd))
        {
            OnLog?.Invoke(IsZh ? "測試失敗：目標視窗無效。" : "Test failed: Target window is invalid.");
            return;
        }

        Task.Run(() =>
        {
            try
            {
                string detail = DispatchOnce(
                    hwnd, dispatchMode, actionMode, keyName, xRatio, yRatio, holdMs, minimizeAfter, IsZh);
                _execCount++;
                OnTick?.Invoke(0, 0, _execCount);
                OnLog?.Invoke(IsZh
                    ? $"測試成功 -> HWND {hwnd}: {detail}"
                    : $"Test OK -> HWND {hwnd}: {detail}");
            }
            catch (Exception ex)
            {
                OnLog?.Invoke(IsZh ? $"測試失敗：{ex.Message}" : $"Test failed: {ex.Message}");
            }
        });
    }

    private static string DispatchOnce(
        IntPtr hwnd,
        string dispatchMode,
        string actionMode,
        string keyName,
        double xRatio,
        double yRatio,
        int holdMs,
        bool minimizeAfter,
        bool isZh)
    {
        if (dispatchMode == "fg_click")
            return NativeWin32.ExecuteForegroundClickOnly(hwnd, xRatio, yRatio, isZh);

        return NativeWin32.ExecuteBriefForegroundAction(
            hwnd, actionMode, keyName, xRatio, yRatio, holdMs, minimizeAfter, isZh);
    }
}
