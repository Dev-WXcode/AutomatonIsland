using System.Diagnostics;

namespace ClassIsland.AutomationKit.Infrastructure;

/// <summary>
/// 诊断日志。
/// </summary>
/// <remarks>
/// 刻意直接写文件，不走宿主的 <c>ILogger</c>：
/// 排查「规则到底有没有被求值」时，如果日志通道本身失效（取不到 ILoggerFactory），
/// 就会得出「没有日志 = 没有被调用」的错误结论。写文件是唯一能证明调用发生的手段。
/// 文件位置：%TEMP%\automationkit-diag.log
/// </remarks>
internal static class Diag
{
    private static readonly object Gate = new();

    internal static string FilePath { get; } =
        Path.Combine(Path.GetTempPath(), "automationkit-diag.log");

    [Conditional("DEBUG")]
    internal static void Log(string message)
    {
        try
        {
            lock (Gate)
            {
                File.AppendAllText(FilePath, $"{DateTime.Now:HH:mm:ss.fff} {message}{Environment.NewLine}");
            }
        }
        catch
        {
            // 诊断日志不能影响主流程
        }
    }

    /// <summary>
    /// 把网址脱敏为 <c>scheme://host/path</c>：
    /// 丢弃查询串与片段，因为令牌、签名常常就藏在 <c>?token=</c> 里。
    /// </summary>
    internal static string MaskUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return "<无效地址>";
        }

        return $"{uri.Scheme}://{uri.Host}{uri.AbsolutePath}";
    }

    /// <summary>只保留文件名，隐藏本地目录结构（用户名往往出现在路径里）。</summary>
    internal static string MaskPath(string? path)
    {
        return string.IsNullOrWhiteSpace(path) ? "<空路径>" : Path.GetFileName(path);
    }
}
