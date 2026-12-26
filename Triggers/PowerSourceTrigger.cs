using Avalonia;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.AutomationKit.Triggers;

/// <summary>「电源状态切换」触发器的设置。</summary>
public class PowerSourceSettings
{
    /// <summary>0=任意切换，1=仅切换到电池，2=仅切换到交流电。</summary>
    public int Direction { get; set; }

    /// <summary>轮询间隔（秒）。</summary>
    public int IntervalSeconds { get; set; } = 5;
}

/// <summary>监视交流电与电池之间的切换。</summary>
[TriggerInfo(global::ClassIsland.AutomationKit.Plugin.PluginId + ".trigger.powerSource", "电源状态切换", "\ue945")]
public class PowerSourceTrigger : TriggerBase<PowerSourceSettings>
{
    private System.Threading.Timer? _timer;
    private bool? _lastOnAc;
    private DateTime _lastSample = DateTime.MinValue;

    public override void Loaded()
    {
        _lastOnAc = SystemProbe.TryGetPower(out var onAc, out _) ? onAc : null;
        _timer = new System.Threading.Timer(_ => Tick(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        Diag.Log($"电源监视已加载，当前={( _lastOnAc == null ? "未知" : _lastOnAc.Value ? "交流电" : "电池")}");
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

            if (!SystemProbe.TryGetPower(out var onAc, out _))
            {
                return;
            }

            if (_lastOnAc == onAc)
            {
                return;
            }

            _lastOnAc = onAc;
            Diag.Log($"电源状态切换为：{(onAc ? "交流电" : "电池")}");

            if (onAc)
            {
                if (Settings.Direction is 0 or 2)
                {
                    Trigger();
                }
            }
            else if (Settings.Direction is 0 or 1)
            {
                TriggerRevert();
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"电源监视异常：{ex.Message}");
        }
    }
}

/// <summary>「电源状态切换」设置界面。</summary>
public class PowerSourceSettingsControl : TriggerSettingsControlBase<PowerSourceSettings>
{
    private readonly ComboBox _direction = UiKit.Choice(["任意切换", "仅切换到电池", "仅切换到交流电"], 0);
    private readonly TextBox _interval = UiKit.Box("5");

    public PowerSourceSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("触发时机"));
        panel.Children.Add(_direction);
        panel.Children.Add(UiKit.Label("轮询间隔（秒）"));
        panel.Children.Add(_interval);
        panel.Children.Add(UiKit.Hint("笔记本电脑才有意义；台式机读不到电池信息时不会触发。"));
        Content = panel;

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

        _direction.SelectedIndex = Math.Clamp(Settings.Direction, 0, 2);
        _interval.Text = Settings.IntervalSeconds.ToString();
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.Direction = Math.Clamp(_direction.SelectedIndex, 0, 2);
        Settings.IntervalSeconds = UiKit.AsInt(_interval.Text, 5, 2, 600);
    }
}
