using HedgeMartin.Config;

namespace HedgeMartin.Forms;

public sealed class ConfigForm : Form
{
    private readonly StrategyConfig _config;
    private readonly List<PropertyGrid> _propertyGrids = new();

    public ConfigForm(StrategyConfig config)
    {
        _config = config;
        InitializeComponent();
    }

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

    private void ApplyConfig()
    {
        foreach (var grid in _propertyGrids)
        {
            grid.Refresh();
        }

        _config.Normalize();
    }
}
