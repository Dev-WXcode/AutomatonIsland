using Avalonia;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;
using System.Text.RegularExpressions;

namespace ClassIsland.AutomationKit.Actions;

/// <summary>「发送 HTTP 请求」行动的设置。</summary>
public class HttpRequestActionSettings
{
    /// <summary>请求地址。</summary>
    public string Url { get; set; } = string.Empty;

    /// <summary>0=GET，1=POST，2=PUT。</summary>
    public int Method { get; set; }

    /// <summary>请求体（POST/PUT 时使用）。</summary>
    public string Body { get; set; } = string.Empty;

    /// <summary>请求头，每行 key: value。</summary>
    public string Headers { get; set; } = string.Empty;

    /// <summary>超时（秒）。</summary>
    public int TimeoutSeconds { get; set; } = 5;

    /// <summary>失败重试次数。</summary>
    public int Retry { get; set; } = 1;

    /// <summary>是否在发送前要求域名在白名单内。留空表示不限制。</summary>
    public string AllowedHosts { get; set; } = string.Empty;
}

/// <summary>发送 HTTP 请求，用于与外部系统联动（Webhook、打卡、消息推送等）。</summary>
[ActionInfo(global::ClassIsland.AutomationKit.Plugin.PluginId + ".action.httpRequest", "发送 HTTP 请求", "\ue774", false, "自动化增强包")]
public class HttpRequestAction : ActionBase<HttpRequestActionSettings>
{
    private static readonly HttpClient Client = new() { Timeout = Timeout.InfiniteTimeSpan };

    protected override async Task OnInvoke()
    {
        var url = Expand(Settings.Url)?.Trim();
        if (string.IsNullOrEmpty(url))
        {
            Diag.Log("HTTP 行动：地址为空，跳过");
            return;
        }

        if (!HostAllowed(url))
        {
            Diag.Log($"HTTP 行动：{Diag.MaskUrl(url)} 不在白名单内，已拦截");
            return;
        }

        var attempts = Math.Clamp(Settings.Retry, 0, 5) + 1;
        for (var i = 1; i <= attempts; i++)
        {
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(InterruptCancellationToken);
                timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(Settings.TimeoutSeconds, 1, 120)));

                using var request = BuildRequest(url);
                using var response = await Client.SendAsync(request, timeout.Token).ConfigureAwait(false);

                Diag.Log($"HTTP 行动：{Settings.Method} {Diag.MaskUrl(url)} => {(int)response.StatusCode}");
                if (response.IsSuccessStatusCode)
                {
                    return;
                }
            }
            catch (OperationCanceledException) when (InterruptCancellationToken.IsCancellationRequested)
            {
                Diag.Log("HTTP 行动：已被中断");
                return;
            }
            catch (Exception ex)
            {
                Diag.Log($"HTTP 行动第 {i} 次失败：{ex.Message}");
            }
        }
    }

    private bool HostAllowed(string url)
    {
        var allowed = UiKit.Lines(Settings.AllowedHosts);
        if (allowed.Count == 0)
        {
            return true;
        }

        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
               && allowed.Any(h => uri.Host.Contains(h, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>
    /// 展开 <c>{env:变量名}</c> 占位符。
    /// 目的是让令牌、密钥留在系统环境变量里，不落进 ClassIsland 的配置文件——
    /// 一旦档案被导出分享，配置文件里的明文密钥就会一起被带走。
    /// </summary>
    private static string? Expand(string? text)
    {
        if (string.IsNullOrEmpty(text) || !text.Contains("{env:", StringComparison.Ordinal))
        {
            return text;
        }

        return Regex.Replace(text, @"\{env:([A-Za-z0-9_]+)\}",
            m => Environment.GetEnvironmentVariable(m.Groups[1].Value) ?? string.Empty);
    }

    private HttpRequestMessage BuildRequest(string url)
    {
        var method = Settings.Method switch
        {
            1 => HttpMethod.Post,
            2 => HttpMethod.Put,
            _ => HttpMethod.Get
        };

        var request = new HttpRequestMessage(method, url);

        if (method != HttpMethod.Get && !string.IsNullOrEmpty(Settings.Body))
        {
            request.Content = new StringContent(Expand(Settings.Body) ?? string.Empty, System.Text.Encoding.UTF8, "application/json");
        }

        foreach (var line in UiKit.Lines(Settings.Headers))
        {
            var idx = line.IndexOf(':');
            if (idx <= 0)
            {
                continue;
            }

            request.Headers.TryAddWithoutValidation(line[..idx].Trim(), Expand(line[(idx + 1)..].Trim()));
        }

        return request;
    }
}

/// <summary>「发送 HTTP 请求」设置界面。</summary>
public class HttpRequestActionSettingsControl : ActionSettingsControlBase<HttpRequestActionSettings>
{
    private readonly TextBox _url = UiKit.Box(null, "https://example.com/hook");
    private readonly ComboBox _method = UiKit.Choice(["GET", "POST", "PUT"], 0);
    private readonly TextBox _body = UiKit.Multiline(null, "{\"key\":\"value\"}");
    private readonly TextBox _headers = UiKit.Multiline(null, "Authorization: Bearer xxx", 56);
    private readonly TextBox _timeout = UiKit.Box("5");
    private readonly TextBox _retry = UiKit.Box("1");
    private readonly TextBox _hosts = UiKit.Box(null, "留空不限制，多个用换行分隔");

    public HttpRequestActionSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("请求地址"));
        panel.Children.Add(_url);
        panel.Children.Add(UiKit.Label("方法"));
        panel.Children.Add(_method);
        panel.Children.Add(UiKit.Label("请求体（POST/PUT）"));
        panel.Children.Add(_body);
        panel.Children.Add(UiKit.Label("请求头（每行 key: value）"));
        panel.Children.Add(_headers);
        panel.Children.Add(UiKit.Label("超时（秒）"));
        panel.Children.Add(_timeout);
        panel.Children.Add(UiKit.Label("失败重试次数"));
        panel.Children.Add(_retry);
        panel.Children.Add(UiKit.Label("域名白名单（留空不限制）"));
        panel.Children.Add(_hosts);
        panel.Children.Add(UiKit.Hint("出站请求会阻塞行动组，白名单用于防止配置被误改成任意地址。"));
        Content = panel;

        _url.TextChanged += (_, _) => Push();
        _method.SelectionChanged += (_, _) => Push();
        _body.TextChanged += (_, _) => Push();
        _headers.TextChanged += (_, _) => Push();
        _timeout.TextChanged += (_, _) => Push();
        _retry.TextChanged += (_, _) => Push();
        _hosts.TextChanged += (_, _) => Push();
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
        _method.SelectedIndex = Math.Clamp(Settings.Method, 0, 2);
        _body.Text = Settings.Body;
        _headers.Text = Settings.Headers;
        _timeout.Text = Settings.TimeoutSeconds.ToString();
        _retry.Text = Settings.Retry.ToString();
        _hosts.Text = Settings.AllowedHosts;
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.Url = _url.Text ?? string.Empty;
        Settings.Method = Math.Clamp(_method.SelectedIndex, 0, 2);
        Settings.Body = _body.Text ?? string.Empty;
        Settings.Headers = _headers.Text ?? string.Empty;
        Settings.TimeoutSeconds = UiKit.AsInt(_timeout.Text, 5, 1, 120);
        Settings.Retry = UiKit.AsInt(_retry.Text, 1, 0, 5);
        Settings.AllowedHosts = _hosts.Text ?? string.Empty;
    }
}
