namespace FluentCleaner.Tools;

public class ToolsDefinition
{
    public ToolsDefinition() { }

    public ToolsDefinition(string title, string icon, string scriptPath, ScriptMeta meta)
    {
        Title = title;
        Icon = icon;
        ScriptPath = scriptPath;
        Meta = meta;
    }

    public string Icon { get; set; } = "";
    public string Title { get; set; } = "";
    public string FileName { get; set; } = "";
    public string ScriptPath { get; set; } = "";
    public string? PoweredByText { get; set; }
    public string? PoweredByUrl { get; set; }
    public List<string> Options { get; set; } = [];
    public bool UseConsole { get; set; }
    public bool UseLog { get; set; } = true;
    public bool SupportsInput { get; set; }
    public string InputPlaceholder { get; set; } = "";
    public ScriptMeta? Meta { get; set; }

    public ToolsCategory? Category => Meta?.Category;
    public string Description => Meta?.Description ?? "";
}

public class ScriptMeta
{
    public string Description { get; set; } = "";
    public List<string> Options { get; set; } = [];
    public string Attribution { get; set; } = "";
    public string OptionDescription { get; set; } = "";
    public ToolsCategory Category { get; set; } = ToolsCategory.All;
    public bool UseConsole { get; set; }
    public bool UseLog { get; set; } = true;
    public bool SupportsInput { get; set; }
    public string InputPlaceholder { get; set; } = "";
    public string? PoweredByText { get; set; }
    public string? PoweredByUrl { get; set; }
}

public enum ToolsCategory
{
    All,
    System,
    Privacy,
    Network,
    Apps,
    Debloat
}
