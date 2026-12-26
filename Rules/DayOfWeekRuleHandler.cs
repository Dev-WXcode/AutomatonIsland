using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared;
using Microsoft.Extensions.Logging;

namespace ClassIsland.AutomationKit.Rules;

/// <summary>
/// 「判断星期几」规则的判定逻辑。
/// </summary>
public static class DayOfWeekRuleHandler
{
    private static readonly Lazy<ILogger?> Logger = new(() =>
        IAppHost.TryGetService<ILoggerFactory>()?.CreateLogger("AutomationKit.DayOfWeek"));

    /// <summary>
    /// 规则集求值入口。必须无副作用、快速返回——自动化引擎会高频调用。
    /// </summary>
    /// <param name="settings">宿主传入的规则设置对象，可能为 null。</param>
    /// <returns>规则是否成立。</returns>
    public static bool Handle(object? settings)
    {
        if (settings is not DayOfWeekRuleSettings cfg)
        {
            var typeName = settings?.GetType().FullName ?? "null";
            Logger.Value?.LogWarning("判断星期几：设置类型不匹配（收到 {Type}），判否", typeName);
            Diag.Log($"规则被调用，但设置类型不匹配：{typeName}");
            return false;
        }

        // 用精确时间服务，而不是 DateTime.Now：
        // 宿主有 NTP 同步，课表判断基准是精确时间，两者不一致会出现「周六按周五执行」这类问题。
        var now = IAppHost.TryGetService<IExactTimeService>()?.GetCurrentLocalDateTime()
                  ?? DateTime.Now;
        var today = DateOnly.FromDateTime(now);

        if (cfg.IsExceptDate(today))
        {
            Logger.Value?.LogInformation(
                "判断星期几：{Date}({Day}) 命中例外日期，判否", today, now.DayOfWeek);
            return false;
        }

        var selected = cfg.Days ?? [];
        var hit = selected.Contains(now.DayOfWeek);
        var result = cfg.Mode == DayOfWeekMatchMode.Include ? hit : !hit;

        Logger.Value?.LogInformation(
            "判断星期几：{Date}({Day}) 模式={Mode} 勾选=[{Selected}] 结果={Result}",
            today, now.DayOfWeek, cfg.Mode, string.Join(",", selected), result);

        Diag.Log($"规则求值：{today}({now.DayOfWeek}) Mode={cfg.Mode} Days=[{string.Join(",", selected)}] => {result}");
        return result;
    }
}
