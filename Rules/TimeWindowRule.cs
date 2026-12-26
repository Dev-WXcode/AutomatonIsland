using Avalonia;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared;

namespace ClassIsland.AutomationKit.Rules;

/// <summary>「当前时间在指定时段内」规则的设置。</summary>
public class TimeWindowRuleSettings
{
    /// <summary>起始时间，格式 HH:mm。</summary>
    public string Start { get; set; } = "08:00";

    /// <summary>结束时间，格式 HH:mm。小于起始时间表示跨零点。</summary>
    public string End { get; set; } = "17:00";
}

/// <summary>判断当前时间是否落在指定时段内，支持跨零点。</summary>
public static class TimeWindowRuleHandler
{
    internal static bool Handle(object? settings)
    {
        if (settings is not TimeWindowRuleSettings cfg)
        {
            return false;
        }

        if (!TimeOnly.TryParse(cfg.Start, out var start) || !TimeOnly.TryParse(cfg.End, out var end))
        {
            return false;
        }

        var now = IAppHost.TryGetService<IExactTimeService>()?.GetCurrentLocalDateTime() ?? DateTime.Now;
        var current = TimeOnly.FromDateTime(now);

        var hit = start <= end
            ? current >= start && current < end
            : current >= start || current < end;

        Diag.Log($"时段判断：{current:HH:mm} 在 [{start:HH:mm},{end:HH:mm}) => {hit}");
        return hit;
    }
}

/// <summary>「当前时间在指定时段内」设置界面。</summary>
public class TimeWindowRuleSettingsControl : RuleSettingsControlBase<TimeWindowRuleSettings>
{
    private readonly TextBox _start = UiKit.Box("08:00", "08:00");
    private readonly TextBox _end = UiKit.Box("17:00", "17:00");

    public TimeWindowRuleSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("起始时间（HH:mm）"));
        panel.Children.Add(_start);
        panel.Children.Add(UiKit.Label("结束时间（HH:mm）"));
        panel.Children.Add(_end);
        panel.Children.Add(UiKit.Hint("结束时间早于起始时间表示跨零点，例如 22:00 — 06:00。"));
        Content = panel;

        _start.TextChanged += (_, _) => Push();
        _end.TextChanged += (_, _) => Push();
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

        _start.Text = Settings.Start;
        _end.Text = Settings.End;
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.Start = _start.Text ?? "08:00";
        Settings.End = _end.Text ?? "17:00";
    }
}
