using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Avalonia.Controls;
using ClassIsland.AutomationKit.Infrastructure;
using ClassIsland.Core.Abstractions.Automation;
using ClassIsland.Core.Abstractions.Controls;
using ClassIsland.Core.Attributes;

namespace ClassIsland.AutomationKit.Actions;

/// <summary>自动化增强包的数据目录。</summary>
internal static class DataPaths
{
    internal static string BaseDir { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "ClassIsland",
        "AutomationKit");

    internal static string LogDir => Path.Combine(BaseDir, "logs");

    internal static string Resolve(string path)
    {
        return Path.IsPathRooted(path) ? path : Path.Combine(BaseDir, path);
    }
}

/// <summary>「写入日志文件」行动的设置。</summary>
public class WriteLogActionSettings
{
    /// <summary>文件路径。相对路径基于 %LOCALAPPDATA%\ClassIsland\AutomationKit。</summary>
    public string FilePath { get; set; } = @"logs\automation.log";

    /// <summary>写入内容，支持占位符 {time} {date}。</summary>
    public string Text { get; set; } = "{time} 执行了一次自动化";
}

/// <summary>把一行文本追加到日志文件。</summary>
[ActionInfo(global::ClassIsland.AutomationKit.Plugin.PluginId + ".action.writeLog", "写入日志文件", "\ue8a5", false, "自动化增强包")]
public class WriteLogAction : ActionBase<WriteLogActionSettings>
{
    protected override Task OnInvoke()
    {
        try
        {
            var path = DataPaths.Resolve(Settings.FilePath);
            var dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var now = DateTime.Now;
            var line = (Settings.Text ?? string.Empty)
                .Replace("{time}", now.ToString("yyyy-MM-dd HH:mm:ss"))
                .Replace("{date}", now.ToString("yyyy-MM-dd"));

            File.AppendAllText(path, line + Environment.NewLine);
            Diag.Log($"写日志：{Diag.MaskPath(path)}");
        }
        catch (Exception ex)
        {
            Diag.Log($"写日志失败：{ex.Message}");
        }

        return Task.CompletedTask;
    }
}

/// <summary>「写入日志文件」设置界面。</summary>
public class WriteLogActionSettingsControl : ActionSettingsControlBase<WriteLogActionSettings>
{
    private readonly TextBox _path = UiKit.Box(@"logs\automation.log");
    private readonly TextBox _text = UiKit.Multiline(null, "{time} 内容");

    public WriteLogActionSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("文件路径"));
        panel.Children.Add(_path);
        panel.Children.Add(UiKit.Label("内容（支持 {time} {date}）"));
        panel.Children.Add(_text);
        Content = panel;

        _path.TextChanged += (_, _) => Push();
        _text.TextChanged += (_, _) => Push();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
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

        _path.Text = Settings.FilePath;
        _text.Text = Settings.Text;
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.FilePath = _path.Text ?? @"logs\automation.log";
        Settings.Text = _text.Text ?? string.Empty;
    }
}

/// <summary>「设置标志」行动的设置。</summary>
public class SetFlagActionSettings
{
    /// <summary>标志名。</summary>
    public string Key { get; set; } = "flag1";

    /// <summary>标志值。</summary>
    public string Value { get; set; } = "true";

    /// <summary>0=设置，1=清除。</summary>
    public int Mode { get; set; }
}

/// <summary>在插件内维护一组跨工作流共享的标志。</summary>
[ActionInfo(global::ClassIsland.AutomationKit.Plugin.PluginId + ".action.setFlag", "设置标志", "\ue7c1", true, "自动化增强包")]
public class SetFlagAction : ActionBase<SetFlagActionSettings>
{
    private static readonly ConcurrentDictionary<string, string> Flags = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, string?> Previous = new(StringComparer.OrdinalIgnoreCase);

    internal static string? Read(string key) => Flags.TryGetValue(key, out var v) ? v : null;

    protected override Task OnInvoke()
    {
        var key = Settings.Key?.Trim();
        if (string.IsNullOrEmpty(key))
        {
            return Task.CompletedTask;
        }

        Previous[key] = Flags.TryGetValue(key, out var old) ? old : null;

        if (Settings.Mode == 1)
        {
            Flags.TryRemove(key, out _);
        }
        else
        {
            Flags[key] = Settings.Value ?? string.Empty;
        }

        Diag.Log($"标志 {key} => {(Settings.Mode == 1 ? "<清除>" : Settings.Value)}");
        return Task.CompletedTask;
    }

    protected override Task OnRevert()
    {
        var key = Settings.Key?.Trim();
        if (!string.IsNullOrEmpty(key) && Previous.TryGetValue(key, out var old))
        {
            if (old == null)
            {
                Flags.TryRemove(key, out _);
            }
            else
            {
                Flags[key] = old;
            }

            Diag.Log($"标志 {key} 已恢复为 {old ?? "<空>"}");
        }

        return Task.CompletedTask;
    }
}

/// <summary>「设置标志」设置界面。</summary>
public class SetFlagActionSettingsControl : ActionSettingsControlBase<SetFlagActionSettings>
{
    private readonly TextBox _key = UiKit.Box("flag1");
    private readonly TextBox _value = UiKit.Box("true");
    private readonly ComboBox _mode = UiKit.Choice(["设置", "清除"], 0);

    public SetFlagActionSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Label("标志名"));
        panel.Children.Add(_key);
        panel.Children.Add(UiKit.Label("标志值"));
        panel.Children.Add(_value);
        panel.Children.Add(UiKit.Label("操作"));
        panel.Children.Add(_mode);
        Content = panel;

        _key.TextChanged += (_, _) => Push();
        _value.TextChanged += (_, _) => Push();
        _mode.SelectionChanged += (_, _) => Push();
    }

    protected override void OnAttachedToVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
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

        _key.Text = Settings.Key;
        _value.Text = Settings.Value;
        _mode.SelectedIndex = Math.Clamp(Settings.Mode, 0, 1);
    }

    private void Push()
    {
        if (Settings == null)
        {
            return;
        }

        Settings.Key = _key.Text ?? "flag1";
        Settings.Value = _value.Text ?? string.Empty;
        Settings.Mode = Math.Clamp(_mode.SelectedIndex, 0, 1);
    }
}

/// <summary>「锁定屏幕」行动。</summary>
[ActionInfo(global::ClassIsland.AutomationKit.Plugin.PluginId + ".action.lockScreen", "锁定屏幕", "\ue72e", false, "自动化增强包")]
public class LockScreenAction : ActionBase<LockScreenSettings>
{
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool LockWorkStation();

    protected override Task OnInvoke()
    {
        var ok = LockWorkStation();
        Diag.Log($"锁屏：{(ok ? "已锁定" : "调用失败")}");
        return Task.CompletedTask;
    }
}

/// <summary>「锁定屏幕」的设置（无参数）。</summary>
public class LockScreenSettings
{
}

/// <summary>「锁定屏幕」设置界面（无参数）。</summary>
public class LockScreenActionSettingsControl : ActionSettingsControlBase<LockScreenSettings>
{
    public LockScreenActionSettingsControl()
    {
        var panel = UiKit.Panel();
        panel.Children.Add(UiKit.Hint("此行动没有可配置项，执行时直接锁定当前用户会话。"));
        Content = panel;
    }
}
