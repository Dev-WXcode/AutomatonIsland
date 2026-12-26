using ClassIsland.AutomationKit.Actions;
using ClassIsland.AutomationKit.Components;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.AutomationKit.Rules;
using ClassIsland.AutomationKit.Triggers;
using ClassIsland.Core;
using ClassIsland.Core.Abstractions;
using ClassIsland.Core.Abstractions.Services;
using ClassIsland.Core.Attributes;
using ClassIsland.Core.Enums;
using ClassIsland.Core.Extensions.Registry;
using ClassIsland.Core.Models.Ruleset;
using ClassIsland.Shared;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace ClassIsland.AutomationKit;

/// <summary>
/// 插件入口。所有扩展点都在 <see cref="Initialize"/> 中注册。
/// </summary>
[PluginEntrance]
public class Plugin : PluginBase
{
    /// <summary>插件 id，与 manifest.yml 保持一致。</summary>
    public const string PluginId = "dev-wxcode.automationkit";

    private const string RuleDayOfWeek = PluginId + ".rule.dayOfWeek";
    private const string RuleTimeWindow = PluginId + ".rule.timeWindow";
    private const string RuleDateRange = PluginId + ".rule.dateRange";
    private const string RuleProcessRunning = PluginId + ".rule.processRunning";
    private const string RulePowerState = PluginId + ".rule.powerState";
    private const string RuleWifiSsid = PluginId + ".rule.wifiSsid";

    public override void Initialize(HostBuilderContext context, IServiceCollection services)
    {
        Diag.Log("Initialize 开始");

        RegisterTriggers(services);
        RegisterRules(services);
        RegisterActions(services);
        RegisterComponents(services);

        DateChangeWatcher.Install();
        Diag.Log("全部扩展点注册完成");

#if DEBUG
        InstallSelfCheck();
#endif
    }

    private static void RegisterTriggers(IServiceCollection services)
    {
        services.AddTrigger<ProcessWatchTrigger, ProcessWatchSettingsControl>();
        services.AddTrigger<HttpProbeTrigger, HttpProbeSettingsControl>();
        services.AddTrigger<DeviceChangedTrigger, DeviceChangedSettingsControl>();
        services.AddTrigger<PowerSourceTrigger, PowerSourceSettingsControl>();
    }

    private static void RegisterRules(IServiceCollection services)
    {
        // 第三个字符串参数是图标字形，不是描述（RuleRegistryInfo 没有 Description 字段）
        services.AddRule<DayOfWeekRuleSettings, DayOfWeekRuleSettingsControl>(
            RuleDayOfWeek, "判断星期几", "\ue787", DayOfWeekRuleHandler.Handle);

        services.AddRule<TimeWindowRuleSettings, TimeWindowRuleSettingsControl>(
            RuleTimeWindow, "当前时间在时段内", "\ue823", TimeWindowRuleHandler.Handle);

        services.AddRule<DateRangeRuleSettings, DateRangeRuleSettingsControl>(
            RuleDateRange, "日期区间内", "\ue9d2", DateRangeRuleHandler.Handle);

        services.AddRule<ProcessRunningRuleSettings, ProcessRunningRuleSettingsControl>(
            RuleProcessRunning, "指定进程正在运行", "\ue9f3", ProcessRunningRuleHandler.Handle);

        services.AddRule<PowerStateRuleSettings, PowerStateRuleSettingsControl>(
            RulePowerState, "电源状态是", "\ue83f", PowerStateRuleHandler.Handle);

        services.AddRule<WifiSsidRuleSettings, WifiSsidRuleSettingsControl>(
            RuleWifiSsid, "连接指定 Wi-Fi", "\ue701", WifiSsidRuleHandler.Handle);
    }

    private static void RegisterActions(IServiceCollection services)
    {
        services.AddAction<HttpRequestAction, HttpRequestActionSettingsControl>();
        services.AddAction<WriteLogAction, WriteLogActionSettingsControl>();
        services.AddAction<SetFlagAction, SetFlagActionSettingsControl>();
        services.AddAction<LockScreenAction, LockScreenActionSettingsControl>();
    }

    private static void RegisterComponents(IServiceCollection services)
    {
        services.AddComponent<DeviceStatusComponent>();
        services.AddComponent<CountdownComponent>();
        services.AddComponent<ExternalBoardComponent>();
    }

#if DEBUG
    /// <summary>
    /// 启动自检：构造只含本插件规则的规则集，直接调用 <c>IsRulesetSatisfied</c>，
    /// 用于确认「规则已注册 + handler 被调用 + 判定正确」这条链路，不依赖用户操作触发器。
    /// </summary>
    private static void InstallSelfCheck()
    {
        AppBase.Current.AppStarted += (_, _) =>
        {
            try
            {
                var rulesetService = IAppHost.TryGetService<IRulesetService>();
                var keys = IRulesetService.Rules?.Keys;
                Diag.Log($"启动自检：IRulesetService={(rulesetService == null ? "null" : "ok")}，" +
                         $"已注册规则数={keys?.Count}，包含本插件规则={keys?.Contains(RuleDayOfWeek)}");

                if (rulesetService == null)
                {
                    return;
                }

                var allDays = new List<DayOfWeek>
                {
                    DayOfWeek.Sunday, DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday,
                    DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday
                };

                Diag.Log($"自检-星期全选应为 true：{rulesetService.IsRulesetSatisfied(BuildProbe(allDays))}");
                Diag.Log("自检-仅工作日应为 false：" + rulesetService.IsRulesetSatisfied(BuildProbe(
                [
                    DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday
                ])));

                Diag.Log("自检-时段 00:00-23:59 应为 true：" + rulesetService.IsRulesetSatisfied(
                    BuildProbe<TimeWindowRuleSettings>(RuleTimeWindow,
                        new TimeWindowRuleSettings { Start = "00:00", End = "23:59" })));

                Diag.Log("自检结束");
            }
            catch (Exception ex)
            {
                Diag.Log($"启动自检异常：{ex}");
            }
        };
    }

    private static Ruleset BuildProbe(List<DayOfWeek> days)
        => BuildProbe<DayOfWeekRuleSettings>(RuleDayOfWeek,
            new DayOfWeekRuleSettings { Mode = DayOfWeekMatchMode.Include, Days = days });

    private static Ruleset BuildProbe<T>(string ruleId, T settings)
    {
        var group = new RuleGroup { IsEnabled = true, Mode = RulesetLogicalMode.And };
        group.Rules.Add(new Rule { Id = ruleId, Settings = settings });

        var ruleset = new Ruleset { Mode = RulesetLogicalMode.And };
        ruleset.Groups.Add(group);
        return ruleset;
    }
#endif
}
