namespace ClassIsland.AutomationKit.Rules;

/// <summary>
/// 星期匹配模式。
/// </summary>
public enum DayOfWeekMatchMode
{
    /// <summary>当天属于勾选的星期之一时判真。</summary>
    Include = 0,

    /// <summary>当天不属于勾选的星期时判真。</summary>
    Exclude = 1
}

/// <summary>
/// 「判断星期几」规则的设置模型。
/// </summary>
/// <remarks>
/// 例外日期刻意用 <c>List&lt;string&gt;</c> 而非 <c>DateOnly</c>：
/// 宿主的设置序列化器在不同版本间可能切换（YamlDotNet / System.Text.Json），
/// 而 <c>DateOnly</c> 在部分序列化器下需要额外转换器。字符串 "yyyy-MM-dd" 是双方都能稳定往返的格式。
/// </remarks>
public class DayOfWeekRuleSettings
{
    /// <summary>匹配模式。</summary>
    public DayOfWeekMatchMode Mode { get; set; } = DayOfWeekMatchMode.Include;

    /// <summary>勾选的星期，默认周一至周五。</summary>
    public List<DayOfWeek> Days { get; set; } =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday
    ];

    /// <summary>例外日期（yyyy-MM-dd）。命中则整体判否，用于调休、临时停课。</summary>
    public List<string> ExceptDates { get; set; } = [];

    /// <summary>判断给定日期是否登记为例外日期。</summary>
    public bool IsExceptDate(DateOnly date)
    {
        foreach (var raw in ExceptDates)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            if (DateOnly.TryParse(raw.Trim(), out var parsed) && parsed == date)
            {
                return true;
            }
        }

        return false;
    }
}
