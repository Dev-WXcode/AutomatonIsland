using System.Net.Http;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.AutomationKit.Components;

/// <summary>「设备状态」组件的设置。</summary>
public class DeviceStatusSettings
{
    /// <summary>要额外监视的进程名，每行一个。</summary>
    public string Processes { get; set; } = string.Empty;

    /// <summary>刷新间隔（秒）。</summary>
    public int IntervalSeconds { get; set; } = 10;
}

/// <summary>在主界面显示网络、电源与指定进程的状态。</summary>
[ComponentInfo("8f1c1a3e-7b21-4d0e-9a62-5c1f0b7d2e10", "设备状态", "显示网络、电源与指定进程的运行状态")]
public class DeviceStatusComponent : ComponentBase<DeviceStatusSettings>
{
    private readonly TextBlock _text = new() { FontSize = 14 };
    private DispatcherTimer? _timer;

    public DeviceStatusComponent()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        panel.Children.Add(_text);
        Content = panel;
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Refresh();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer?.Stop();
        _timer = null;
    }

    private void Refresh()
    {
        var online = SystemProbe.IsNetworkAvailable();
        var power = SystemProbe.TryGetPower(out var onAc, out var percent)
            ? (onAc ? $"交流 {percent}%" : $"电池 {percent}%")
            : "电源未知";

        var parts = new List<string> { online ? "网络正常" : "网络断开", power };

        foreach (var name in UiKit.Lines(Settings?.Processes))
        {
            parts.Add($"{name}{(SystemProbe.IsProcessRunning(name) ? "运行中" : "未运行")}");
        }

        _text.Text = string.Join("  ·  ", parts);
    }
}

/// <summary>「时刻倒计时」组件的设置。</summary>
public class CountdownSettings
{
    /// <summary>目标时刻，格式 HH:mm。已过则顺延到次日。</summary>
    public string TargetTime { get; set; } = "17:00";

    /// <summary>倒计时前缀文字。</summary>
    public string Prefix { get; set; } = "距放学";
}

/// <summary>在主界面显示距离指定时刻的剩余时间。</summary>
[ComponentInfo("2b7d4c58-91af-4f36-b0d2-7a6c5e3f8b21", "时刻倒计时", "显示距离指定时刻还剩多久")]
public class CountdownComponent : ComponentBase<CountdownSettings>
{
    private readonly TextBlock _text = new() { FontSize = 14 };
    private DispatcherTimer? _timer;

    public CountdownComponent()
    {
        Content = new StackPanel { Children = { _text } };
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Refresh();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer?.Stop();
        _timer = null;
    }

    private void Refresh()
    {
        if (!TimeOnly.TryParse(Settings?.TargetTime, out var target))
        {
            _text.Text = "时刻格式错误";
            return;
        }

        var now = DateTime.Now;
        var today = DateOnly.FromDateTime(now);
        var targetDateTime = today.ToDateTime(target);
        if (targetDateTime <= now)
        {
            targetDateTime = targetDateTime.AddDays(1);
        }

        var left = targetDateTime - now;
        _text.Text = $"{Settings?.Prefix}{(int)left.TotalHours:00}:{left.Minutes:00}:{left.Seconds:00}";
    }
}

/// <summary>「外部数据看板」组件的设置。</summary>
public class ExternalBoardSettings
{
    /// <summary>数据地址，应返回纯文本或 JSON。</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>显示前缀。</summary>
    public string Prefix { get; set; } = string.Empty;

    /// <summary>刷新间隔（秒，最小 60）。</summary>
    public int IntervalSeconds { get; set; } = 300;

    /// <summary>JSON 中要取的字段名；留空则直接显示原始响应前 80 字。</summary>
    public string JsonField { get; set; } = string.Empty;
}

/// <summary>在主界面显示远程接口返回的单条数据。</summary>
[ComponentInfo("c4e2a915-3d68-4a07-b9f5-6d18c2a7b043", "外部数据看板", "拉取一个网址并显示其内容")]
public class ExternalBoardComponent : ComponentBase<ExternalBoardSettings>
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly TextBlock _text = new() { FontSize = 14 };
    private DispatcherTimer? _timer;

    public ExternalBoardComponent()
    {
        Content = new StackPanel { Children = { _text } };
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _ = FetchAsync();
        _timer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(Math.Max(60, Settings?.IntervalSeconds ?? 300))
        };
        _timer.Tick += (_, _) => _ = FetchAsync();
        _timer.Start();
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        base.OnDetachedFromVisualTree(e);
        _timer?.Stop();
        _timer = null;
    }

    private async Task FetchAsync()
    {
        var url = Settings?.Url;
        if (string.IsNullOrWhiteSpace(url))
        {
            _text.Text = "未配置数据地址";
            return;
        }

        try
        {
            var body = (await Client.GetStringAsync(url).ConfigureAwait(false)).Trim();

            var field = Settings?.JsonField;
            if (!string.IsNullOrEmpty(field))
            {
                using var doc = System.Text.Json.JsonDocument.Parse(body);
                if (doc.RootElement.TryGetProperty(field, out var value))
                {
                    body = value.ToString();
                }
            }

            if (body.Length > 80)
            {
                body = body[..80] + "…";
            }

            var prefix = Settings?.Prefix ?? string.Empty;
            Dispatcher.UIThread.Post(() => _text.Text = prefix + body);
        }
        catch (Exception ex)
        {
            Diag.Log($"外部看板拉取失败：{ex.Message}");
            Dispatcher.UIThread.Post(() => _text.Text = "数据获取失败");
        }
    }
}
