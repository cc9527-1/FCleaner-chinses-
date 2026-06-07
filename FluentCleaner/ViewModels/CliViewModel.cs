using CommunityToolkit.Mvvm.ComponentModel;
using FluentCleaner.Models;
using FluentCleaner.Services;
using Microsoft.UI.Xaml;
using System.Collections.ObjectModel;

namespace FluentCleaner.ViewModels;

//Terminal backend; pure command dispatcher
// All my domain logic lives in the two Cli*Module classes below.
public partial class CliViewModel : ObservableObject
{
    private readonly CliCleanerModule _cleaner = new();   // winapp2 clean/analyze/list/categories
    private readonly CliDebloatModule _appx    = new();   // appx debloater module

    // Hidden/experimental terminal commands. Keeping them centralized makes it obvious
    // which commands are not regular UI features.
    private static readonly IReadOnlyDictionary<string, string[]> HiddenCommandSuggestions =
        new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
        {
            ["backdrop"] = ["mica", "acrylic"]
        };

    [ObservableProperty] public partial bool IsBusy { get; set; }

    public bool IsNotBusy => !IsBusy;

    partial void OnIsBusyChanged(bool value) =>
        OnPropertyChanged(nameof(IsNotBusy));

    // everything the terminal has printed so far
    public ObservableCollection<string> Output { get; } = [];

    // --- startup ----------------------------------------------------------------

    public async Task InitAsync()
    {
        IsBusy = true;

        var (dbs, entries) = await _cleaner.InitAsync();
        await _appx.InitAsync();   // pre-load Winappx.ini so appx autocomplete works immediately

        Output.Add("FluentCleaner 终端已就绪。");
        Output.Add($"数据库: {dbs} 个活跃 - {entries} 条检测到的条目");
        Output.Add(string.Join(", ", new[] { HeaderSpec.WindowsVersion, HeaderSpec.CpuName, HeaderSpec.RamLabel }.Where(s => !string.IsNullOrEmpty(s))));
        Output.Add("输入 'help' 查看命令。");
        IsBusy = false;
    }

    // --- autocomplete -----------------------------------------------------------

    // Autocomplete for the terminal input box.
    // Splits input into verb + query, picks the right source per verb, returns up to 10
    // full command strings ready to paste back into the input, e.g. "clean Firefox Cache".
    public List<string> GetSuggestions(string input)
    {
        var parts = input.TrimStart().Split(' ', 2);
        var query = parts.Length == 2 ? parts[1] : parts[0];
        if (string.IsNullOrWhiteSpace(query)) return [];

        var prefix = parts.Length == 2 ? parts[0] + " " : "";
        var verb   = parts.Length == 2 ? parts[0].ToLowerInvariant() : "";

        IEnumerable<string> source;

        if (TryGetHiddenCommandSuggestions(verb, query, out var hidden))
            // Hidden/experimental commands (backdrop …);centralized in HiddenCommandSuggestions
            source = hidden;

        else if (verb == "appx")
        {
            // "appx <sub>" ; delegates to CliDebloatModule (Winappx.ini entries)
            prefix = "appx ";
            source = _appx.GetSuggestions(query);
        }
        else if ((verb is "clean" or "analyze" or "scan") &&
                 query.StartsWith("category ", StringComparison.OrdinalIgnoreCase))
        {
            // "clean/analyze/scan category <name>";suggests category names via CliCleanerModule
            var catQuery = query["category ".Length..];
            prefix = $"{verb} category ";
            source = _cleaner.GetCategorySuggestions(catQuery);
        }
        else
            // Default;suggest winapp2 entry names for clean/analyze/scan/list
            source = _cleaner.GetEntrySuggestions(query);

        return source.Take(10)              // lets cap at 10 suggestions
                     .Select(n => prefix + n)   // prepend verb so the full command is ready to execute, e.g. "clean Firefox Cache"
                     .ToList();
    }

    // Returns suggestions for experimental commands such as "backdrop".
    // Normal cleaner entries are handled by GetSuggestions itself.
    private static bool TryGetHiddenCommandSuggestions(string verb, string query, out IEnumerable<string> suggestions)
    {
        if (HiddenCommandSuggestions.TryGetValue(verb, out var values))
        {
            suggestions = values.Where(n => n.Contains(query, StringComparison.OrdinalIgnoreCase));
            return true;
        }

        suggestions = [];
        return false;
    }

    // --- command dispatch -------------------------------------------------------

    public async Task ExecuteAsync(string input)
    {
        input = input.Trim();
        if (string.IsNullOrWhiteSpace(input)) return;

        Output.Add($"> {input}");

        var parts = input.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
        var verb  = parts[0].ToLowerInvariant();
        var arg   = parts.Length > 1 ? parts[1] : "";

        switch (verb)
        {
            case "clean":
            case "analyze":
            case "scan":
            case "list":
            case "categories": await _cleaner.ExecuteAsync(verb, arg, Output, v => IsBusy = v); break;
            case "appx":       await _appx.ExecuteAsync(arg, Output, v => IsBusy = v);          break;
            case "theme":      RunTheme(arg);                                                    break;
            case "backdrop":   RunBackdrop(arg);                                                 break;
            case "drives":     RunDrives();                                                      break;
            case "version":    Output.Add($"  FluentCleaner {AppInfo.VersionString}");           break;
            case "clear":      Output.Clear();                                                   break;
            case "help":       RunHelp();                                                        break;
            default:
                Output.Add($"  未知命令 '{verb}'。输入 'help'。");
                break;
        }
    }

    // --- builtins (drives, theme, backdrop, help, version, clear) ---------------

    private void RunDrives()
    {
        var drives = DriveInfo.GetDrives().Where(d => d.IsReady).ToList();
        if (drives.Count == 0) { Output.Add("  未找到驱动器。"); return; }

        foreach (var d in drives)
        {
            var used   = d.TotalSize - d.AvailableFreeSpace;
            var pct    = (int)(used * 100.0 / d.TotalSize);
            var filled = pct / 5; // 20-char bar, each block = 5%
            var bar    = new string('█', filled) + new string('░', 20 - filled);
            Output.Add($"  {d.Name[..2],-3} [{bar}]  {ScanResult.FormatBytes(used),9} / {ScanResult.FormatBytes(d.TotalSize),-9}  {pct}%");
        }
    }

    private void RunTheme(string arg)
    {
        var theme = arg.ToLowerInvariant() switch
        {
            "dark"   => "Dark",
            "light"  => "Light",
            "system" => null,
            _        => "unknown"
        };

        if (theme == "unknown")
        {
            Output.Add("  用法: theme dark | light | system");
            return;
        }

        AppSettings.Instance.Theme = theme;
        AppSettings.Instance.Save();
        (Application.Current as App)?.ApplyTheme(theme);
        Output.Add($"  主题已设置为 '{arg}'。");
    }

    // Hidden/experimental visual feature. This intentionally lives in Terminal
    // only, so power users can opt in without adding another Settings UI switch.
    private void RunBackdrop(string arg)
    {
        var value = arg.ToLowerInvariant() switch
        {
            "mica"    => "mica",
            "acrylic" => "acrylic",
            _         => ""
        };

        if (value == "")
        {
            Output.Add("  用法: backdrop mica | acrylic");
            return;
        }

        AppSettings.Instance.Backdrop = value;
        AppSettings.Instance.Save();
        (Application.Current as App)?.ApplyBackdrop(value);
        Output.Add($"  背景效果已设置为 '{value}'。");
    }

    private void RunHelp()
    {
        foreach (var line in """
              核心
                analyze <entry>            扫描单个条目
                analyze selected           扫描清洁页面的选定条目
                analyze all                扫描所有已安装条目
                analyze category <name>    扫描整个类别
                scan                       analyze 的别名
                clean <entry>              扫描并清理单个条目
                clean selected             清理清洁页面的选定条目
                clean all                  清理所有已安装条目
                clean category <name>      清理整个类别
                list [filter]              列出条目
                categories                 列出类别

              去臃肿
                appx list                  列出所有已安装的 AppX 包
                appx scan                  仅列出 Winappx.ini 中的臃肿软件
                appx remove <name>         移除特定包
                appx remove all            移除所有检测到的臃肿软件

              外观
                theme dark|light|system    更改应用主题

              实验性 / 隐藏功能
                这些终端专属功能没有设置界面，可能会更改或消失。
                backdrop mica|acrylic      切换窗口背景效果

              其他
                drives                     显示所有驱动器的磁盘使用情况
                version                    显示应用版本
                clear                      清除输出
            """.Split('\n'))
            Output.Add(line.TrimEnd());
    }
}
