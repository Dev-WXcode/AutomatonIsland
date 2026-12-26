using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Shared;

namespace ClassIsland.AutomationKit.Infrastructure;

/// <summary>
/// 跨日刷新器。
/// </summary>
/// <remarks>
/// 规则 handler 是被动求值，只在规则集更新时被调用。「判断星期几」恰好在 00:00 翻转，
/// 若无人通知，昨天的判定结果会被一直沿用（例如「周六自动关机」在周日仍然生效）。
/// 这里复用宿主主计时器的心跳，检测到日期变化后主动通知规则集重新判定，
/// 同时天然覆盖了「休眠唤醒后日期跳变」「手动改系统时间」两种情况。
/// </remarks>
public static class DateChangeWatcher
{
    private static readonly object Gate = new();
    private static DateOnly _lastDate;
    private static bool _installed;

    /// <summary>挂接跨日检测。重复调用安全。</summary>
    public static void Install()
    {
        lock (Gate)
        {
            if (_installed)
            {
                return;
            }

            _installed = true;
        }

        // 宿主应用对象在插件初始化阶段已可用；AppStarted 之后服务容器才完整，故在此订阅。
        ClassIsland.Core.AppBase.Current.AppStarted += (_, _) =>
        {
            _lastDate = Today();

            var lessons = IAppHost.TryGetService<ILessonsService>();
            if (lessons == null)
            {
                return;
            }

            lessons.PostMainTimerTicked += (_, _) => CheckDateChanged();
        };
    }

    private static DateOnly Today()
    {
        var time = IAppHost.TryGetService<IExactTimeService>();
        return DateOnly.FromDateTime(time?.GetCurrentLocalDateTime() ?? DateTime.Now);
    }

    private static void CheckDateChanged()
    {
        var today = Today();
        if (today == _lastDate)
        {
            return;
        }

        _lastDate = today;
        IAppHost.TryGetService<IRulesetService>()?.NotifyStatusChanged();
    }
}
