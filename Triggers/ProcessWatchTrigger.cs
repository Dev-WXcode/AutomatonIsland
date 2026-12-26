using Avalonia;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.AutomationKit.Triggers;

/// <summary>「进程启动/退出」触发器的设置。</summary>
public class ProcessWatchSettings
{
    /// <summary>要监视的进程名，每行一个（可带 .exe）。</summary>
    public string ProcessNames { get; set; } = string.Empty;

    /// <summary>0=启动与退出都触发，1=仅启动，2=仅退出。</summary>
    public int Direction { get; set; }

    /// <summary>轮询间隔（秒）。</summary>
    public int PollSeconds { get; set; } = 3;
}

/// <summary>监视指定进程的出现与消失。</summary>
[TriggerInfo(global::ClassIsland.AutomationKit.Plugin.PluginId + ".trigger.processWatch", "进程启动/退出", "\ue9d9")]
public class ProcessWatchTrigger : TriggerBase<ProcessWatchSettings>
{
    private System.Threading.Timer? _timer;
    private bool _lastPresent;

    public override void Loaded()
    {
        _lastPresent = Present();
        _lastSample = DateTime.UtcNow;
        _timer = new System.Threading.Timer(_ => Tick(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Diag.Log($"进程监视已加载：目标数={UiKit.Lines(Settings.ProcessNames).Count} 方向={Settings.Direction}");
    }

    public override void UnLoaded()
    {
        _timer?.Dispose();
        _timer = null;
        Diag.Log("进程监视已卸载");
    }

    private void Tick()
    {
        try
        {
            // 计时器每秒唤醒一次，按设置的间隔决定是否真正采样，避免频繁枚举进程
            if ((DateTime.UtcNow - _lastSample).TotalSeconds < Math.Max(1, Settings.PollSeconds))
            {
                return;
            }

            _lastSample = DateTime.UtcNow;

            var present = Present();
            if (present == _lastPresent)
            {
                return;
            }

            _lastPresent = present;

            if (present)
            {
                if (Settings.Direction != 2)
                {
                    Trigger();
                }
            }
            else if (Settings.Direction != 1)
            {
                TriggerRevert();
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"进程监视异常：{ex.Message}");
        }
    }

    private DateTime _lastSample;

    private bool Present()
    {
        foreach (var name in UiKit.Lines(Settings.ProcessNames))
        {
            if (SystemProbe.IsProcessRunning(name))
            {
                return true;
            }
        }

        return false;
    }
}

/// <summary>「进程启动/退出」设置界面。</summary>
public class ProcessWatchSettingsControl : TriggerSettingsControlBase<ProcessWatchSettings>
{
    private readonly TextBox _names = UiKit.Multiline(null, "每行一个进程名，例如 explorer.exe");
    private readonly ComboBox _direction = UiKit.Choice(["启动与退出", "仅启动", "仅退出"], 0);
    private readonly TextBox _poll = UiKit.Box("3", "3");

    public ProcessWatchSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("进程名（每行一个）"));
        panel.Children.Add(_names);
        panel.Children.Add(UiKit.Label("触发时机"));
        panel.Children.Add(_direction);
        panel.Children.Add(UiKit.Label("采样间隔（秒）"));
        panel.Children.Add(_poll);
        Content = panel;

        _names.TextChanged += (_, _) => Push();
        _direction.SelectionChanged += (_, _) => Push();
        _poll.TextChanged += (_, _) => Push();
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
        _direction.SelectedIndex = Math.Clamp(Settings.Direction, 0, 2);
        _poll.Text = Settings.PollSeconds.ToString();
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.ProcessNames = _names.Text ?? string.Empty;
        Settings.Direction = Math.Clamp(_direction.SelectedIndex, 0, 2);
        Settings.PollSeconds = UiKit.AsInt(_poll.Text, 3, 1, 600);
    }
}
