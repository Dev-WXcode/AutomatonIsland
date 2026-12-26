using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Controls;

namespace ClassIsland.AutomationKit.Rules;

/// <summary>「指定进程正在运行」规则的设置。</summary>
public class ProcessRunningRuleSettings
{
    /// <summary>进程名，每行一个。</summary>
    public string ProcessNames { get; set; } = string.Empty;

    /// <summary>true=全部在运行才成立，false=任一在运行即成立。</summary>
    public bool RequireAll { get; set; }
}

/// <summary>判断指定进程是否在运行。</summary>
public static class ProcessRunningRuleHandler
{
    internal static bool Handle(object? settings)
    {
        if (settings is not ProcessRunningRuleSettings cfg)
        {
            return false;
        }

        var names = UiKit.Lines(cfg.ProcessNames);
        if (names.Count == 0)
        {
            return false;
        }

        var hit = cfg.RequireAll
            ? names.All(SystemProbe.IsProcessRunning)
            : names.Any(SystemProbe.IsProcessRunning);

        Diag.Log($"进程运行判断：目标数={UiKit.Lines(cfg.ProcessNames).Count} 要求全部={cfg.RequireAll} => {hit}");
        return hit;
    }
}

/// <summary>「指定进程正在运行」设置界面。</summary>
public class ProcessRunningRuleSettingsControl : RuleSettingsControlBase<ProcessRunningRuleSettings>
{
    private readonly TextBox _names = UiKit.Multiline(null, "每行一个进程名");
    private readonly CheckBox _all = UiKit.Check("要求全部在运行", false);

    public ProcessRunningRuleSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("进程名（每行一个）"));
        panel.Children.Add(_names);
        panel.Children.Add(_all);
        Content = panel;

        _names.TextChanged += (_, _) => Push();
        _all.IsCheckedChanged += (_, _) => Push();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Settings))
            {
                Pull();
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Pull();
    }

    private void Pull()
    {
        if (Settings == null)
        {
            return;
        }

        _names.Text = Settings.ProcessNames;
        _all.IsChecked = Settings.RequireAll;
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.ProcessNames = _names.Text ?? string.Empty;
        Settings.RequireAll = _all.IsChecked == true;
    }
}

/// <summary>「电源状态」规则的设置。</summary>
public class PowerStateRuleSettings
{
    /// <summary>0=使用交流电，1=使用电池，2=电量低于阈值。</summary>
    public int Mode { get; set; }

    /// <summary>电量阈值（Mode=2 时生效）。</summary>
    public int ThresholdPercent { get; set; } = 20;
}

/// <summary>判断当前电源状态。</summary>
public static class PowerStateRuleHandler
{
    internal static bool Handle(object? settings)
    {
        if (settings is not PowerStateRuleSettings cfg)
        {
            return false;
        }

        if (!SystemProbe.TryGetPower(out var onAc, out var percent))
        {
            return false;
        }

        var hit = cfg.Mode switch
        {
            0 => onAc,
            1 => !onAc,
            2 => !onAc && percent < cfg.ThresholdPercent,
            _ => false
        };

        Diag.Log($"电源状态判断：交流={onAc} 电量={percent}% 模式={cfg.Mode} => {hit}");
        return hit;
    }
}

/// <summary>「电源状态」设置界面。</summary>
public class PowerStateRuleSettingsControl : RuleSettingsControlBase<PowerStateRuleSettings>
{
    private readonly ComboBox _mode = UiKit.Choice(["使用交流电", "使用电池", "电量低于阈值"], 0);
    private readonly TextBox _threshold = UiKit.Box("20");

    public PowerStateRuleSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("条件"));
        panel.Children.Add(_mode);
        panel.Children.Add(UiKit.Label("电量阈值（%）"));
        panel.Children.Add(_threshold);
        Content = panel;

        _mode.SelectionChanged += (_, _) => Push();
        _threshold.TextChanged += (_, _) => Push();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Settings))
            {
                Pull();
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Pull();
    }

    private void Pull()
    {
        if (Settings == null)
        {
            return;
        }

        _mode.SelectedIndex = Math.Clamp(Settings.Mode, 0, 2);
        _threshold.Text = Settings.ThresholdPercent.ToString();
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.Mode = Math.Clamp(_mode.SelectedIndex, 0, 2);
        Settings.ThresholdPercent = UiKit.AsInt(_threshold.Text, 20, 1, 100);
    }
}

/// <summary>「连接指定 Wi-Fi」规则的设置。</summary>
public class WifiSsidRuleSettings
{
    /// <summary>SSID 关键字，每行一个，命中其一即成立。</summary>
    public string Ssids { get; set; } = string.Empty;
}

/// <summary>判断当前连接的 Wi-Fi 是否匹配指定 SSID。</summary>
public static class WifiSsidRuleHandler
{
    internal static bool Handle(object? settings)
    {
        if (settings is not WifiSsidRuleSettings cfg)
        {
            return false;
        }

        var wanted = UiKit.Lines(cfg.Ssids);
        if (wanted.Count == 0)
        {
            return false;
        }

        var current = CurrentSsid();
        if (string.IsNullOrEmpty(current))
        {
            Diag.Log("Wi-Fi 判断：当前未连接无线网络");
            return false;
        }

        var hit = wanted.Any(w => current.Contains(w, StringComparison.OrdinalIgnoreCase));
        Diag.Log($"Wi-Fi 判断：SSID 匹配={hit}（不记录实际名称）");
        return hit;
    }

    private static string? CurrentSsid()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo("netsh", "wlan show interfaces")
            {
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8
            });

            if (process == null)
            {
                return null;
            }

            var output = process.StandardOutput.ReadToEnd();
            process.WaitForExit(3000);

            foreach (var line in output.Split('\n'))
            {
                var trimmed = line.Trim();
                // 形如 "SSID : MyWiFi"；排除 BSSID
                if (!trimmed.StartsWith("SSID", StringComparison.OrdinalIgnoreCase)
                    || trimmed.StartsWith("BSSID", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var idx = trimmed.IndexOf(':');
                if (idx >= 0 && idx + 1 < trimmed.Length)
                {
                    return trimmed[(idx + 1)..].Trim();
                }
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"读取 Wi-Fi 失败：{ex.Message}");
        }

        return null;
    }
}

/// <summary>「连接指定 Wi-Fi」设置界面。</summary>
public class WifiSsidRuleSettingsControl : RuleSettingsControlBase<WifiSsidRuleSettings>
{
    private readonly TextBox _ssids = UiKit.Multiline(null, "每行一个 SSID 关键字");

    public WifiSsidRuleSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("SSID 关键字（每行一个，命中其一即成立）"));
        panel.Children.Add(_ssids);
        Content = panel;

        _ssids.TextChanged += (_, _) => Push();
        PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(Settings))
            {
                Pull();
            }
        };
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Pull();
    }

    private void Pull()
    {
        if (Settings == null)
        {
            return;
        }

        _ssids.Text = Settings.Ssids;
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.Ssids = _ssids.Text ?? string.Empty;
    }
}
