using HedgeMartin.Config;

namespace HedgeMartin.Forms;

/// <summary>
/// 提供策略参数的 WinForms 配置窗口。
/// </summary>
public sealed class ConfigForm : Form
{
    /// <summary>
    /// 窗口正在编辑的策略配置实例。
    /// </summary>
    private readonly StrategyConfig _config;

    /// <summary>
    /// 配置窗口中用于展示各配置分组的属性表格集合。
    /// </summary>
    private readonly List<PropertyGrid> _propertyGrids = new();

    /// <summary>
    /// 初始化策略配置窗口。
    /// </summary>
    /// <param name="config">需要编辑的策略配置实例。</param>
    public ConfigForm(StrategyConfig config)
    {
        _config = config;
        InitializeComponent();
    }

    /// <summary>
    /// 初始化窗口控件、配置分页和确认按钮。
    /// </summary>
    private void InitializeComponent()
    {
        Text = "HedgeMartin Config";
        Width = 980;
        Height = 720;
        StartPosition = FormStartPosition.CenterScreen;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(CreatePage("General", _config));
        tabs.TabPages.Add(CreatePage("Entry", _config.Entry));
        tabs.TabPages.Add(CreatePage("Add", _config.AddPosition));
        tabs.TabPages.Add(CreatePage("Hedge", _config.Hedge));
        tabs.TabPages.Add(CreatePage("Close", _config.Close));

        var bottom = new FlowLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 48,
            FlowDirection = FlowDirection.RightToLeft,
            Padding = new Padding(8)
        };

        var ok = new Button { Text = "Apply", DialogResult = DialogResult.OK, Width = 88 };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Width = 88 };
        ok.Click += (_, _) => ApplyConfig();
        bottom.Controls.Add(ok);
        bottom.Controls.Add(cancel);

        Controls.Add(tabs);
        Controls.Add(bottom);
        AcceptButton = ok;
        CancelButton = cancel;
    }

    /// <summary>
    /// 创建承载指定配置对象的属性页。
    /// </summary>
    /// <param name="title">属性页标题。</param>
    /// <param name="selectedObject">需要显示在属性表格中的配置对象。</param>
    /// <returns>配置属性页。</returns>
    private TabPage CreatePage(string title, object selectedObject)
    {
        var grid = new PropertyGrid
        {
            Dock = DockStyle.Fill,
            SelectedObject = selectedObject,
            HelpVisible = true,
            ToolbarVisible = true
        };
        _propertyGrids.Add(grid);

        var page = new TabPage(title);
        page.Controls.Add(grid);
        return page;
    }

    /// <summary>
    /// 刷新属性表格并规范化配置值。
    /// </summary>
    private void ApplyConfig()
    {
        foreach (var grid in _propertyGrids)
        {
            grid.Refresh();
        }

        _config.Normalize();
    }
}
