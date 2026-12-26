using System.Diagnostics;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;

namespace ClassIsland.AutomationKit.Infrastructure;

/// <summary>
/// 系统状态探测。触发器与规则共用，内部带缓存，避免高频轮询拖慢自动化求值。
/// </summary>
internal static class SystemProbe
{
    private static readonly object Gate = new();

    private static HashSet<string>? _processCache;
    private static DateTime _processCacheAt;

    /// <summary>当前运行的进程名集合（不含扩展名，忽略大小写）。缓存 3 秒。</summary>
    internal static HashSet<string> RunningProcesses()
    {
        lock (Gate)
        {
            if (_processCache != null && (DateTime.UtcNow - _processCacheAt).TotalSeconds < 3)
            {
                return _processCache;
            }

            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    set.Add(p.ProcessName);
                }
                catch
                {
                    // 进程可能在枚举期间退出
                }
                finally
                {
                    p.Dispose();
                }
            }

            _processCache = set;
            _processCacheAt = DateTime.UtcNow;
            return set;
        }
    }

    /// <summary>指定进程是否在运行。名称可带或不带 .exe。</summary>
    internal static bool IsProcessRunning(string name)
    {
        var normalized = name.Trim();
        if (normalized.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
        {
            normalized = normalized[..^4];
        }

        return RunningProcesses().Contains(normalized);
    }

    /// <summary>是否存在可用的网络连接。</summary>
    internal static bool IsNetworkAvailable()
    {
        try
        {
            return NetworkInterface.GetIsNetworkAvailable();
        }
        catch
        {
            return false;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PowerStatus
    {
        internal byte ACLineStatus;
        internal byte BatteryFlag;
        internal byte BatteryLifePercent;
        internal byte SystemStatusFlag;
        internal int BatteryLifeTime;
        internal int BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out PowerStatus status);

    /// <summary>读取电源状态。返回 false 表示当前系统无法提供（如台式机无电池信息）。</summary>
    internal static bool TryGetPower(out bool onAc, out int percent)
    {
        onAc = true;
        percent = 100;

        try
        {
            if (!GetSystemPowerStatus(out var status) || status.ACLineStatus == 255)
            {
                return false;
            }

            onAc = status.ACLineStatus == 1;
            percent = status.BatteryLifePercent == 255 ? 100 : status.BatteryLifePercent;
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>当前可移除驱动器（U 盘、移动硬盘）的卷标集合。</summary>
    internal static HashSet<string> RemovableDrives()
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                try
                {
                    if (drive.DriveType != DriveType.Removable || !drive.IsReady)
                    {
                        continue;
                    }

                    set.Add(string.IsNullOrWhiteSpace(drive.VolumeLabel)
                        ? drive.Name.TrimEnd('\\')
                        : drive.VolumeLabel);
                }
                catch
                {
                    // 介质可能已拔出
                }
            }
        }
        catch
        {
            // 枚举失败按「无可移除设备」处理
        }

        return set;
    }
}
