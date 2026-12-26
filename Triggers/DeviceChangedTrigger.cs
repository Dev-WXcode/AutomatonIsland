using Avalonia;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.AutomationKit.Triggers;

/// <summary>「USB 设备插拔」触发器的设置。</summary>
public class DeviceChangedSettings
{
    /// <summary>要监视的设备卷标，每行一个；留空表示任意可移除设备。</summary>
    public string Labels { get; set; } = string.Empty;

    /// <summary>0=接入与移除都触发，1=仅接入，2=仅移除。</summary>
    public int Direction { get; set; }

    /// <summary>轮询间隔（秒）。</summary>
    public int IntervalSeconds { get; set; } = 5;
}

/// <summary>监视可移除设备（U 盘、移动硬盘）的接入与移除。</summary>
/// <remarks>
/// 用轮询实现而非 WndProc 监听 WM_DEVICECHANGE：轮询无需窗口句柄，跨宿主版本更稳，
/// 代价是最长一个轮询周期的延迟。默认 5 秒对教学场景足够。
/// </remarks>
[TriggerInfo(global::ClassIsland.AutomationKit.Plugin.PluginId + ".trigger.deviceChanged", "USB 设备插拔", "\ue8c8")]
public class DeviceChangedTrigger : TriggerBase<DeviceChangedSettings>
{
    private System.Threading.Timer? _timer;
    private HashSet<string> _last = [];
    private DateTime _lastSample = DateTime.MinValue;

    public override void Loaded()
    {
        _last = Matched();
        _timer = new System.Threading.Timer(_ => Tick(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Diag.Log($"设备监视已加载：已检测到 {_last.Count} 个匹配设备");
    }

    public override void UnLoaded()
    {
        _timer?.Dispose();
        _timer = null;
    }

    private void Tick()
    {
        try
        {
            if ((DateTime.UtcNow - _lastSample).TotalSeconds < Math.Max(2, Settings.IntervalSeconds))
            {
                return;
            }

            _lastSample = DateTime.UtcNow;
            var now = Matched();

            var added = now.Except(_last).ToList();
            var removed = _last.Except(now).ToList();
            if (added.Count == 0 && removed.Count == 0)
            {
                return;
            }

            _last = now;

            if (added.Count > 0)
            {
                Diag.Log($"设备接入：{added.Count} 个");
                if (Settings.Direction != 2)
                {
                    Trigger();
                }
            }
            else if (Settings.Direction != 1)
            {
                Diag.Log($"设备移除：{removed.Count} 个");
                TriggerRevert();
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"设备监视异常：{ex.Message}");
        }
    }

    private HashSet<string> Matched()
    {
        var drives = SystemProbe.RemovableDrives();
        var wanted = UiKit.Lines(Settings.Labels);
        if (wanted.Count == 0)
        {
            return drives;
        }

        return drives
            .Where(d => wanted.Any(w => d.Contains(w, StringComparison.OrdinalIgnoreCase)))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }
}

/// <summary>「USB 设备插拔」设置界面。</summary>
public class DeviceChangedSettingsControl : TriggerSettingsControlBase<DeviceChangedSettings>
{
    private readonly TextBox _labels = UiKit.Multiline(null, "卷标关键字，每行一个；留空表示任意设备");
    private readonly ComboBox _direction = UiKit.Choice(["接入与移除", "仅接入", "仅移除"], 0);
    private readonly TextBox _interval = UiKit.Box("5");

    public DeviceChangedSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("设备卷标（每行一个，留空为任意）"));
        panel.Children.Add(_labels);
        panel.Children.Add(UiKit.Label("触发时机"));
        panel.Children.Add(_direction);
        panel.Children.Add(UiKit.Label("轮询间隔（秒）"));
        panel.Children.Add(_interval);
        Content = panel;

        _labels.TextChanged += (_, _) => Push();
        _direction.SelectionChanged += (_, _) => Push();
        _interval.TextChanged += (_, _) => Push();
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

        _labels.Text = Settings.Labels;
        _direction.SelectedIndex = Math.Clamp(Settings.Direction, 0, 2);
        _interval.Text = Settings.IntervalSeconds.ToString();
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.Labels = _labels.Text ?? string.Empty;
        Settings.Direction = Math.Clamp(_direction.SelectedIndex, 0, 2);
        Settings.IntervalSeconds = UiKit.AsInt(_interval.Text, 5, 2, 600);
    }
}
