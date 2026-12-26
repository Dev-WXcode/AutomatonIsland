using Avalonia;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.AutomationKit.Triggers;

/// <summary>「网址探测」触发器的设置。</summary>
public class HttpProbeSettings
{
    /// <summary>要探测的网址。</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>0=按状态码判定（2xx/3xx 视为可用），1=响应体包含关键字。</summary>
    public int Mode { get; set; }

    /// <summary>关键字（Mode=1 时生效）。</summary>
    public string Keyword { get; set; } = string.Empty;

    /// <summary>请求超时（秒）。</summary>
    public int TimeoutSeconds { get; set; } = 5;

    /// <summary>探测间隔（秒）。</summary>
    public int IntervalSeconds { get; set; } = 30;
}

/// <summary>定期探测网址，可用性发生变化时触发。</summary>
[TriggerInfo(global::ClassIsland.AutomationKit.Plugin.PluginId + ".trigger.httpProbe", "网址探测结果变化", "\ue774")]
public class HttpProbeTrigger : TriggerBase<HttpProbeSettings>
{
    private static readonly HttpClient Client = new();
    private System.Threading.Timer? _timer;
    private bool? _lastAvailable;
    private int _busy;

    public override void Loaded()
    {
        _timer = new System.Threading.Timer(_ => Tick(), null, TimeSpan.Zero, TimeSpan.FromSeconds(1));
        _lastSample = DateTime.MinValue;
        Diag.Log($"网址探测已加载：{Diag.MaskUrl(Settings.Url)}");
    }

    public override void UnLoaded()
    {
        _timer?.Dispose();
        _timer = null;
        Diag.Log("网址探测已卸载");
    }

    private DateTime _lastSample = DateTime.MinValue;

    private void Tick()
    {
        if (string.IsNullOrWhiteSpace(Settings.Url))
        {
            return;
        }

        if ((DateTime.UtcNow - _lastSample).TotalSeconds < Math.Max(5, Settings.IntervalSeconds))
        {
            return;
        }

        if (Interlocked.Exchange(ref _busy, 1) == 1)
        {
            return;
        }

        _lastSample = DateTime.UtcNow;
        _ = ProbeAsync();
    }

    private async Task ProbeAsync()
    {
        try
        {
            var available = await CheckAsync().ConfigureAwait(false);
            if (_lastAvailable is { } prev && prev == available)
            {
                return;
            }

            _lastAvailable = available;
            Diag.Log($"网址探测结果：{(available ? "可用" : "不可用")}");

            if (available)
            {
                Trigger();
            }
            else
            {
                TriggerRevert();
            }
        }
        catch (Exception ex)
        {
            Diag.Log($"网址探测异常：{ex.Message}");
        }
        finally
        {
            Interlocked.Exchange(ref _busy, 0);
        }
    }

    private async Task<bool> CheckAsync()
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(Math.Max(1, Settings.TimeoutSeconds)));
        try
        {
            using var response = await Client.GetAsync(Settings.Url, cts.Token).ConfigureAwait(false);

            if (Settings.Mode == 0)
            {
                return (int)response.StatusCode is >= 200 and < 400;
            }

            var body = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
            return body.Contains(Settings.Keyword, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>「网址探测」设置界面。</summary>
public class HttpProbeSettingsControl : TriggerSettingsControlBase<HttpProbeSettings>
{
    private readonly TextBox _url = UiKit.Box(null, "https://example.com/health");
    private readonly ComboBox _mode = UiKit.Choice(["状态码为 2xx/3xx", "响应体包含关键字"], 0);
    private readonly TextBox _keyword = UiKit.Box(null, "ok");
    private readonly TextBox _timeout = UiKit.Box("5");
    private readonly TextBox _interval = UiKit.Box("30");

    public HttpProbeSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("网址"));
        panel.Children.Add(_url);
        panel.Children.Add(UiKit.Label("判定方式"));
        panel.Children.Add(_mode);
        panel.Children.Add(UiKit.Label("关键字（判定方式为关键字时）"));
        panel.Children.Add(_keyword);
        panel.Children.Add(UiKit.Label("超时（秒）"));
        panel.Children.Add(_timeout);
        panel.Children.Add(UiKit.Label("探测间隔（秒，最小 5）"));
        panel.Children.Add(_interval);
        panel.Children.Add(UiKit.Hint("状态由可用变为不可用时执行恢复，由不可用变为可用时触发。"));
        Content = panel;

        _url.TextChanged += (_, _) => Push();
        _mode.SelectionChanged += (_, _) => Push();
        _keyword.TextChanged += (_, _) => Push();
        _timeout.TextChanged += (_, _) => Push();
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

        _url.Text = Settings.Url;
        _mode.SelectedIndex = Math.Clamp(Settings.Mode, 0, 1);
        _keyword.Text = Settings.Keyword;
        _timeout.Text = Settings.TimeoutSeconds.ToString();
        _interval.Text = Settings.IntervalSeconds.ToString();
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.Url = _url.Text ?? string.Empty;
        Settings.Mode = Math.Clamp(_mode.SelectedIndex, 0, 1);
        Settings.Keyword = _keyword.Text ?? string.Empty;
        Settings.TimeoutSeconds = UiKit.AsInt(_timeout.Text, 5, 1, 120);
        Settings.IntervalSeconds = UiKit.AsInt(_interval.Text, 30, 5, 3600);
    }
}
