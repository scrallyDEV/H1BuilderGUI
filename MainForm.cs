using System.Buffers.Binary;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace BuilderDEV;

internal sealed class MainForm : Form
{
    private const decimal DefaultSunIntensity = 1.15m;
    private const decimal DefaultBakedLightmapScale = 0.25m;

    private enum ThemeRole
    {
        Canvas,
        Surface,
        AccentText,
        MutedText,
        PrimaryButton,
        SelectedTab,
        UnselectedTab
    }

    private readonly record struct ThemePalette(
        Color Canvas,
        Color Surface,
        Color Accent,
        Color PrimaryText,
        Color MutedText,
        Color Border,
        Color ButtonHover,
        Color PrimaryButtonHover);

    private static readonly ThemePalette LightTheme = new(
        Color.FromArgb(245, 247, 250),
        Color.White,
        Color.FromArgb(36, 91, 145),
        Color.FromArgb(38, 48, 60),
        Color.FromArgb(103, 114, 128),
        Color.FromArgb(211, 218, 227),
        Color.FromArgb(238, 242, 247),
        Color.FromArgb(29, 76, 124));
    private static readonly ThemePalette DarkTheme = new(
        Color.FromArgb(27, 31, 38),
        Color.FromArgb(37, 43, 52),
        Color.FromArgb(65, 135, 220),
        Color.FromArgb(232, 236, 242),
        Color.FromArgb(166, 177, 191),
        Color.FromArgb(70, 80, 94),
        Color.FromArgb(51, 59, 71),
        Color.FromArgb(82, 151, 235));

    private static readonly Color CanvasColor = LightTheme.Canvas;
    private static readonly Color SurfaceColor = LightTheme.Surface;
    private static readonly Color AccentColor = LightTheme.Accent;
    private static readonly Color PrimaryTextColor = LightTheme.PrimaryText;
    private static readonly Color MutedTextColor = LightTheme.MutedText;
    private static readonly Color BorderColor = LightTheme.Border;

    private static readonly string[] MapCatalog =
    [
        "mp_backlot",
        "mp_bloc",
        "mp_bog",
        "mp_bog_summer",
        "mp_broadcast",
        "mp_carentan",
        "mp_cargoship",
        "mp_citystreets",
        "mp_convoy",
        "mp_countdown",
        "mp_crash",
        "mp_crash_snow",
        "mp_creek",
        "mp_crossfire",
        "mp_farm",
        "mp_farm_spring",
        "mp_killhouse",
        "mp_overgrown",
        "mp_pipeline",
        "mp_shipment",
        "mp_showdown",
        "mp_strike",
        "mp_vacant",
        "mp_vlobby_room"
    ];

    private readonly TextBox toolPath = new();
    private readonly TextBox h1Path = new();
    private readonly TextBox s2Path = new();
    private readonly TextBox workPath = new();
    private readonly TextBox zoneName = new();
    private readonly TextBox minimumRam = new();
    private readonly TextBox workerThreads = new();
    private readonly CheckedListBox availableWeapons = new();
    private readonly ListBox portQueue = new();
    private readonly CheckedListBox availableMaps = new();
    private readonly ListBox mapQueue = new();
    private readonly Button stageMapButton = new();
    private readonly CheckBox adjustMapLighting = new();
    private readonly CheckBox darkModeToggle = new();
    private readonly NumericUpDown sunIntensity = new();
    private readonly NumericUpDown bakedLightmapScale = new();
    private readonly RichTextBox log = new();
    private readonly Button buildButton = new();
    private readonly Button cancelButton = new();
    private readonly Button weaponsTabButton = new();
    private readonly Button mapsTabButton = new();
    private readonly Panel tabContent = new();
    private Control? weaponsPage;
    private Control? mapsPage;
    private int activeTabIndex;
    private CancellationTokenSource? buildCancellation;
    private bool building;

    private ThemePalette CurrentTheme => darkModeToggle.Checked ? DarkTheme : LightTheme;

    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "BuilderDEV",
        "settings-v2.json");

    public MainForm()
    {
        Text = "Conversion GUI";
        MinimumSize = new Size(980, 820);
        Size = new Size(1180, 960);
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.Font;
        Font = new Font("Segoe UI", 9F);
        BackColor = CanvasColor;
        ForeColor = PrimaryTextColor;

        BuildInterface();
        LoadSettings();
        PopulateWeapons();
        PopulateMaps();
        FormClosing += (_, e) =>
        {
            if (building)
            {
                if (MessageBox.Show(this, "Cancel the active build and close the builder?", "Build in progress",
                    MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                {
                    e.Cancel = true;
                    return;
                }
                buildCancellation?.Cancel();
                e.Cancel = true;
                return;
            }
            SaveSettings();
        };
    }

    private void BuildInterface()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 6,
            BackColor = CanvasColor,
            Tag = ThemeRole.Canvas
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 60));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 40));
        Controls.Add(root);

        var heading = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 2,
            RowCount = 2,
            Padding = new Padding(2, 0, 2, 10),
            BackColor = CanvasColor,
            Tag = ThemeRole.Canvas
        };
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        heading.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var title = new Label
        {
            Text = "Conversion GUI",
            AutoSize = true,
            Font = new Font("Segoe UI", 17F, FontStyle.Bold),
            ForeColor = AccentColor,
            Margin = new Padding(0, 0, 0, 2),
            Tag = ThemeRole.AccentText
        };
        heading.Controls.Add(title, 0, 0);
        darkModeToggle.Text = "Dark mode";
        darkModeToggle.AutoSize = true;
        darkModeToggle.ForeColor = PrimaryTextColor;
        darkModeToggle.Margin = new Padding(12, 6, 6, 3);
        darkModeToggle.CheckedChanged += (_, _) => ApplyTheme();
        heading.Controls.Add(darkModeToggle, 1, 0);
        var subtitle = new Label
        {
            Text = "v0.1.7",
            AutoSize = true,
            ForeColor = MutedTextColor,
            Margin = new Padding(1, 0, 0, 0),
            Tag = ThemeRole.MutedText
        };
        heading.Controls.Add(subtitle, 0, 1);
        heading.SetColumnSpan(subtitle, 2);
        root.Controls.Add(heading, 0, 0);

        var paths = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            ColumnCount = 3,
            RowCount = 4,
            Padding = new Padding(0, 0, 0, 8),
            Tag = ThemeRole.Canvas
        };
        paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 155));
        paths.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        paths.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 100));
        paths.Controls.Add(PathLabel("ZoneTool"), 0, 0);
        paths.Controls.Add(toolPath, 1, 0);
        paths.Controls.Add(BrowseButton("Browse", BrowseTool), 2, 0);
        paths.Controls.Add(PathLabel("H1 Installation"), 0, 1);
        paths.Controls.Add(h1Path, 1, 1);
        paths.Controls.Add(BrowseButton("Browse", () => BrowseFolder(h1Path)), 2, 1);
        paths.Controls.Add(PathLabel("WWII Installation"), 0, 2);
        paths.Controls.Add(s2Path, 1, 2);
        paths.Controls.Add(BrowseButton("Browse", () => BrowseFolder(s2Path)), 2, 2);
        paths.Controls.Add(PathLabel("Working Directory"), 0, 3);
        paths.Controls.Add(workPath, 1, 3);
        paths.Controls.Add(BrowseButton("Browse", () => BrowseFolder(workPath)), 2, 3);
        foreach (Control control in paths.Controls)
        {
            control.Margin = new Padding(3, 5, 3, 5);
        }
        foreach (TextBox textBox in new[] { toolPath, h1Path, s2Path, workPath })
        {
            textBox.Dock = DockStyle.Fill;
        }
        toolPath.PlaceholderText = "Select zonetool.exe";
        h1Path.PlaceholderText = "Select H1 Installation";
        s2Path.PlaceholderText = "Select WWII Installation";
        workPath.PlaceholderText = "Select working directory";
        var pathGroup = new GroupBox
        {
            Text = "CONFIG",
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 7, 10, 9),
            ForeColor = PrimaryTextColor,
            Tag = ThemeRole.Canvas
        };
        pathGroup.Controls.Add(paths);
        root.Controls.Add(pathGroup, 0, 1);

        var options = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 0, 0, 8),
            Tag = ThemeRole.Canvas
        };
        options.Controls.Add(new Label { Text = "Minimum free RAM (GB):", AutoSize = true, Margin = new Padding(16, 8, 4, 3) });
        minimumRam.PlaceholderText = "8 minimum";
        minimumRam.Width = 60;
        options.Controls.Add(minimumRam);
        options.Controls.Add(new Label { Text = "ZoneTool threads:", AutoSize = true, Margin = new Padding(16, 8, 4, 3) });
        workerThreads.PlaceholderText = "Required";
        workerThreads.Width = 60;
        options.Controls.Add(workerThreads);
        var optionsGroup = new GroupBox
        {
            Text = "Build options",
            Dock = DockStyle.Top,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(10, 4, 10, 8),
            ForeColor = PrimaryTextColor,
            Tag = ThemeRole.Canvas
        };
        optionsGroup.Controls.Add(options);
        root.Controls.Add(optionsGroup, 0, 2);

        var tabArea = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Tag = ThemeRole.Canvas
        };
        tabArea.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        tabArea.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        tabArea.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        var tabBar = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 0, 0, 2),
            Margin = new Padding(0),
            Tag = ThemeRole.Canvas
        };
        ConfigureTabButton(weaponsTabButton, "Weapons");
        ConfigureTabButton(mapsTabButton, "Maps");
        weaponsTabButton.Click += (_, _) => SelectTab(0);
        mapsTabButton.Click += (_, _) => SelectTab(1);
        tabBar.Controls.Add(weaponsTabButton);
        tabBar.Controls.Add(mapsTabButton);
        weaponsPage = BuildWeaponsTab();
        mapsPage = BuildMapsTab();
        weaponsPage.Dock = DockStyle.Fill;
        mapsPage.Dock = DockStyle.Fill;
        mapsPage.Visible = false;
        tabContent.Dock = DockStyle.Fill;
        tabContent.Tag = ThemeRole.Surface;
        tabContent.Controls.Add(mapsPage);
        tabContent.Controls.Add(weaponsPage);
        tabArea.Controls.Add(tabBar, 0, 0);
        tabArea.Controls.Add(tabContent, 0, 1);
        SelectTab(0);
        root.Controls.Add(tabArea, 0, 3);

        var actions = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 0, 0, 8),
            Tag = ThemeRole.Canvas
        };
        buildButton.Text = "Build weapon pack";
        buildButton.AutoSize = true;
        StyleButton(buildButton, primary: true);
        buildButton.Click += async (_, _) => await BuildActiveQueueAsync();
        cancelButton.Text = "Cancel";
        cancelButton.AutoSize = true;
        StyleButton(cancelButton);
        cancelButton.Enabled = false;
        cancelButton.Click += (_, _) => buildCancellation?.Cancel();
        actions.Controls.Add(buildButton);
        actions.Controls.Add(cancelButton);
        root.Controls.Add(actions, 0, 4);

        var logGroup = new GroupBox
        {
            Text = "Build log",
            Dock = DockStyle.Fill,
            Padding = new Padding(9, 5, 9, 8),
            ForeColor = PrimaryTextColor,
            Tag = ThemeRole.Canvas
        };
        log.Dock = DockStyle.Fill;
        log.ReadOnly = true;
        log.WordWrap = false;
        log.Font = new Font("Consolas", 9F);
        log.BackColor = LightTheme.Surface;
        log.BorderStyle = BorderStyle.FixedSingle;
        logGroup.Controls.Add(log);
        root.Controls.Add(logGroup, 0, 5);
    }

    private void ApplyTheme()
    {
        ApplyThemeToControl(this, CurrentTheme);
    }

    private static void ApplyThemeToControl(Control control, ThemePalette theme)
    {
        ThemeRole role = control.Tag is ThemeRole taggedRole ? taggedRole : ThemeRole.Canvas;
        if (control is Button button)
        {
            button.BackColor = role switch
            {
                ThemeRole.PrimaryButton => theme.Accent,
                ThemeRole.SelectedTab => theme.Surface,
                ThemeRole.UnselectedTab => theme.Canvas,
                _ => theme.Surface
            };
            button.ForeColor = role switch
            {
                ThemeRole.PrimaryButton => Color.White,
                ThemeRole.SelectedTab => theme.Accent,
                ThemeRole.UnselectedTab => theme.MutedText,
                _ => theme.PrimaryText
            };
            button.FlatAppearance.BorderColor = theme.Border;
            button.FlatAppearance.MouseOverBackColor = role == ThemeRole.PrimaryButton
                ? theme.PrimaryButtonHover
                : theme.ButtonHover;
            button.FlatAppearance.MouseDownBackColor = role == ThemeRole.PrimaryButton
                ? theme.PrimaryButtonHover
                : theme.ButtonHover;
        }
        else if (control is Label or CheckBox)
        {
            control.BackColor = Color.Transparent;
            control.ForeColor = role switch
            {
                ThemeRole.AccentText => theme.Accent,
                ThemeRole.MutedText => theme.MutedText,
                _ => theme.PrimaryText
            };
        }
        else if (control is TextBoxBase or ListBox or NumericUpDown)
        {
            control.BackColor = theme.Surface;
            control.ForeColor = theme.PrimaryText;
        }
        else if (control is GroupBox)
        {
            control.BackColor = role == ThemeRole.Surface ? theme.Surface : theme.Canvas;
            control.ForeColor = theme.PrimaryText;
        }
        else
        {
            control.BackColor = role == ThemeRole.Surface ? theme.Surface : theme.Canvas;
            control.ForeColor = theme.PrimaryText;
        }

        foreach (Control child in control.Controls)
        {
            ApplyThemeToControl(child, theme);
        }
    }

    private static void ConfigureTabButton(Button button, string text)
    {
        button.Text = text;
        button.AutoSize = true;
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderSize = 1;
        button.Padding = new Padding(12, 4, 12, 4);
        button.Margin = new Padding(0, 0, 2, 0);
        button.TextAlign = ContentAlignment.MiddleCenter;
        button.UseVisualStyleBackColor = false;
        button.Cursor = Cursors.Hand;
        button.Tag = ThemeRole.UnselectedTab;
    }

    private void SelectTab(int index)
    {
        activeTabIndex = index;
        weaponsPage!.Visible = index == 0;
        mapsPage!.Visible = index == 1;
        weaponsTabButton.Tag = index == 0 ? ThemeRole.SelectedTab : ThemeRole.UnselectedTab;
        mapsTabButton.Tag = index == 1 ? ThemeRole.SelectedTab : ThemeRole.UnselectedTab;
        buildButton.Text = index == 0 ? "Build weapon pack" : "Build map batch";
        ApplyThemeToControl(weaponsTabButton, CurrentTheme);
        ApplyThemeToControl(mapsTabButton, CurrentTheme);
    }

    private Control BuildWeaponsTab()
    {
        var selection = CreateSelectionPanel(
            "Available weapons",
            "Port queue (build order)",
            availableWeapons,
            portQueue,
            CreateQueueButtons());

        selection.Dock = DockStyle.Fill;
        availableWeapons.Dock = DockStyle.Fill;
        availableWeapons.IntegralHeight = false;
        availableWeapons.BorderStyle = BorderStyle.FixedSingle;
        availableWeapons.Font = new Font("Segoe UI", 9.5F);
        availableWeapons.BackColor = SurfaceColor;
        availableWeapons.ForeColor = PrimaryTextColor;
        availableWeapons.CheckOnClick = true;
        availableWeapons.AllowDrop = true;
        availableWeapons.MouseDown += AvailableMouseDown;
        availableWeapons.MouseMove += AvailableMouseMove;
        availableWeapons.DragOver += (_, e) => e.Effect = e.Data?.GetDataPresent(typeof(string[])) == true ? DragDropEffects.Move : DragDropEffects.None;
        availableWeapons.DragDrop += DropOnAvailable;
        ConfigureList(portQueue);
        portQueue.AllowDrop = true;
        portQueue.MouseDown += QueueMouseDown;
        portQueue.MouseMove += QueueMouseMove;
        portQueue.DragOver += (_, e) => e.Effect = e.Data?.GetDataPresent(typeof(string[])) == true ? DragDropEffects.Move : DragDropEffects.None;
        portQueue.DragDrop += DropOnQueue;

        zoneName.Width = 210;
        zoneName.PlaceholderText = "Required";
        var weaponOptions = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = false,
            Padding = new Padding(0, 8, 0, 4),
            Tag = ThemeRole.Surface
        };
        weaponOptions.Controls.Add(new Label { Text = "Build zone name:", AutoSize = true, Margin = new Padding(3, 8, 4, 3) });
        weaponOptions.Controls.Add(zoneName);

        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(0, 0, 0, 8),
            Tag = ThemeRole.Surface
        };
        page.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.Controls.Add(weaponOptions, 0, 0);
        page.Controls.Add(selection, 0, 1);
        return page;
    }

    private Control BuildMapsTab()
    {
        var selection = CreateSelectionPanel(
            "Available Maps",
            "Map Queue (build order)",
            availableMaps,
            mapQueue,
            CreateMapQueueButtons());

        selection.Dock = DockStyle.Fill;
        availableMaps.Dock = DockStyle.Fill;
        availableMaps.IntegralHeight = false;
        availableMaps.BorderStyle = BorderStyle.FixedSingle;
        availableMaps.Font = new Font("Segoe UI", 9.5F);
        availableMaps.BackColor = SurfaceColor;
        availableMaps.ForeColor = PrimaryTextColor;
        availableMaps.CheckOnClick = true;
        availableMaps.AllowDrop = true;
        availableMaps.MouseDown += MapAvailableMouseDown;
        availableMaps.MouseMove += MapAvailableMouseMove;
        availableMaps.DragOver += (_, e) => e.Effect = e.Data?.GetDataPresent(typeof(string[])) == true ? DragDropEffects.Move : DragDropEffects.None;
        availableMaps.DragDrop += DropOnMapAvailable;
        ConfigureList(mapQueue);
        mapQueue.AllowDrop = true;
        mapQueue.MouseDown += MapQueueMouseDown;
        mapQueue.MouseMove += MapQueueMouseMove;
        mapQueue.DragOver += (_, e) => e.Effect = e.Data?.GetDataPresent(typeof(string[])) == true ? DragDropEffects.Move : DragDropEffects.None;
        mapQueue.DragDrop += DropOnMapQueue;

        var page = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            Padding = new Padding(0, 3, 0, 8),
            BackColor = SurfaceColor,
            Tag = ThemeRole.Surface
        };
        page.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        page.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        page.Controls.Add(selection, 0, 0);
        page.Controls.Add(CreateMapLightingPanel(), 0, 1);
        return page;
    }

    private Control CreateMapLightingPanel()
    {
        adjustMapLighting.Text = "Adjust Map Lighting?";
        adjustMapLighting.AutoSize = true;
        adjustMapLighting.ForeColor = PrimaryTextColor;
        adjustMapLighting.Margin = new Padding(3, 7, 18, 3);
        adjustMapLighting.CheckedChanged += (_, _) =>
        {
            sunIntensity.Enabled = adjustMapLighting.Checked;
            bakedLightmapScale.Enabled = adjustMapLighting.Checked;
        };

        sunIntensity.Minimum = 0;
        sunIntensity.Maximum = 1000;
        sunIntensity.DecimalPlaces = 3;
        sunIntensity.Increment = 0.05m;
        sunIntensity.Value = DefaultSunIntensity;
        sunIntensity.Width = 105;
        sunIntensity.TextAlign = HorizontalAlignment.Right;
        sunIntensity.Enabled = false;

        bakedLightmapScale.Minimum = 0;
        bakedLightmapScale.Maximum = 1;
        bakedLightmapScale.DecimalPlaces = 2;
        bakedLightmapScale.Increment = 0.05m;
        bakedLightmapScale.Value = DefaultBakedLightmapScale;
        bakedLightmapScale.Width = 85;
        bakedLightmapScale.TextAlign = HorizontalAlignment.Right;
        bakedLightmapScale.Enabled = false;

        var controls = new FlowLayoutPanel
        {
            Dock = DockStyle.Top,
            AutoSize = true,
            WrapContents = true,
            Padding = new Padding(6, 3, 6, 5),
            BackColor = SurfaceColor,
            Tag = ThemeRole.Surface
        };
        controls.Controls.Add(adjustMapLighting);
        controls.Controls.Add(new Label
        {
            Text = "Target directional-light intensity:",
            AutoSize = true,
            ForeColor = MutedTextColor,
            Margin = new Padding(3, 8, 5, 3),
            Tag = ThemeRole.MutedText
        });
        controls.Controls.Add(sunIntensity);
        controls.Controls.Add(new Label
        {
            Text = "Baked lightmap scale (0.25 = 25%):",
            AutoSize = true,
            ForeColor = MutedTextColor,
            Margin = new Padding(12, 8, 5, 3),
            Tag = ThemeRole.MutedText
        });
        controls.Controls.Add(bakedLightmapScale);
        controls.Controls.Add(new Label
        {
            Text = "Applied to every map in the batch.",
            AutoSize = true,
            ForeColor = MutedTextColor,
            Margin = new Padding(12, 8, 3, 3),
            Tag = ThemeRole.MutedText
        });

        var group = new GroupBox
        {
            Text = "Lighting Configuration:",
            Dock = DockStyle.Fill,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(9, 5, 9, 7),
            ForeColor = PrimaryTextColor,
            Tag = ThemeRole.Surface
        };
        group.Controls.Add(controls);
        return group;
    }

    private static TableLayoutPanel CreateSelectionPanel(
        string availableLabel,
        string queueLabel,
        Control available,
        Control queue,
        Control queueButtons)
    {
        var selection = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            RowCount = 2,
            Padding = new Padding(0, 3, 0, 10),
            Tag = ThemeRole.Surface
        };
        selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 45));
        selection.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 125));
        selection.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 55));
        selection.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        selection.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        selection.BackColor = SurfaceColor;
        selection.Controls.Add(new Label
        {
            Text = availableLabel,
            AutoSize = true,
            Dock = DockStyle.Fill,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Padding = new Padding(3, 5, 3, 7),
            Tag = ThemeRole.MutedText
        }, 0, 0);
        selection.Controls.Add(new Label { Text = "", AutoSize = true }, 1, 0);
        selection.Controls.Add(new Label
        {
            Text = queueLabel,
            AutoSize = true,
            Dock = DockStyle.Fill,
            ForeColor = MutedTextColor,
            Font = new Font("Segoe UI", 9F, FontStyle.Bold),
            Padding = new Padding(3, 5, 3, 7),
            Tag = ThemeRole.MutedText
        }, 2, 0);
        selection.Controls.Add(available, 0, 1);
        selection.Controls.Add(queueButtons, 1, 1);
        selection.Controls.Add(queue, 2, 1);
        return selection;
    }

    private static void ConfigureList(ListBox list)
    {
        list.Dock = DockStyle.Fill;
        list.IntegralHeight = false;
        list.SelectionMode = SelectionMode.MultiExtended;
        list.BorderStyle = BorderStyle.FixedSingle;
        list.Font = new Font("Segoe UI", 9.5F);
        list.BackColor = SurfaceColor;
        list.ForeColor = PrimaryTextColor;
    }

    private Control CreateQueueButtons()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(4, 20, 4, 0),
            Tag = ThemeRole.Surface
        };
        var add = new Button { Text = "Add checked  →", AutoSize = true, Width = 112 };
        StyleButton(add);
        add.Click += (_, _) => AddCheckedWeapons();
        var remove = new Button { Text = "←  Remove", AutoSize = true, Width = 112 };
        StyleButton(remove);
        remove.Click += (_, _) => RemoveSelectedWeapons();
        var clear = new Button { Text = "Clear queue", AutoSize = true, Width = 112 };
        StyleButton(clear);
        clear.Click += (_, _) => portQueue.Items.Clear();
        panel.Controls.Add(add);
        panel.Controls.Add(remove);
        panel.Controls.Add(clear);
        return panel;
    }

    private Control CreateMapQueueButtons()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(4, 0, 4, 0),
            Tag = ThemeRole.Surface
        };
        var add = new Button { Text = "Add checked  →", AutoSize = true, Width = 112 };
        StyleButton(add);
        add.Click += (_, _) => AddCheckedMaps();
        var remove = new Button { Text = "←  Remove", AutoSize = true, Width = 112 };
        StyleButton(remove);
        remove.Click += (_, _) => RemoveSelectedMaps();
        stageMapButton.Text = "Stage for editing";
        stageMapButton.AutoSize = true;
        stageMapButton.Width = 112;
        StyleButton(stageMapButton);
        stageMapButton.Click += async (_, _) => await StageSelectedMapAsync();
        panel.Controls.Add(add);
        panel.Controls.Add(remove);
        panel.Controls.Add(stageMapButton);
        return panel;
    }

    private void AddCheckedMaps()
    {
        foreach (string map in availableMaps.CheckedItems.Cast<string>().ToArray())
        {
            if (!mapQueue.Items.Contains(map))
            {
                mapQueue.Items.Add(map);
            }
            int index = availableMaps.Items.IndexOf(map);
            if (index >= 0)
            {
                availableMaps.SetItemChecked(index, false);
            }
        }
    }

    private void RemoveSelectedMaps()
    {
        foreach (string map in mapQueue.SelectedItems.Cast<string>().ToArray())
        {
            mapQueue.Items.Remove(map);
        }
    }

    private async Task BuildActiveQueueAsync()
    {
        if (activeTabIndex == 0)
        {
            await BuildPackAsync();
            return;
        }

        await BuildMapsAsync();
    }

    private static Label PathLabel(string text) => new()
    {
        Text = text,
        AutoSize = true,
        Anchor = AnchorStyles.Left,
        TextAlign = ContentAlignment.MiddleLeft
    };

    private static Button BrowseButton(string text, Action onClick)
    {
        var button = new Button { Text = text, Dock = DockStyle.Fill };
        StyleButton(button);
        button.Font = new Font("Segoe UI", 8.25F);
        button.TextAlign = ContentAlignment.MiddleCenter;
        button.Padding = Padding.Empty;
        button.MinimumSize = new Size(0, 32);
        button.Click += (_, _) => onClick();
        return button;
    }

    private static void StyleButton(Button button, bool primary = false)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.FlatAppearance.BorderColor = BorderColor;
        button.FlatAppearance.BorderSize = 1;
        button.Tag = primary ? ThemeRole.PrimaryButton : ThemeRole.Surface;
        button.FlatAppearance.MouseOverBackColor = primary
            ? LightTheme.PrimaryButtonHover
            : LightTheme.ButtonHover;
        button.BackColor = primary ? AccentColor : SurfaceColor;
        button.ForeColor = primary ? Color.White : PrimaryTextColor;
        button.Font = new Font("Segoe UI", 9F, primary ? FontStyle.Bold : FontStyle.Regular);
        button.Padding = new Padding(8, 0, 8, 2);
        button.TextAlign = ContentAlignment.MiddleCenter;
        button.Cursor = Cursors.Hand;
    }

    private void BrowseTool()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Select ZoneTool.exe",
            Filter = "ZoneTool executable (zonetool.exe)|zonetool.exe|Executable files (*.exe)|*.exe|All files (*.*)|*.*",
            CheckFileExists = true
        };
        if (File.Exists(toolPath.Text))
        {
            dialog.InitialDirectory = Path.GetDirectoryName(toolPath.Text);
        }
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            toolPath.Text = dialog.FileName;
        }
    }

    private void BrowseFolder(TextBox target)
    {
        using var dialog = new FolderBrowserDialog
        {
            UseDescriptionForTitle = true,
            Description = "Select the game or working directory"
        };
        if (Directory.Exists(target.Text))
        {
            dialog.InitialDirectory = target.Text;
        }
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            target.Text = dialog.SelectedPath;
        }
    }

    private void PopulateWeapons()
    {
        availableWeapons.Items.Clear();
        foreach (string weapon in H1WeaponCatalog.Weapons)
        {
            availableWeapons.Items.Add(weapon, false);
        }
    }

    private void PopulateMaps()
    {
        availableMaps.Items.Clear();
        foreach (string map in MapCatalog)
        {
            availableMaps.Items.Add(map, false);
        }
    }

    private Point? availableDragStart;
    private Point? queueDragStart;
    private Point? mapAvailableDragStart;
    private Point? mapQueueDragStart;

    private void AvailableMouseDown(object? sender, MouseEventArgs e)
    {
        availableDragStart = e.Button == MouseButtons.Left ? e.Location : null;
        int index = availableWeapons.IndexFromPoint(e.Location);
        if (index >= 0)
        {
            availableWeapons.SelectedIndex = index;
        }
    }

    private void AvailableMouseMove(object? sender, MouseEventArgs e)
    {
        if (availableDragStart is not Point start || e.Button != MouseButtons.Left ||
            Math.Abs(e.X - start.X) < SystemInformation.DragSize.Width / 2 &&
            Math.Abs(e.Y - start.Y) < SystemInformation.DragSize.Height / 2)
        {
            return;
        }

        availableDragStart = null;
        string[] checkedNames = availableWeapons.CheckedItems.Cast<string>()
            .Where(name => !portQueue.Items.Contains(name))
            .ToArray();
        if (checkedNames.Length > 0)
        {
            availableWeapons.DoDragDrop(checkedNames, DragDropEffects.Move);
        }
    }

    private void QueueMouseDown(object? sender, MouseEventArgs e)
    {
        queueDragStart = e.Button == MouseButtons.Left ? e.Location : null;
        int index = portQueue.IndexFromPoint(e.Location);
        if (index >= 0 && !portQueue.SelectedIndices.Contains(index))
        {
            portQueue.SelectedIndex = index;
        }
    }

    private void QueueMouseMove(object? sender, MouseEventArgs e)
    {
        if (queueDragStart is not Point start || e.Button != MouseButtons.Left ||
            Math.Abs(e.X - start.X) < SystemInformation.DragSize.Width / 2 &&
            Math.Abs(e.Y - start.Y) < SystemInformation.DragSize.Height / 2)
        {
            return;
        }

        queueDragStart = null;
        string[] selected = portQueue.SelectedItems.Cast<string>().ToArray();
        if (selected.Length > 0)
        {
            portQueue.DoDragDrop(selected, DragDropEffects.Move);
        }
    }

    private void DropOnQueue(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(typeof(string[])) is not string[] names)
        {
            return;
        }
        DropNamesOnQueue(portQueue, e, names);
        UncheckItems(availableWeapons, names);
    }

    private void DropOnAvailable(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(typeof(string[])) is not string[] names)
        {
            return;
        }
        foreach (string name in names)
        {
            portQueue.Items.Remove(name);
        }
    }

    private void MapAvailableMouseDown(object? sender, MouseEventArgs e)
    {
        mapAvailableDragStart = e.Button == MouseButtons.Left ? e.Location : null;
        int index = availableMaps.IndexFromPoint(e.Location);
        if (index >= 0)
        {
            availableMaps.SelectedIndex = index;
        }
    }

    private void MapAvailableMouseMove(object? sender, MouseEventArgs e)
    {
        if (mapAvailableDragStart is not Point start || e.Button != MouseButtons.Left ||
            Math.Abs(e.X - start.X) < SystemInformation.DragSize.Width / 2 &&
            Math.Abs(e.Y - start.Y) < SystemInformation.DragSize.Height / 2)
        {
            return;
        }

        mapAvailableDragStart = null;
        string[] checkedNames = availableMaps.CheckedItems.Cast<string>()
            .Where(name => !mapQueue.Items.Contains(name))
            .ToArray();
        if (checkedNames.Length > 0)
        {
            availableMaps.DoDragDrop(checkedNames, DragDropEffects.Move);
        }
    }

    private void MapQueueMouseDown(object? sender, MouseEventArgs e)
    {
        mapQueueDragStart = e.Button == MouseButtons.Left ? e.Location : null;
        int index = mapQueue.IndexFromPoint(e.Location);
        if (index >= 0 && !mapQueue.SelectedIndices.Contains(index))
        {
            mapQueue.SelectedIndex = index;
        }
    }

    private void MapQueueMouseMove(object? sender, MouseEventArgs e)
    {
        if (mapQueueDragStart is not Point start || e.Button != MouseButtons.Left ||
            Math.Abs(e.X - start.X) < SystemInformation.DragSize.Width / 2 &&
            Math.Abs(e.Y - start.Y) < SystemInformation.DragSize.Height / 2)
        {
            return;
        }

        mapQueueDragStart = null;
        string[] selected = mapQueue.SelectedItems.Cast<string>().ToArray();
        if (selected.Length > 0)
        {
            mapQueue.DoDragDrop(selected, DragDropEffects.Move);
        }
    }

    private void DropOnMapQueue(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(typeof(string[])) is not string[] names)
        {
            return;
        }
        DropNamesOnQueue(mapQueue, e, names);
        UncheckItems(availableMaps, names);
    }

    private void DropOnMapAvailable(object? sender, DragEventArgs e)
    {
        if (e.Data?.GetData(typeof(string[])) is not string[] names)
        {
            return;
        }
        foreach (string name in names)
        {
            mapQueue.Items.Remove(name);
        }
    }

    private static void DropNamesOnQueue(ListBox queue, DragEventArgs e, string[] names)
    {
        int targetIndex = queue.IndexFromPoint(queue.PointToClient(new Point(e.X, e.Y)));
        if (targetIndex < 0)
        {
            targetIndex = queue.Items.Count;
        }

        string[] movingItems = names.Where(queue.Items.Contains).ToArray();
        if (movingItems.Length == names.Length)
        {
            int removedBeforeTarget = movingItems.Count(name => queue.Items.IndexOf(name) < targetIndex);
            foreach (string name in movingItems)
            {
                queue.Items.Remove(name);
            }
            targetIndex -= removedBeforeTarget;
        }
        else
        {
            movingItems = names.Where(name => !queue.Items.Contains(name)).ToArray();
        }

        targetIndex = Math.Clamp(targetIndex, 0, queue.Items.Count);
        for (int i = 0; i < movingItems.Length; i++)
        {
            queue.Items.Insert(targetIndex + i, movingItems[i]);
        }
        queue.ClearSelected();
        foreach (string name in movingItems)
        {
            int index = queue.Items.IndexOf(name);
            if (index >= 0)
            {
                queue.SetSelected(index, true);
            }
        }
    }

    private static void UncheckItems(CheckedListBox list, string[] names)
    {
        foreach (string name in names)
        {
            int index = list.Items.IndexOf(name);
            if (index >= 0)
            {
                list.SetItemChecked(index, false);
            }
        }
    }

    private void AddCheckedWeapons()
    {
        foreach (string name in availableWeapons.CheckedItems.Cast<string>().ToArray())
        {
            AddToQueue(name);
            int index = availableWeapons.Items.IndexOf(name);
            if (index >= 0)
            {
                availableWeapons.SetItemChecked(index, false);
            }
        }
    }

    private void AddToQueue(string name)
    {
        if (!portQueue.Items.Contains(name))
        {
            portQueue.Items.Add(name);
        }
    }

    private void RemoveSelectedWeapons()
    {
        foreach (string name in portQueue.SelectedItems.Cast<string>().ToArray())
        {
            portQueue.Items.Remove(name);
        }
    }

    private async Task BuildPackAsync()
    {
        if (building)
        {
            return;
        }

        string? validationError = ValidateInputs(out string zone, out int minimumRamGb, out int threadCount);
        if (validationError is not null)
        {
            MessageBox.Show(this, validationError, "Cannot start build", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        var selectedWeapons = portQueue.Items.Cast<string>().ToArray();
        if (selectedWeapons.Length == 0)
        {
            MessageBox.Show(this, "Check one or more weapons, then drag them into the port queue.", "No weapons selected",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string h1InstallRoot = Path.GetFullPath(h1Path.Text.Trim());
        string s2InstallRoot = Path.GetFullPath(s2Path.Text.Trim());
        log.Clear();
        string mwrRoot = Path.Combine(AppContext.BaseDirectory, "mwr");
        string wwiiRoot = Path.Combine(AppContext.BaseDirectory, "wwii");
        try
        {
            PrepareGameZoneJunctions(h1InstallRoot, s2InstallRoot);
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "ERROR: {0}", ex.Message));
            MessageBox.Show(this, ex.Message, "Could not create game zone pointers",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        string outputFastFile = Path.Combine(wwiiRoot, "zone", zone + ".ff");
        if (File.Exists(outputFastFile) &&
            MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture, "ZoneTool will overwrite this fastfile:\r\n{0}\r\n\r\nContinue?", outputFastFile),
                "Confirm overwrite", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
        {
            return;
        }

        ulong freeMemoryGb = SystemMemory.GetAvailableBytes() / 1024 / 1024 / 1024;
        if (freeMemoryGb < (ulong)minimumRamGb)
        {
            MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture, "Only {0} GB of RAM is currently available. Free at least {1} GB and retry.", freeMemoryGb, minimumRamGb),
                "Not enough available RAM", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SaveSettings();
        building = true;
        buildButton.Enabled = false;
        cancelButton.Enabled = true;
        buildCancellation = new CancellationTokenSource();

        try
        {
            string runFolder = Path.Combine(workPath.Text.Trim(), $"{zone}_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}");
            Directory.CreateDirectory(runFolder);
            AppendLog(string.Format(CultureInfo.CurrentCulture, "Run workspace: {0}", runFolder));
            AppendLog(string.Format(CultureInfo.CurrentCulture, "Queue: {0}", string.Join(", ", selectedWeapons)));

            var builder = new WeaponPackBuild(
                toolPath.Text.Trim(),
                mwrRoot,
                wwiiRoot,
                runFolder,
                zone,
                threadCount,
                AppendLog);

            string output = await builder.RunAsync(selectedWeapons, buildCancellation.Token);
            AppendLog(string.Format(CultureInfo.CurrentCulture, "SUCCESS: built and verified {0}", output));
            MessageBox.Show(this, string.Format(CultureInfo.CurrentCulture, "Weapon pack built and verified:\r\n{0}\r\n\r\nBuild workspace:\r\n{1}", output, runFolder),
                "Build complete", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (OperationCanceledException)
        {
            AppendLog("Build cancelled. The run workspace was kept.");
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "ERROR: {0}", ex.Message));
            MessageBox.Show(this, ex.Message, "Build failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            buildCancellation?.Dispose();
            buildCancellation = null;
            building = false;
            buildButton.Enabled = true;
            buildButton.Text = activeTabIndex == 0 ? "Build weapon pack" : "Build map batch";
            cancelButton.Enabled = false;
        }
    }

    private async Task StageSelectedMapAsync()
    {
        if (building)
        {
            return;
        }

        string[] selectedMaps = mapQueue.SelectedItems.Cast<string>().ToArray();
        if (selectedMaps.Length == 0 && mapQueue.Items.Count == 1 && mapQueue.Items[0] is string onlyMap)
        {
            selectedMaps = [onlyMap];
        }
        if (selectedMaps.Length != 1 ||
            !MapCatalog.Contains(selectedMaps[0], StringComparer.OrdinalIgnoreCase))
        {
            MessageBox.Show(this, "Select exactly one map in the queue to stage.",
                "Select one map", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        string mapName = selectedMaps[0];
        string? validationError = ValidateInputs(
            out _,
            out int minimumRamGb,
            out int threadCount,
            requireZoneName: false);
        if (validationError is not null)
        {
            MessageBox.Show(this, validationError, "Cannot stage map", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string sharedWorkspaceRoot = Path.GetFullPath(workPath.Text.Trim());
        string stagedMapsRoot = Path.Combine(sharedWorkspaceRoot, "StagedMaps");
        string stagedWorkspace = Path.Combine(stagedMapsRoot, mapName);
        if (Directory.Exists(stagedWorkspace) || File.Exists(stagedWorkspace))
        {
            if (MapPackBuild.IsCompletedStage(stagedWorkspace))
            {
                log.Clear();
                OpenStagedMapWorkspace(mapName, stagedWorkspace);
                return;
            }

            MessageBox.Show(this,
                "An incomplete staged workspace already exists. Move or remove it manually before staging this map again:\r\n" + stagedWorkspace,
                "Incomplete staged map", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        double? targetSunIntensity = adjustMapLighting.Checked ? (double)sunIntensity.Value : null;
        double? bakedScale = adjustMapLighting.Checked ? (double)bakedLightmapScale.Value : null;
        string h1InstallRoot = Path.GetFullPath(h1Path.Text.Trim());
        string s2InstallRoot = Path.GetFullPath(s2Path.Text.Trim());
        ulong freeMemoryGb = SystemMemory.GetAvailableBytes() / 1024 / 1024 / 1024;
        if (freeMemoryGb < (ulong)minimumRamGb)
        {
            MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture, "Only {0} GB of RAM is currently available. Free at least {1} GB and retry.", freeMemoryGb, minimumRamGb),
                "Not enough available RAM", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        log.Clear();
        try
        {
            PrepareGameZoneJunctions(h1InstallRoot, s2InstallRoot);
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "ERROR: {0}", ex.Message));
            MessageBox.Show(this, ex.Message, "Could not create game zone pointers",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        SaveSettings();
        building = true;
        buildButton.Enabled = false;
        cancelButton.Enabled = true;
        stageMapButton.Enabled = false;
        buildCancellation = new CancellationTokenSource();

        string temporaryWorkspace = Path.Combine(
            stagedMapsRoot,
            ".staging_" + mapName + "_" + Guid.NewGuid().ToString("N"));
        try
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "Staging {0} for editing...", mapName));
            var builder = CreateMapPackBuild(
                temporaryWorkspace,
                sharedWorkspaceRoot,
                threadCount,
                targetSunIntensity,
                bakedScale);
            string stagedPath = await builder.StageAsync(
                mapName,
                temporaryWorkspace,
                buildCancellation.Token);
            Directory.Move(stagedPath, stagedWorkspace);
            OpenStagedMapWorkspace(mapName, stagedWorkspace);
        }
        catch (OperationCanceledException)
        {
            AppendLog("Map staging cancelled. Partial files, if any, were kept at: " + temporaryWorkspace);
            MessageBox.Show(this,
                "Map staging was cancelled. Partial files, if any, were kept at:\r\n" + temporaryWorkspace,
                "Map staging cancelled", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "ERROR: Could not stage {0}: {1}", mapName, ex.Message));
            AppendLog("Partial files, if any, were kept at: " + temporaryWorkspace);
            MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture,
                    "Could not stage {0}:\r\n{1}\r\n\r\nPartial files, if any, were kept at:\r\n{2}",
                    mapName,
                    ex.Message,
                    temporaryWorkspace),
                "Map staging failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            buildCancellation?.Dispose();
            buildCancellation = null;
            building = false;
            buildButton.Enabled = true;
            buildButton.Text = activeTabIndex == 0 ? "Build weapon pack" : "Build map batch";
            cancelButton.Enabled = false;
            stageMapButton.Enabled = true;
        }
    }

    private void OpenStagedMapWorkspace(string mapName, string workspace)
    {
        AppendLog(string.Format(CultureInfo.CurrentCulture, "Staged workspace for {0}: {1}", mapName, workspace));
        AppendLog(string.Format(CultureInfo.CurrentCulture,
            "Edit zone_source\\{0}.csv and files under zonetool\\{0}; Build Map Batch will use these staged files.",
            mapName));
        try
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + workspace + "\"",
                UseShellExecute = true
            };
            if (Process.Start(startInfo) is null)
            {
                throw new InvalidOperationException("Could not start File Explorer.");
            }
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "Could not open File Explorer: {0}", ex.Message));
            MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture,
                    "Map {0} is staged at:\r\n{1}\r\n\r\nFile Explorer could not be opened:\r\n{2}",
                    mapName,
                    workspace,
                    ex.Message),
                "Could not open staged map", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private MapPackBuild CreateMapPackBuild(
        string workspaceRoot,
        string sharedWorkspaceRoot,
        int threadCount,
        double? targetSunIntensity,
        double? bakedScale) =>
        new(
            toolPath.Text.Trim(),
            Path.Combine(AppContext.BaseDirectory, "mwr"),
            Path.Combine(AppContext.BaseDirectory, "wwii"),
            workspaceRoot,
            sharedWorkspaceRoot,
            threadCount,
            targetSunIntensity,
            bakedScale,
            AppendLog);

    private async Task BuildMapsAsync()
    {
        if (building)
        {
            return;
        }

        string? validationError = ValidateInputs(
            out _,
            out int minimumRamGb,
            out int threadCount,
            requireZoneName: false);
        if (validationError is not null)
        {
            MessageBox.Show(this, validationError, "Cannot start map build", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        string[] selectedMaps = mapQueue.Items.Cast<string>().ToArray();
        if (selectedMaps.Length == 0)
        {
            MessageBox.Show(this, "Check one or more maps, then add them to the map queue.",
                "No maps selected", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (selectedMaps.Distinct(StringComparer.OrdinalIgnoreCase).Count() != selectedMaps.Length ||
            selectedMaps.Any(map => !MapCatalog.Contains(map, StringComparer.OrdinalIgnoreCase)))
        {
            MessageBox.Show(this, "The map queue contains a duplicate or unsupported map name.",
                "Invalid map queue", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        double? targetSunIntensity = adjustMapLighting.Checked ? (double)sunIntensity.Value : null;
        double? bakedScale = adjustMapLighting.Checked ? (double)bakedLightmapScale.Value : null;
        string h1InstallRoot = Path.GetFullPath(h1Path.Text.Trim());
        string s2InstallRoot = Path.GetFullPath(s2Path.Text.Trim());
        string sharedWorkspaceRoot = Path.GetFullPath(workPath.Text.Trim());
        ulong freeMemoryGb = SystemMemory.GetAvailableBytes() / 1024 / 1024 / 1024;
        if (freeMemoryGb < (ulong)minimumRamGb)
        {
            MessageBox.Show(this,
                string.Format(CultureInfo.CurrentCulture, "Only {0} GB of RAM is currently available. Free at least {1} GB and retry.", freeMemoryGb, minimumRamGb),
                "Not enough available RAM", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        log.Clear();
        try
        {
            PrepareGameZoneJunctions(h1InstallRoot, s2InstallRoot);
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "ERROR: {0}", ex.Message));
            MessageBox.Show(this, ex.Message, "Could not create game zone pointers",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        SaveSettings();
        building = true;
        buildButton.Enabled = false;
        cancelButton.Enabled = true;
        stageMapButton.Enabled = false;
        buildCancellation = new CancellationTokenSource();

        var successfulMaps = new List<(string Map, string Output)>();
        var failedMaps = new List<(string Map, string Reason)>();
        var cancelledMaps = new List<string>();
        string runRoot = Path.Combine(
            sharedWorkspaceRoot,
            $"Maps_{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid():N}");

        try
        {
            Directory.CreateDirectory(runRoot);
            AppendLog(string.Format(CultureInfo.CurrentCulture, "Map batch workspace: {0}", runRoot));
            AppendLog(string.Format(CultureInfo.CurrentCulture, "Queue: {0}", string.Join(", ", selectedMaps)));
            AppendLog(targetSunIntensity.HasValue
                ? string.Format(CultureInfo.CurrentCulture, 
                    "Lighting adjustment enabled for this batch; target sun intensity: {0}, baked lightmap scale: {1}.",
                    targetSunIntensity.Value.ToString("0.###", CultureInfo.InvariantCulture),
                    bakedScale!.Value.ToString("0.##", CultureInfo.InvariantCulture))
                : "Lighting adjustment disabled; map lighting values will be left unchanged.");
            var builder = CreateMapPackBuild(
                runRoot,
                sharedWorkspaceRoot,
                threadCount,
                targetSunIntensity,
                bakedScale);

            for (int i = 0; i < selectedMaps.Length; i++)
            {
                if (buildCancellation.Token.IsCancellationRequested)
                {
                    cancelledMaps.AddRange(selectedMaps.Skip(i));
                    break;
                }

                string map = selectedMaps[i];
                try
                {
                    string output = await builder.RunAsync(map, buildCancellation.Token);
                    successfulMaps.Add((map, output));
                    AppendLog(string.Format(CultureInfo.CurrentCulture, "SUCCESS: built and verified {0}: {1}", map, output));
                }
                catch (OperationCanceledException)
                {
                    cancelledMaps.AddRange(selectedMaps.Skip(i));
                    break;
                }
                catch (Exception ex)
                {
                    failedMaps.Add((map, ex.Message));
                    AppendLog(string.Format(CultureInfo.CurrentCulture, "FAILED: {0}: {1}", map, ex.Message));
                }
            }

            string summary = FormatMapSummary(selectedMaps.Length, successfulMaps, failedMaps, cancelledMaps);
            AppendLog(summary);
            MessageBox.Show(this, summary, "Map batch complete", MessageBoxButtons.OK,
                failedMaps.Count == 0 && cancelledMaps.Count == 0 ? MessageBoxIcon.Information : MessageBoxIcon.Warning);
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "ERROR: {0}", ex.Message));
            MessageBox.Show(this, ex.Message, "Map batch failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            buildCancellation?.Dispose();
            buildCancellation = null;
            building = false;
            buildButton.Enabled = true;
            buildButton.Text = activeTabIndex == 0 ? "Build weapon pack" : "Build map batch";
            cancelButton.Enabled = false;
            stageMapButton.Enabled = true;
        }
    }

    private static string FormatMapSummary(
        int total,
        List<(string Map, string Output)> successfulMaps,
        List<(string Map, string Reason)> failedMaps,
        List<string> cancelledMaps)
    {
        var lines = new List<string>
        {
            string.Format(CultureInfo.CurrentCulture, "Maps queued: {0}", total),
            string.Format(CultureInfo.CurrentCulture, "Successful: {0}", successfulMaps.Count),
            string.Format(CultureInfo.CurrentCulture, "Failed: {0}", failedMaps.Count),
            string.Format(CultureInfo.CurrentCulture, "Cancelled: {0}", cancelledMaps.Count)
        };
        lines.AddRange(successfulMaps.Select(result =>
            string.Format(CultureInfo.CurrentCulture, "SUCCESS {0}: {1}", result.Map, result.Output)));
        lines.AddRange(failedMaps.Select(result =>
            string.Format(CultureInfo.CurrentCulture, "FAILED {0}: {1}", result.Map, result.Reason)));
        if (cancelledMaps.Count > 0)
        {
            lines.Add(string.Format(CultureInfo.CurrentCulture, "CANCELLED: {0}", string.Join(", ", cancelledMaps)));
        }
        return string.Join(Environment.NewLine, lines);
    }

    private void PrepareGameZoneJunctions(string h1InstallRoot, string s2InstallRoot)
    {
        string mwrRoot = Path.Combine(AppContext.BaseDirectory, "mwr");
        string wwiiRoot = Path.Combine(AppContext.BaseDirectory, "wwii");
        GameZoneJunctions.EnsureZoneJunction(mwrRoot, h1InstallRoot);
        GameZoneJunctions.EnsureZoneJunction(wwiiRoot, s2InstallRoot);
        EnsureGameZoneFile(mwrRoot, "common_mp.ff", "H1");
        EnsureGameZoneFile(wwiiRoot, "common_mp.ff", "S2");
        AppendLog(string.Format(CultureInfo.CurrentCulture, "H1 ZoneTool data: {0} (zone link -> {1})", mwrRoot, h1InstallRoot));
        AppendLog(string.Format(CultureInfo.CurrentCulture, "S2 ZoneTool data: {0} (zone link -> {1})", wwiiRoot, s2InstallRoot));
    }

    private static void EnsureGameZoneFile(string wrapperRoot, string fileName, string gameName)
    {
        string expectedFile = Path.Combine(wrapperRoot, "zone", fileName);
        if (!File.Exists(expectedFile))
        {
            throw new FileNotFoundException(
                string.Format(CultureInfo.CurrentCulture, 
                    "{0} game root must contain {1} so the {2} zone link can expose it to ZoneTool.",
                    gameName,
                    fileName,
                    Path.GetFileName(wrapperRoot)),
                expectedFile);
        }
    }

    private string? ValidateInputs(
        out string zone,
        out int minimumRamGb,
        out int threadCount,
        bool requireZoneName = true)
    {
        zone = zoneName.Text.Trim();
        minimumRamGb = 0;
        threadCount = 0;
        if (string.IsNullOrWhiteSpace(toolPath.Text) || !File.Exists(toolPath.Text.Trim()))
        {
            return "Select a valid ZoneTool executable.";
        }
        if (string.IsNullOrWhiteSpace(h1Path.Text) ||
            !File.Exists(Path.Combine(h1Path.Text.Trim(), "h1_mp64_ship.exe")))
        {
            return "The selected H1 folder must contain h1_mp64_ship.exe.";
        }
        if (string.IsNullOrWhiteSpace(s2Path.Text))
        {
            return "Select the WWII game installation folder.";
        }
        if (!File.Exists(Path.Combine(s2Path.Text.Trim(), "s2_mp64_ship.exe")))
        {
            return "The selected WWII install root must contain s2_mp64_ship.exe.";
        }
        string? zoneToolDirectory = Path.GetDirectoryName(Path.GetFullPath(toolPath.Text.Trim()));
        if (zoneToolDirectory is null || !File.Exists(Path.Combine(zoneToolDirectory, "zonetool.json")))
        {
            return "zonetool.json must be beside the selected ZoneTool executable.";
        }
        if (string.IsNullOrWhiteSpace(workPath.Text))
        {
            return "Select a working folder.";
        }
        if (!Directory.Exists(workPath.Text.Trim()))
        {
            try
            {
                Directory.CreateDirectory(workPath.Text.Trim());
            }
            catch (Exception ex)
            {
                return string.Format(CultureInfo.CurrentCulture, "The working folder cannot be created: {0}", ex.Message);
            }
        }
        if (!int.TryParse(minimumRam.Text.Trim(), out minimumRamGb) || minimumRamGb < 8 || minimumRamGb > 64)
        {
            return "Enter the minimum free RAM requirement as a whole number from 8 to 64 GB (the batch file requires at least 8 GB).";
        }
        if (!int.TryParse(workerThreads.Text.Trim(), out threadCount) ||
            threadCount < 1 || threadCount > Math.Max(1, Environment.ProcessorCount))
        {
            return string.Format(CultureInfo.CurrentCulture, "Enter a worker thread count from 1 to {0}.", Math.Max(1, Environment.ProcessorCount));
        }
        if (requireZoneName && !Regex.IsMatch(zone, "^[A-Za-z0-9_]+$"))
        {
            return "Enter a build zone name using only letters, numbers, and underscores.";
        }
        return null;
    }

    private void AppendLog(string text)
    {
        if (IsDisposed)
        {
            return;
        }
        if (InvokeRequired)
        {
            BeginInvoke(new Action<string>(AppendLog), text);
            return;
        }
        log.AppendText(text + Environment.NewLine);
        log.SelectionStart = log.TextLength;
        log.ScrollToCaret();
    }

    private void LoadSettings()
    {
        var settings = new BuilderSettings();
        try
        {
            if (File.Exists(SettingsPath))
            {
                var stored = JsonSerializer.Deserialize<BuilderSettings>(File.ReadAllText(SettingsPath));
                if (stored is not null)
                {
                    settings = stored;
                }
            }
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "Could not load saved settings: {0}", ex.Message));
        }

        toolPath.Text = settings.ZoneToolPath;
        h1Path.Text = settings.H1Path;
        s2Path.Text = settings.S2Path;
        workPath.Text = settings.WorkPath;
        zoneName.Text = settings.ZoneName;
        minimumRam.Text = settings.MinimumRamGb > 0 ? settings.MinimumRamGb.ToString() : "";
        workerThreads.Text = settings.WorkerThreads > 0 ? settings.WorkerThreads.ToString() : "";
        adjustMapLighting.Checked = false;
        sunIntensity.Value = DefaultSunIntensity;
        sunIntensity.Enabled = false;
        bakedLightmapScale.Value = DefaultBakedLightmapScale;
        bakedLightmapScale.Enabled = false;
        darkModeToggle.Checked = settings.DarkMode;
        ApplyTheme();
    }

    private void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            var settings = new BuilderSettings
            {
                ZoneToolPath = toolPath.Text.Trim(),
                H1Path = h1Path.Text.Trim(),
                S2Path = s2Path.Text.Trim(),
                WorkPath = workPath.Text.Trim(),
                ZoneName = zoneName.Text.Trim(),
                MinimumRamGb = int.TryParse(minimumRam.Text.Trim(), out int ram) ? ram : 0,
                WorkerThreads = int.TryParse(workerThreads.Text.Trim(), out int threads) ? threads : 0,
                DarkMode = darkModeToggle.Checked
            };
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(settings, new JsonSerializerOptions { WriteIndented = true }));
        }
        catch (Exception ex)
        {
            AppendLog(string.Format(CultureInfo.CurrentCulture, "Could not save settings: {0}", ex.Message));
        }
    }
}

internal static class GameZoneJunctions
{
    public static void EnsureZoneJunction(string wrapperRoot, string targetDirectory)
    {
        string wrapper = Path.GetFullPath(wrapperRoot);
        string target = Path.GetFullPath(targetDirectory);
        if (!Directory.Exists(target))
        {
            throw new DirectoryNotFoundException(string.Format(CultureInfo.CurrentCulture, "Zone data directory does not exist: {0}", target));
        }

        Directory.CreateDirectory(wrapper);
        if ((File.GetAttributes(wrapper) & FileAttributes.ReparsePoint) != 0)
        {
            throw new IOException(string.Format(CultureInfo.CurrentCulture, "Refusing to use a wrapper root that is itself a link: {0}", wrapper));
        }

        string junction = Path.Combine(wrapper, "zone");
        FileAttributes? attributes = GetAttributesOrNull(junction);
        if (attributes.HasValue)
        {
            if ((attributes.Value & FileAttributes.ReparsePoint) == 0)
            {
                throw new IOException(string.Format(CultureInfo.CurrentCulture, "Refusing to replace an existing non-junction zone directory: {0}", junction));
            }

            FileSystemInfo? actualTarget = new DirectoryInfo(junction).ResolveLinkTarget(false);
            if (actualTarget is null || !PathsEqual(actualTarget.FullName, target))
            {
                throw new IOException(
                    string.Format(CultureInfo.CurrentCulture, "The existing zone junction points somewhere else. Remove or fix it manually:\r\n{0}", junction));
            }
            return;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = Environment.GetEnvironmentVariable("ComSpec") ?? "cmd.exe",
            Arguments = $"/d /c mklink /J \"{junction}\" \"{target}\"",
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        using var process = new Process { StartInfo = startInfo };
        if (!process.Start())
        {
            throw new InvalidOperationException("Could not start cmd.exe to create a zone junction.");
        }

        string standardOutput = process.StandardOutput.ReadToEnd();
        string standardError = process.StandardError.ReadToEnd();
        process.WaitForExit();
        if (process.ExitCode != 0 || !Directory.Exists(junction))
        {
            throw new IOException(
                string.Format(CultureInfo.CurrentCulture, "Could not create zone junction:\r\n{0}\r\n-> {1}\r\n{2}{3}", junction, target, standardOutput, standardError));
        }

        FileAttributes? createdAttributes = GetAttributesOrNull(junction);
        FileSystemInfo? createdTarget = new DirectoryInfo(junction).ResolveLinkTarget(false);
        if (!createdAttributes.HasValue ||
            (createdAttributes.Value & FileAttributes.ReparsePoint) == 0 ||
            createdTarget is null ||
            !PathsEqual(createdTarget.FullName, target))
        {
            throw new IOException(string.Format(CultureInfo.CurrentCulture, "Zone pointer verification failed for {0}.", junction));
        }
    }

    private static FileAttributes? GetAttributesOrNull(string path)
    {
        try
        {
            return File.GetAttributes(path);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    private static bool PathsEqual(string left, string right) =>
        string.Equals(
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(left)),
            Path.TrimEndingDirectorySeparator(Path.GetFullPath(right)),
            StringComparison.OrdinalIgnoreCase);
}

internal sealed class BuilderSettings
{
    public string ZoneToolPath { get; set; } = "";
    public string H1Path { get; set; } = "";
    public string S2Path { get; set; } = "";
    public string S2DataPath { get; set; } = "";
    public string WorkPath { get; set; } = "";
    public string ZoneName { get; set; } = "";
    public int MinimumRamGb { get; set; }
    public int WorkerThreads { get; set; }
    public bool DarkMode { get; set; }
}

internal static class SystemMemory
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private sealed class MemoryStatus
    {
        public uint Length = (uint)Marshal.SizeOf<MemoryStatus>();
        public uint MemoryLoad;
        public ulong TotalPhysical;
        public ulong AvailablePhysical;
        public ulong TotalPageFile;
        public ulong AvailablePageFile;
        public ulong TotalVirtual;
        public ulong AvailableVirtual;
        public ulong AvailableExtendedVirtual;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus buffer);

    public static ulong GetAvailableBytes()
    {
        var status = new MemoryStatus();
        if (!GlobalMemoryStatusEx(status))
        {
            throw new InvalidOperationException("Windows could not report available memory.");
        }
        return status.AvailablePhysical;
    }
}

internal static class ZoneToolProcess
{
    public static async Task RunAsync(
        string toolPath,
        string workingDirectory,
        Action<string> log,
        CancellationToken cancellationToken,
        params string[] arguments)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var startInfo = new ProcessStartInfo
        {
            FileName = toolPath,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (string argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        log(string.Format(CultureInfo.CurrentCulture, 
            "> {0} {1}",
            Path.GetFileName(toolPath),
            string.Join(" ", arguments.Select(QuoteForLog))));
        log(string.Format(CultureInfo.CurrentCulture, "Working directory: {0}", workingDirectory));
        using var process = new Process { StartInfo = startInfo, EnableRaisingEvents = true };
        if (!process.Start())
        {
            throw new InvalidOperationException("Could not start ZoneTool.");
        }

        Task stdout = PumpOutputAsync(process.StandardOutput, log);
        Task stderr = PumpOutputAsync(process.StandardError, log);
        try
        {
            await process.WaitForExitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
            {
                process.Kill(true);
            }
            await Task.WhenAll(stdout, stderr);
            throw;
        }
        await Task.WhenAll(stdout, stderr);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, "ZoneTool exited with code {0}. Review the log for details.", process.ExitCode));
        }
    }

    private static async Task PumpOutputAsync(StreamReader reader, Action<string> log)
    {
        while (await reader.ReadLineAsync() is { } line)
        {
            log(line);
        }
    }

    private static string QuoteForLog(string value) =>
        value.Any(char.IsWhiteSpace) ? "\"" + value + "\"" : value;
}

internal sealed class MapPackBuild(
    string toolPath,
    string h1Path,
    string s2Path,
    string workspaceRoot,
    string sharedWorkspaceRoot,
    int threads,
    double? targetSunIntensity,
    double? bakedLightmapScale,
    Action<string> log)
{
    private const string StageMarkerFileName = ".map-stage-complete";

    private static readonly Regex RatScriptReferencePattern = new(
        @"^[^\r\n]*maps[\\/]+mp[\\/]+_rats(?:\.gsc)?\b[^\r\n]*(?:\r?\n|$)",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.Multiline);
    private static readonly Regex WorldspawnPattern = new(
        "\"classname\"\\s*\"worldspawn\"",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);
    private static readonly Regex WorldspawnSunlightPattern = new(
        @"(?m)^[ \t]*(?<prefix>""(?:sunlighthdr|sunlight)""[ \t]*""[ \t]*)(?<value>[^""\r\n]+)(?<suffix>""[ \t]*\r?)$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase);

    public static bool IsCompletedStage(string workspacePath) =>
        Directory.Exists(workspacePath) &&
        File.Exists(Path.Combine(workspacePath, StageMarkerFileName));

    public async Task<string> RunAsync(string mapName, CancellationToken cancellationToken)
    {
        ValidateMapName(mapName);
        cancellationToken.ThrowIfCancellationRequested();
        string output = Path.Combine(s2Path, "zone", mapName + ".ff");
        if (File.Exists(output) || Directory.Exists(output))
        {
            throw new IOException(
                string.Format(CultureInfo.CurrentCulture, "Refusing to overwrite an existing S2 zone. Move or back up this file, then retry:\r\n{0}", output));
        }

        string stagedWorkspace = Path.Combine(sharedWorkspaceRoot, "StagedMaps", mapName);
        if (File.Exists(stagedWorkspace))
        {
            throw new IOException(string.Format(CultureInfo.CurrentCulture,
                "A file exists where the staged map workspace should be: {0}", stagedWorkspace));
        }

        string mapWorkspace;
        if (Directory.Exists(stagedWorkspace))
        {
            if (!IsCompletedStage(stagedWorkspace))
            {
                throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture,
                    "The staged map workspace is incomplete and was not used: {0}", stagedWorkspace));
            }

            mapWorkspace = stagedWorkspace;
            log(string.Format(CultureInfo.CurrentCulture, "Using staged map workspace: {0}", mapWorkspace));
        }
        else
        {
            mapWorkspace = Path.Combine(workspaceRoot, mapName);
            await StageAsync(mapName, mapWorkspace, cancellationToken);
        }

        log(string.Format(CultureInfo.CurrentCulture, "Building S2 zone {0}...", mapName));
        await ZoneToolProcess.RunAsync(
            toolPath,
            mapWorkspace,
            log,
            cancellationToken,
            "-game", "s2", "-path", s2Path,
            "buildzone", mapName);

        log(string.Format(CultureInfo.CurrentCulture, "Verifying S2 zone {0}...", mapName));
        await ZoneToolProcess.RunAsync(
            toolPath,
            mapWorkspace,
            log,
            cancellationToken,
            "-game", "s2", "-path", s2Path,
            "verifyzone", mapName);
        EnsureExists(output, string.Format(CultureInfo.CurrentCulture, "ZoneTool reported success but the expected fastfile was not created: {0}", output));
        return output;
    }

    public async Task<string> StageAsync(
        string mapName,
        string mapWorkspace,
        CancellationToken cancellationToken)
    {
        ValidateMapName(mapName);
        cancellationToken.ThrowIfCancellationRequested();
        if (Directory.Exists(mapWorkspace) || File.Exists(mapWorkspace))
        {
            throw new IOException(string.Format(CultureInfo.CurrentCulture,
                "Refusing to overwrite an existing map staging workspace: {0}", mapWorkspace));
        }

        string dumpDirectory = Path.Combine(mapWorkspace, "dump", mapName);
        string modDirectory = Path.Combine(mapWorkspace, "zonetool", mapName);
        string sourceDirectory = Path.Combine(mapWorkspace, "zone_source");
        string sourceCsv = Path.Combine(sourceDirectory, mapName + ".csv");
        Directory.CreateDirectory(mapWorkspace);
        Directory.CreateDirectory(modDirectory);
        Directory.CreateDirectory(sourceDirectory);

        log(string.Format(CultureInfo.CurrentCulture, "Starting map {0}.", mapName));
        log("H1 to S2 map conversion is documented as partial; some assets may need manual correction.");
        log(string.Format(CultureInfo.CurrentCulture, "Dumping and converting {0}...", mapName));
        await ZoneToolProcess.RunAsync(
            toolPath,
            mapWorkspace,
            log,
            cancellationToken,
            "-game", "h1", "-path", h1Path, "-target_path", s2Path, "-threads", threads.ToString(),
            "dumpmap", mapName, "--target", "s2");

        if (!Directory.Exists(dumpDirectory))
        {
            throw new DirectoryNotFoundException(string.Format(CultureInfo.CurrentCulture, "ZoneTool did not create the expected map dump directory: {0}", dumpDirectory));
        }

        log(string.Format(CultureInfo.CurrentCulture, "Staging converted assets for {0}...", mapName));
        int stagedFiles = CopyMapAssets(dumpDirectory, modDirectory);
        if (stagedFiles == 0)
        {
            throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, "ZoneTool produced no non-CSV assets for {0}.", mapName));
        }
        log(string.Format(CultureInfo.CurrentCulture, "Staged {0} converted asset file(s).", stagedFiles));
        if (bakedLightmapScale.HasValue)
        {
            ScaleBakedLightmaps(modDirectory, bakedLightmapScale.Value, log);
        }
        StageMapEntitySidecar(mapName, modDirectory, log);
        RemoveRatsFromMap(mapName, modDirectory, targetSunIntensity, log);
        if (targetSunIntensity.HasValue)
        {
            SetConvertedSunIntensity(mapName, modDirectory, targetSunIntensity.Value, log);
        }

        string expectedMapScript = Path.Combine(modDirectory, "maps", "mp", mapName + ".gsc");
        if (!File.Exists(expectedMapScript))
        {
            log(string.Format(CultureInfo.CurrentCulture, 
                "WARNING: Expected multiplayer map script is missing: {0}. No placeholder script was generated.",
                Path.GetRelativePath(mapWorkspace, expectedMapScript)));
        }

        log(string.Format(CultureInfo.CurrentCulture, "Generating S2 asset list for {0}...", mapName));
        await ZoneToolProcess.RunAsync(
            toolPath,
            mapWorkspace,
            log,
            cancellationToken,
            "-game", "s2", "-path", s2Path,
            "generatecsv", mapName);
        EnsureExists(sourceCsv, string.Format(CultureInfo.CurrentCulture, "ZoneTool did not generate the map CSV for {0}.", mapName));
        CorrectGeneratedMapCsv(mapName, sourceCsv, Path.Combine(dumpDirectory, mapName + ".csv"), modDirectory, log);
        AddSharedAssetsSearchPath(sourceCsv, Path.Combine(sharedWorkspaceRoot, "zonetool_paths"), log);

        File.WriteAllText(Path.Combine(mapWorkspace, StageMarkerFileName), mapName, new UTF8Encoding(false));
        log(string.Format(CultureInfo.CurrentCulture, "Map staging complete: {0}", mapWorkspace));
        return mapWorkspace;
    }

    private static void ValidateMapName(string mapName)
    {
        if (!Regex.IsMatch(mapName, "^mp_[A-Za-z0-9_]+$"))
        {
            throw new ArgumentException(string.Format(CultureInfo.CurrentCulture, "Invalid multiplayer map name: {0}", mapName), nameof(mapName));
        }
    }

    private static int CopyMapAssets(string source, string destination)
    {
        int copiedFiles = 0;
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            if (string.Equals(Path.GetExtension(file), ".csv", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
            copiedFiles++;
        }
        return copiedFiles;
    }

    private static void CorrectGeneratedMapCsv(
        string mapName,
        string sourceCsv,
        string dumpCsv,
        string modDirectory,
        Action<string> log)
    {
        EnsureExists(dumpCsv, string.Format(CultureInfo.CurrentCulture, "ZoneTool did not retain the source map CSV for {0}.", mapName));
        string mapPath = mapName.StartsWith("mp_", StringComparison.OrdinalIgnoreCase)
            ? "maps/mp/" + mapName + ".d3dbsp"
            : "maps/" + mapName + ".d3dbsp";
        string mapPathOnDisk = mapPath.Replace('/', Path.DirectorySeparatorChar);
        string[] assetTypes =
        [
            "com_map",
            "fx_map",
            "gfx_map",
            "map_ents",
            "glass_map",
            "phys_worldmap",
            "aipaths",
            mapName.StartsWith("mp_", StringComparison.OrdinalIgnoreCase) ? "col_map_mp" : "col_map_sp"
        ];
        var lines = File.ReadAllLines(sourceCsv).ToList();
        int removedRatAssets = lines.RemoveAll(IsRatCsvAsset);
        if (removedRatAssets > 0)
        {
            log(string.Format(CultureInfo.CurrentCulture, 
                removedRatAssets == 1 ? "Removed {0} rat script/animation asset list entry." : "Removed {0} rat script/animation asset list entries.",
                removedRatAssets));
        }

        int enabledAssets = 0;
        foreach (string type in assetTypes)
        {
            string assetFile = Path.Combine(modDirectory, type, mapPathOnDisk);
            if (!File.Exists(assetFile + ".bin") && !File.Exists(assetFile + ".json"))
            {
                continue;
            }

            string commented = "#" + type + "," + mapPath;
            int index = lines.FindIndex(line => string.Equals(line, commented, StringComparison.Ordinal));
            if (index >= 0)
            {
                lines[index] = type + "," + mapPath;
                enabledAssets++;
            }
        }

        int sectionIndex = lines.FindIndex(line =>
            string.Equals(line.Trim(), "// netconststrings", StringComparison.OrdinalIgnoreCase));
        if (sectionIndex < 0)
        {
            throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture, "Generated CSV has no netconststrings section: {0}", sourceCsv));
        }

        var existingLines = new HashSet<string>(lines, StringComparer.OrdinalIgnoreCase);
        if (mapName.StartsWith("mp_", StringComparison.OrdinalIgnoreCase))
        {
            string compassMaterial = "compass_map_" + mapName;
            string compassAsset = Path.Combine(modDirectory, "material", compassMaterial);
            if (File.Exists(compassAsset + ".bin") || File.Exists(compassAsset + ".json"))
            {
                if (existingLines.Add("material," + compassMaterial))
                {
                    lines.Add("material," + compassMaterial);
                }
            }
            else
            {
                log(string.Format(CultureInfo.CurrentCulture, "WARNING: Map script references {0}, but its material file was not found.", compassMaterial));
            }
        }

        string mapEntities = Path.Combine(
            modDirectory,
            "maps",
            "mp",
            mapName + ".d3dbsp.ents");
        int addedTurretWeapons = 0;
        if (File.Exists(mapEntities))
        {
            string[] weaponInfos = Regex.Matches(
                    File.ReadAllText(mapEntities),
                    "\"weaponinfo\"\\s*\"([^\"]+)\"",
                    RegexOptions.IgnoreCase)
                .Cast<Match>()
                .Select(match => match.Groups[1].Value)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();
            foreach (string weaponInfo in weaponInfos)
            {
                if (!Regex.IsMatch(weaponInfo, "^[A-Za-z0-9_]+$"))
                {
                    throw new InvalidDataException(
                        string.Format(CultureInfo.CurrentCulture, "Map entity file contains an invalid weaponinfo name: {0}", weaponInfo));
                }

                if (existingLines.Add("weapon," + weaponInfo))
                {
                    lines.Add("weapon," + weaponInfo);
                    addedTurretWeapons++;
                }
            }
        }

        string animTreeDirectory = Path.Combine(modDirectory, "override", "animtrees");
        int addedAnimTrees = 0;
        if (Directory.Exists(animTreeDirectory))
        {
            foreach (string animTree in Directory.EnumerateFiles(animTreeDirectory, "*.atr", SearchOption.AllDirectories))
            {
                string assetName = "override/animtrees/" +
                    Path.GetRelativePath(animTreeDirectory, animTree).Replace('\\', '/');
                if (existingLines.Add("rawfile," + assetName))
                {
                    lines.Add("rawfile," + assetName);
                    addedAnimTrees++;
                }
            }
        }

        string[] mapNetConstStrings = File.ReadLines(dumpCsv)
            .Where(line => line.StartsWith("netconststrings,", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        int addedStrings = 0;
        foreach (string line in mapNetConstStrings)
        {
            if (existingLines.Add(line))
            {
                lines.Insert(++sectionIndex, line);
                addedStrings++;
            }
        }

        File.WriteAllLines(sourceCsv, lines, new UTF8Encoding(false));
        log(string.Format(CultureInfo.CurrentCulture, "Enabled {0} available map asset CSV entries.", enabledAssets));
        log(string.Format(CultureInfo.CurrentCulture, "Added {0} source map netconststrings. I hate this step", addedStrings));
        log(string.Format(CultureInfo.CurrentCulture, "Added {0} override animation tree rawfile(s).", addedAnimTrees));
        log(string.Format(CultureInfo.CurrentCulture, "Added {0} map entity weaponinfo asset(s).", addedTurretWeapons));
    }

    private static void ScaleBakedLightmaps(
        string modDirectory,
        double scale,
        Action<string> log)
    {
        string[] lightmaps = Directory
            .EnumerateFiles(modDirectory, "*.s2Image", SearchOption.AllDirectories)
            .Where(path => BakedLightmapScaler.IsLightmap(Path.GetFileName(path)))
            .ToArray();
        if (lightmaps.Length == 0)
        {
            log("WARNING: No converted baked lightmap images were found to scale.");
            return;
        }

        int scaled = 0;
        foreach (string lightmap in lightmaps)
        {
            try
            {
                BakedLightmapScaler.ScaleFile(lightmap, scale);
                scaled++;
            }
            catch (NotSupportedException ex)
            {
                log($"WARNING: Baked lightmap was not scaled: {Path.GetFileName(lightmap)} ({ex.Message})");
            }
        }

        log($"Scaled {scaled} baked lightmap image(s) by {scale.ToString("0.##", CultureInfo.InvariantCulture)}.");
    }

    private static void RemoveRatsFromMap(
        string mapName,
        string modDirectory,
        double? targetSunIntensity,
        Action<string> log)
    {
        int removedScriptReferences = 0;
        int changedScripts = 0;
        foreach (string script in Directory.EnumerateFiles(modDirectory, "*.gsc", SearchOption.AllDirectories))
        {
            string contents = File.ReadAllText(script);
            MatchCollection references = RatScriptReferencePattern.Matches(contents);
            if (references.Count == 0)
            {
                continue;
            }

            string updated = RatScriptReferencePattern.Replace(contents, string.Empty);
            File.WriteAllText(script, updated, new UTF8Encoding(false));
            removedScriptReferences += references.Count;
            changedScripts++;
        }

        string ratScript = Path.Combine(modDirectory, "maps", "mp", "_rats.gsc");
        bool removedRatScript = File.Exists(ratScript);
        if (removedRatScript)
        {
            File.Delete(ratScript);
        }

        string entitiesPath = Path.Combine(modDirectory, "maps", "mp", mapName + ".d3dbsp.ents");
        string mapEntsEntityPath = Path.Combine(
            modDirectory,
            "map_ents",
            "maps",
            "mp",
            mapName + ".d3dbsp.ents");
        EnsureExists(entitiesPath, string.Format(CultureInfo.CurrentCulture, "Staged map entity sidecar is missing for {0}.", mapName));
        string entities = File.ReadAllText(entitiesPath);
        string updatedEntities = RemoveAnimatedRatEntities(entities, out int removedRatEntities);
        updatedEntities = RemoveOldSchoolPickupEntities(updatedEntities, out int removedOldSchoolPickups);
        int setWorldspawnSunValues = 0;
        if (targetSunIntensity.HasValue)
        {
            updatedEntities = SetWorldspawnSunlight(
                updatedEntities,
                targetSunIntensity.Value,
                out setWorldspawnSunValues);
        }
        if (!string.Equals(entities, updatedEntities, StringComparison.Ordinal))
        {
            File.WriteAllText(entitiesPath, updatedEntities, new UTF8Encoding(false));
            EnsureExists(
                mapEntsEntityPath,
                string.Format(CultureInfo.CurrentCulture, "Converted map-entity sidecar is missing; generatecsv requires it: {0}", mapEntsEntityPath));
            File.WriteAllText(mapEntsEntityPath, updatedEntities, new UTF8Encoding(false));
            log(string.Format(CultureInfo.CurrentCulture, 
                "Updated the converted map_ents entity payload with the cleaned entity string: {0}.",
                Path.GetRelativePath(modDirectory, mapEntsEntityPath)));
        }

        int removedRatAnimations = RemoveRatAnimationAssets(modDirectory);
        if (removedScriptReferences == 0 &&
            !removedRatScript &&
            removedRatEntities == 0 &&
            removedRatAnimations == 0 &&
            removedOldSchoolPickups == 0)
        {
            log(string.Format(CultureInfo.CurrentCulture, "No rat-specific assets or Old School pickups found for {0}. W", mapName));
        }

        if (removedScriptReferences > 0 || removedRatScript || removedRatEntities > 0 || removedRatAnimations > 0)
        {
            log(
                string.Format(CultureInfo.CurrentCulture, 
                    "Removed rats from {0}: {1} script reference(s) in {2} file(s), {3} _rats script, {4} entity block(s), {5} animation asset file(s).",
                    mapName,
                    removedScriptReferences,
                    changedScripts,
                    removedRatScript ? 1 : 0,
                    removedRatEntities,
                    removedRatAnimations));
        }
        if (removedOldSchoolPickups > 0)
        {
            log(string.Format(CultureInfo.CurrentCulture, "Removed {0} Old School pickup entity block(s) from {1}.", removedOldSchoolPickups, mapName));
        }
        if (setWorldspawnSunValues > 0 && targetSunIntensity is double target)
        {
            log(
                string.Format(CultureInfo.CurrentCulture, 
                    "Set {0} worldspawn sunlight value(s) to {1} for {2}.",
                    setWorldspawnSunValues,
                    target.ToString("0.###", CultureInfo.InvariantCulture),
                    mapName));
        }
    }

    private static string RemoveAnimatedRatEntities(string contents, out int removedEntities)
    {
        return RewriteEntityBlocks(
            contents,
            entity => IsAnimatedRatEntity(entity) ? null : entity,
            out _,
            out removedEntities);
    }

    private static string RemoveOldSchoolPickupEntities(string contents, out int removedEntities)
    {
        return RewriteEntityBlocks(
            contents,
            entity => Regex.IsMatch(
                    entity,
                    "\"targetname\"\\s*\"oldschool_pickup\"",
                    RegexOptions.IgnoreCase)
                ? null
                : entity,
            out _,
            out removedEntities);
    }

    private static string SetWorldspawnSunlight(
        string contents,
        double targetIntensity,
        out int setValues)
    {
        int set = 0;
        string value = targetIntensity.ToString("0.###", CultureInfo.InvariantCulture);
        string updated = RewriteEntityBlocks(
            contents,
            entity =>
            {
                if (!WorldspawnPattern.IsMatch(entity))
                {
                    return entity;
                }

                return WorldspawnSunlightPattern.Replace(entity, match =>
                {
                    set++;
                    return match.Groups["prefix"].Value +
                        value +
                        match.Groups["suffix"].Value;
                });
            },
            out _,
            out _);
        setValues = set;
        return updated;
    }

    private static string RewriteEntityBlocks(
        string contents,
        Func<string, string?> rewriteEntity,
        out int changedEntities,
        out int removedEntities)
    {
        var result = new StringBuilder(contents.Length);
        int copiedThrough = 0;
        int blockStart = -1;
        int depth = 0;
        bool inQuotedString = false;
        bool escaped = false;
        changedEntities = 0;
        removedEntities = 0;

        for (int i = 0; i < contents.Length; i++)
        {
            char character = contents[i];
            if (inQuotedString)
            {
                if (character == '\\' && !escaped)
                {
                    escaped = true;
                    continue;
                }

                if (character == '"' && !escaped)
                {
                    inQuotedString = false;
                }
                escaped = false;
                continue;
            }

            if (character == '"')
            {
                inQuotedString = true;
                continue;
            }

            if (character == '{')
            {
                if (depth == 0)
                {
                    blockStart = i;
                }
                depth++;
                continue;
            }

            if (character != '}')
            {
                continue;
            }

            if (depth == 0)
            {
                throw new InvalidDataException("Map entity sidecar contains an unmatched closing brace.");
            }

            depth--;
            if (depth != 0)
            {
                continue;
            }

            result.Append(contents, copiedThrough, blockStart - copiedThrough);
            string block = contents.Substring(blockStart, i - blockStart + 1);
            string? updatedBlock = rewriteEntity(block);
            if (updatedBlock is null)
            {
                foreach (char lineBreak in block)
                {
                    if (lineBreak is '\r' or '\n')
                    {
                        result.Append(lineBreak);
                    }
                }
                removedEntities++;
            }
            else
            {
                result.Append(updatedBlock);
                if (!string.Equals(block, updatedBlock, StringComparison.Ordinal))
                {
                    changedEntities++;
                }
            }
            copiedThrough = i + 1;
        }

        if (depth != 0 || inQuotedString)
        {
            throw new InvalidDataException("Map entity sidecar contains an incomplete entity block.");
        }

        result.Append(contents, copiedThrough, contents.Length - copiedThrough);
        return result.ToString();
    }

    private static void SetConvertedSunIntensity(
        string mapName,
        string modDirectory,
        double targetIntensity,
        Action<string> log)
    {
        string comMapPath = Path.Combine(
            modDirectory,
            "com_map",
            "maps",
            "mp",
            mapName + ".d3dbsp.json");
        if (!File.Exists(comMapPath))
        {
            log(string.Format(CultureInfo.CurrentCulture, "WARNING: Converted com_map JSON is missing; directional sunlight was not adjusted for {0}.", mapName));
            return;
        }

        JsonNode? parsed = JsonNode.Parse(File.ReadAllText(comMapPath));
        if (parsed is not JsonObject comMap || comMap["primaryLights"] is not JsonArray primaryLights)
        {
            throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture, "Converted com_map JSON has no primaryLights array: {0}", comMapPath));
        }

        int setLights = 0;
        bool changed = false;
        foreach (JsonNode? lightNode in primaryLights)
        {
            if (lightNode is not JsonObject light ||
                light["type"] is not JsonValue typeValue ||
                !typeValue.TryGetValue<int>(out int lightType))
            {
                throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture, "Converted com_map JSON contains an invalid primary light: {0}", comMapPath));
            }

            if (lightType != 1)
            {
                continue;
            }

            JsonNode? intensityNode = light["intensity"];
            if (intensityNode is null ||
                !double.TryParse(
                    intensityNode.ToJsonString(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out double intensity) ||
                double.IsNaN(intensity) ||
                double.IsInfinity(intensity))
            {
                throw new InvalidDataException(string.Format(CultureInfo.CurrentCulture, "Converted directional light has an invalid intensity: {0}", comMapPath));
            }

            setLights++;
            if (intensity != targetIntensity)
            {
                light["intensity"] = targetIntensity;
                changed = true;
            }
        }

        if (changed)
        {
            File.WriteAllText(
                comMapPath,
                JsonSerializer.Serialize(comMap, new JsonSerializerOptions { WriteIndented = true }),
                new UTF8Encoding(false));
        }

        log(
            string.Format(CultureInfo.CurrentCulture, 
                "Set {0} converted directional light(s) to {1} for {2}.",
                setLights,
                targetIntensity.ToString("0.###", CultureInfo.InvariantCulture),
                mapName));
    }

    private static bool IsAnimatedRatEntity(string entity)
    {
        if (Regex.IsMatch(
                entity,
                "\"targetname\"\\s*\"animated_rat\"",
                RegexOptions.IgnoreCase))
        {
            return true;
        }

        Match precacheScript = Regex.Match(
            entity,
            "\"precache_script\"\\s*\"([^\"]+)\"",
            RegexOptions.IgnoreCase);
        if (!precacheScript.Success)
        {
            return false;
        }

        string[] scriptParts = precacheScript.Groups[1].Value.Split(
            [' ', '\\', '/'],
            StringSplitOptions.RemoveEmptyEntries);
        return scriptParts.Length == 3 &&
            scriptParts[0].Equals("maps", StringComparison.OrdinalIgnoreCase) &&
            scriptParts[1].Equals("mp", StringComparison.OrdinalIgnoreCase) &&
            scriptParts[2].Equals("_rats", StringComparison.OrdinalIgnoreCase);
    }

    private static int RemoveRatAnimationAssets(string modDirectory)
    {
        string[] animationDirectories = ["xanim", "xanimparts"];
        string[] ratAnimations = Directory.EnumerateFiles(modDirectory, "*", SearchOption.AllDirectories)
            .Where(file =>
                animationDirectories.Contains(
                    Path.GetFileName(Path.GetDirectoryName(file)),
                    StringComparer.OrdinalIgnoreCase) &&
                Path.GetFileNameWithoutExtension(file).StartsWith("h1_mp_rat_", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        foreach (string animation in ratAnimations)
        {
            File.Delete(animation);
        }
        return ratAnimations.Length;
    }

    private static bool IsRatCsvAsset(string line)
    {
        string[] fields = line.Split(',');
        if (fields.Length < 2)
        {
            return false;
        }

        string type = fields[0].Trim();
        string name = fields[^1].Trim().Replace('\\', '/');
        if (type.Equals("xanim", StringComparison.OrdinalIgnoreCase))
        {
            return name.StartsWith("h1_mp_rat_", StringComparison.OrdinalIgnoreCase);
        }

        return (type.Equals("scriptfile", StringComparison.OrdinalIgnoreCase) ||
                type.Equals("rawfile", StringComparison.OrdinalIgnoreCase)) &&
            (name.Equals("maps/mp/_rats", StringComparison.OrdinalIgnoreCase) ||
             name.Equals("maps/mp/_rats.gsc", StringComparison.OrdinalIgnoreCase));
    }

    private static void StageMapEntitySidecar(string mapName, string modDirectory, Action<string> log)
    {
        string mapDirectory = mapName.StartsWith("mp_", StringComparison.OrdinalIgnoreCase)
            ? Path.Combine("maps", "mp")
            : "maps";
        string sidecarName = mapName + ".d3dbsp.ents";
        string source = Path.Combine(modDirectory, "map_ents", mapDirectory, sidecarName);
        string destination = Path.Combine(modDirectory, mapDirectory, sidecarName);
        if (!File.Exists(source))
        {
            throw new FileNotFoundException(
                string.Format(CultureInfo.CurrentCulture, "Converted map-entity sidecar is missing; generatecsv requires it: {0}", source),
                source);
        }

        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        File.Copy(source, destination, true);
        log(string.Format(CultureInfo.CurrentCulture, 
            "Staged map-entity sidecar for generatecsv: {0}",
            Path.GetRelativePath(modDirectory, destination)));
    }

    private static void AddSharedAssetsSearchPath(string sourceCsv, string sharedAssetsPath, Action<string> log)
    {
        if (!Directory.Exists(sharedAssetsPath) ||
            !Directory.EnumerateDirectories(sharedAssetsPath).Any())
        {
            return;
        }
        if (sharedAssetsPath.Contains(','))
        {
            throw new IOException(string.Format(CultureInfo.CurrentCulture, "The shared asset path cannot be represented in the generated CSV because it contains a comma: {0}", sharedAssetsPath));
        }

        string directive = "addpaths," + Path.GetFullPath(sharedAssetsPath);
        if (File.ReadLines(sourceCsv).Any(line => string.Equals(line, directive, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        string contents = File.ReadAllText(sourceCsv);
        File.WriteAllText(sourceCsv, directive + Environment.NewLine + contents, new UTF8Encoding(false));
        log(string.Format(CultureInfo.CurrentCulture, "Added shared asset search path: {0}", sharedAssetsPath));
    }

    private static void EnsureExists(string path, string error)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(error, path);
        }
    }
}

internal static class H1WeaponCatalog
{
    private static readonly (string Weapon, string SourceZone)[] Entries =
    [
        ("h1_ak47_mp", "common_mp"),
        ("h1_ak74u_mp", "common_mp"),
        ("h1_aprast_mp", "patch_common_mp"),
        ("h1_aprpst_mp", "patch_common_mp"),
        ("h1_aprsmg_mp", "patch_common_mp"),
        ("h1_augast_mp", "patch_common_mp"),
        ("h1_augpst_mp", "patch_common_mp"),
        ("h1_augsmg_mp", "patch_common_mp"),
        ("h1_barrett_mp", "common_mp"),
        ("h1_beretta_mp", "common_mp"),
        ("h1_c4_mp", "common_mp"),
        ("h1_claymore_mp", "common_mp"),
        ("h1_colt45_mp", "common_mp"),
        ("h1_coltanaconda_mp", "common_mp"),
        ("h1_concussiongrenade_mp", "common_mp"),
        ("h1_deserteagle_mp", "common_mp"),
        ("h1_deserteagle55_mp", "common_mp"),
        ("h1_dragunov_mp", "common_mp"),
        ("h1_fal_mp", "common_mp"),
        ("h1_feblmg_mp", "patch_common_mp"),
        ("h1_febsmg_mp", "patch_common_mp"),
        ("h1_febsnp_mp", "patch_common_mp"),
        ("h1_flashgrenade_mp", "common_mp"),
        ("h1_fraggrenade_mp", "common_mp"),
        ("h1_fraggrenadeshort_mp", "common_mp"),
        ("h1_g3_mp", "common_mp"),
        ("h1_g36c_mp", "common_mp"),
        ("h1_galil_mp", "common_mp"),
        ("h1_janpst_mp", "patch_common_mp"),
        ("h1_junlmg_mp", "patch_common_mp"),
        ("h1_junsho_mp", "patch_common_mp"),
        ("h1_junsnp_mp", "patch_common_mp"),
        ("h1_kam12_mp", "patch_common_mp"),
        ("h1_m1014_mp", "common_mp"),
        ("h1_m14_mp", "common_mp"),
        ("h1_m16_mp", "common_mp"),
        ("h1_m21_mp", "common_mp"),
        ("h1_m240_mp", "common_mp"),
        ("h1_m4_mp", "common_mp"),
        ("h1_m40a3_mp", "common_mp"),
        ("h1_m60e4_mp", "common_mp"),
        ("h1_mac10_mp", "common_mp"),
        ("h1_meleeapr1_mp", "patch_common_mp"),
        ("h1_meleeapr2_mp", "patch_common_mp"),
        ("h1_meleeapr3_mp", "patch_common_mp"),
        ("h1_meleeapr4_mp", "patch_common_mp"),
        ("h1_meleeaug1_mp", "patch_common_mp"),
        ("h1_meleeaug2_mp", "patch_common_mp"),
        ("h1_meleeaug3_mp", "patch_common_mp"),
        ("h1_meleeaug4_mp", "patch_common_mp"),
        ("h1_meleebayonet_mp", "patch_common_mp"),
        ("h1_meleeblade_mp", "patch_common_mp"),
        ("h1_meleebottle_mp", "patch_common_mp"),
        ("h1_meleefeb1_mp", "patch_common_mp"),
        ("h1_meleefeb2_mp", "patch_common_mp"),
        ("h1_meleefeb3_mp", "patch_common_mp"),
        ("h1_meleefeb4_mp", "patch_common_mp"),
        ("h1_meleefeb5_mp", "patch_common_mp"),
        ("h1_meleefuture1_mp", "patch_common_mp"),
        ("h1_meleefuture2_mp", "patch_common_mp"),
        ("h1_meleegladius_mp", "patch_common_mp"),
        ("h1_meleehatchet_mp", "patch_common_mp"),
        ("h1_meleeicepick_mp", "patch_common_mp"),
        ("h1_meleejun1_mp", "patch_common_mp"),
        ("h1_meleejun2_mp", "patch_common_mp"),
        ("h1_meleejun3_mp", "patch_common_mp"),
        ("h1_meleejun4_mp", "patch_common_mp"),
        ("h1_meleejun5_mp", "patch_common_mp"),
        ("h1_meleejun6_mp", "patch_common_mp"),
        ("h1_meleepaddle_mp", "patch_common_mp"),
        ("h1_meleeshovel_mp", "common_mp"),
        ("h1_meleesickle_mp", "patch_common_mp"),
        ("h1_mp44_mp", "common_mp"),
        ("h1_mp5_mp", "common_mp"),
        ("h1_p90_mp", "common_mp"),
        ("h1_pp2000_mp", "common_mp"),
        ("h1_remington700_mp", "common_mp"),
        ("h1_rpd_mp", "common_mp"),
        ("h1_rpg_mp", "common_mp"),
        ("h1_saw_mp", "common_mp"),
        ("h1_skorpion_mp", "common_mp"),
        ("h1_smokegrenade_mp", "common_mp"),
        ("h1_striker_mp", "common_mp"),
        ("h1_usp_mp", "common_mp"),
        ("h1_uzi_mp", "common_mp"),
        ("h1_vssvintorez_mp", "common_mp"),
        ("h1_winchester1200_mp", "common_mp"),
        ("h1_xmlar_mp", "patch_common_mp")
    ];

    public static IReadOnlyList<string> Weapons { get; } =
        Entries.Select(entry => entry.Weapon).ToArray();

    public static IReadOnlyDictionary<string, string> SourceZones { get; } =
        Entries.ToDictionary(entry => entry.Weapon, entry => entry.SourceZone, StringComparer.OrdinalIgnoreCase);
}

internal sealed class WeaponPackBuild(
    string toolPath,
    string h1Path,
    string s2Path,
    string workPath,
    string zoneName,
    int threads,
    Action<string> log)
{
    private static readonly IReadOnlyDictionary<string, string> WeaponSourceZones = H1WeaponCatalog.SourceZones;

    public async Task<string> RunAsync(string[] weapons, CancellationToken cancellationToken)
    {
        string dumpRoot = Path.Combine(workPath, "dump");
        string dumpAssets = Path.Combine(dumpRoot, "assets");
        string dumpWeaponModels = Path.Combine(dumpRoot, "weapon_models");
        string modDirectory = Path.Combine(workPath, "zonetool", zoneName);
        string sourceDirectory = Path.Combine(workPath, "zone_source");
        string sourceCsv = Path.Combine(sourceDirectory, zoneName + ".csv");

        Directory.CreateDirectory(dumpRoot);
        Directory.CreateDirectory(dumpAssets);
        Directory.CreateDirectory(dumpWeaponModels);
        Directory.CreateDirectory(modDirectory);
        Directory.CreateDirectory(sourceDirectory);

        var supplementalModelCsvs = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        var modelZoneCsvs = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
        foreach (string weapon in weapons)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (!WeaponSourceZones.TryGetValue(weapon, out string? sourceZone) || sourceZone is null)
            {
                throw new InvalidOperationException(string.Format(CultureInfo.CurrentCulture, "No H1 source zone is configured for {0}. Add it to WeaponSourceZones based on h1_asset_listing.", weapon));
            }

            log(string.Format(CultureInfo.CurrentCulture, "Dumping weapon definition: {0} from {1}...", weapon, sourceZone));
            await RunZoneToolAsync(
                cancellationToken,
                "-game", "h1", "-path", h1Path, "-target_path", s2Path, "-threads", threads.ToString(),
                "dumpasset", "weapon", weapon, sourceZone, "--target", "s2");

            string assetSourceCsv = FindZoneCsv(dumpRoot, sourceZone);
            EnsureExists(assetSourceCsv, string.Format(CultureInfo.CurrentCulture, "ZoneTool did not generate {0}.csv for {1}.", sourceZone, weapon));
            EnsureExists(
                Path.Combine(dumpAssets, "weapons", weapon + ".json"),
                string.Format(CultureInfo.CurrentCulture, "ZoneTool did not convert the weapon definition for {0}.", weapon));
            File.Copy(assetSourceCsv, Path.Combine(dumpWeaponModels, sourceZone + "_" + weapon[3..^3] + ".csv"), true);
            supplementalModelCsvs[weapon] = [];
            modelZoneCsvs[weapon] = [];
        }

        foreach (string weapon in weapons)
        {
            string shortName = weapon[3..^3];
            foreach (string kind in new[] { "vm", "wm" })
            {
                string zone = $"mp_{kind}_{shortName}_base_tr";
                cancellationToken.ThrowIfCancellationRequested();
                string zoneFastFile = Path.Combine(h1Path, "zone", zone + ".ff");
                if (!File.Exists(zoneFastFile))
                {
                    log(string.Format(CultureInfo.CurrentCulture, "No dedicated model zone for {0}: {1}. Using assets from its weapon definition.", weapon, zone));
                    continue;
                }

                log(string.Format(CultureInfo.CurrentCulture, "Dumping model zone: {0}", zone));
                await RunZoneToolAsync(
                    cancellationToken,
                    "-game", "h1", "-path", h1Path, "-target_path", s2Path, "-threads", threads.ToString(),
                    "dumpzone", zone, "--target", "s2");

                // ZoneTool versions may write the generated CSV at different depths.
                string zoneCsv = FindZoneCsv(dumpRoot, zone);
                EnsureExists(zoneCsv, string.Format(CultureInfo.CurrentCulture, "ZoneTool did not generate the asset list for {0}.", zone));
                log(string.Format(CultureInfo.CurrentCulture, 
                    "Found {0} asset list: {1}",
                    zone,
                    Path.GetRelativePath(workPath, zoneCsv)));
                modelZoneCsvs[weapon].Add(zoneCsv);
            }
        }

        var dumpedSupplementalModels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string weapon in weapons)
        {
            string sourceZone = WeaponSourceZones[weapon];
            string weaponCsv = Path.Combine(dumpWeaponModels, sourceZone + "_" + weapon[3..^3] + ".csv");
            foreach (string model in FindWeaponModels(weaponCsv))
            {
                cancellationToken.ThrowIfCancellationRequested();
                if (HasConvertedXModel(dumpRoot, model) || !dumpedSupplementalModels.Add(model))
                {
                    continue;
                }

                log(string.Format(CultureInfo.CurrentCulture, "Dumping missing weapon model: {0} from {1}...", model, sourceZone));
                await RunZoneToolAsync(
                    cancellationToken,
                    "-game", "h1", "-path", h1Path, "-target_path", s2Path, "-threads", threads.ToString(),
                    "dumpasset", "xmodel", model, sourceZone, "--target", "s2");

                if (!HasConvertedXModel(dumpRoot, model))
                {
                    throw new InvalidOperationException(
                        string.Format(CultureInfo.CurrentCulture, "ZoneTool did not convert referenced weapon model {0} from {1}.", model, sourceZone));
                }

                string modelCsv = FindZoneCsv(dumpRoot, sourceZone);
                EnsureExists(modelCsv, string.Format(CultureInfo.CurrentCulture, "ZoneTool did not generate an asset list for weapon model {0}.", model));
                string modelCsvCopy = Path.Combine(dumpWeaponModels, "supplemental_" + weapon + "_" + model + ".csv");
                File.Copy(modelCsv, modelCsvCopy, true);
                supplementalModelCsvs[weapon].Add(modelCsvCopy);
            }
        }

        log("Collecting converted weapon assets...");
        CopyDumpedAssets(dumpRoot, dumpWeaponModels, modDirectory, log);
        RemoveCsvFiles(modDirectory);

        log("Merging weapon asset lists...");
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var mergedLines = new List<string>();
        foreach (string weapon in weapons)
        {
            string shortName = weapon[3..^3];
            var csvs = new List<string>
            {
                Path.Combine(dumpWeaponModels, WeaponSourceZones[weapon] + "_" + shortName + ".csv")
            };
            csvs.AddRange(modelZoneCsvs[weapon]);
            csvs.AddRange(supplementalModelCsvs[weapon]);
            foreach (string csv in csvs)
            {
                EnsureExists(csv, string.Format(CultureInfo.CurrentCulture, "Missing asset list: {0}", csv));
                foreach (string line in File.ReadLines(csv))
                {
                    if (line.Length > 0 &&
                        !line.StartsWith("rawfile,mp_", StringComparison.OrdinalIgnoreCase) &&
                        seen.Add(line))
                    {
                        mergedLines.Add(line);
                    }
                }
            }
        }
        File.WriteAllLines(sourceCsv, mergedLines, new UTF8Encoding(false));

        log(string.Format(CultureInfo.CurrentCulture, "Building zone {0}...", zoneName));
        await RunZoneToolAsync(
            cancellationToken,
            "-game", "s2", "-path", s2Path, "-no_cache", "-more_memory",
            "buildzone", zoneName);

        log(string.Format(CultureInfo.CurrentCulture, "Verifying zone {0}...", zoneName));
        await RunZoneToolAsync(
            cancellationToken,
            "-game", "s2", "-path", s2Path,
            "verifyzone", zoneName);

        string output = Path.Combine(s2Path, "zone", zoneName + ".ff");
        EnsureExists(output, string.Format(CultureInfo.CurrentCulture, "ZoneTool reported success but the expected fastfile was not created: {0}", output));
        return output;
    }

    private async Task RunZoneToolAsync(CancellationToken cancellationToken, params string[] arguments)
    {
        await ZoneToolProcess.RunAsync(toolPath, workPath, log, cancellationToken, arguments);
    }

    private static string FindZoneCsv(string dumpRoot, string zone)
    {
        // ZoneTool versions/builds can place dumpzone CSVs at different depths.
        // Check the common layouts first, then search the complete dump tree.
        string[] candidates =
        [
            Path.Combine(dumpRoot, zone + ".csv"),
            Path.Combine(dumpRoot, zone, zone + ".csv"),
            Path.Combine(dumpRoot, "assets", zone + ".csv"),
            Path.Combine(dumpRoot, "assets", zone, zone + ".csv"),
            Path.Combine(dumpRoot, zone + ".h1.csv"),
            Path.Combine(dumpRoot, "assets", zone + ".h1.csv")
        ];

        string? found = candidates.FirstOrDefault(File.Exists);
        if (found is not null)
            return found;

        if (!Directory.Exists(dumpRoot))
            return candidates[0];

        found = Directory.EnumerateFiles(dumpRoot, "*.csv", SearchOption.AllDirectories)
            .FirstOrDefault(path =>
                string.Equals(Path.GetFileName(path), zone + ".csv", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(path), zone + ".h1.csv", StringComparison.OrdinalIgnoreCase));

        return found ?? candidates[0];
    }

    private static IEnumerable<string> FindWeaponModels(string assetCsv)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string line in File.ReadLines(assetCsv))
        {
            string[] columns = line.Split(',');
            if (columns.Length < 2 ||
                !string.Equals(columns[0].Trim(), "xmodel", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            string? model = columns
                .Select(column => column.Trim())
                .LastOrDefault(column => column.Length > 0);
            if (model is not null &&
                model.StartsWith("wpn_h1_", StringComparison.OrdinalIgnoreCase) &&
                Regex.IsMatch(model, "^[A-Za-z0-9_]+$") &&
                seen.Add(model))
            {
                yield return model;
            }
        }
    }

    private static bool HasConvertedXModel(string dumpRoot, string model)
    {
        if (!Directory.Exists(dumpRoot))
        {
            return false;
        }

        return Directory.EnumerateFiles(dumpRoot, model + ".*", SearchOption.AllDirectories)
            .Any(path =>
            {
                string? directoryName = Path.GetFileName(Path.GetDirectoryName(path));
                string extension = Path.GetExtension(path);
                return (string.Equals(extension, ".json", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(extension, ".bin", StringComparison.OrdinalIgnoreCase)) &&
                    (string.Equals(directoryName, "xmodel", StringComparison.OrdinalIgnoreCase) ||
                     string.Equals(directoryName, "xmodels", StringComparison.OrdinalIgnoreCase));
            });
    }

    private static void CopyDumpedAssets(
        string dumpRoot,
        string dumpWeaponModels,
        string destination,
        Action<string> log)
    {
        if (!Directory.Exists(dumpRoot))
            throw new DirectoryNotFoundException(string.Format(CultureInfo.CurrentCulture, "ZoneTool dump directory does not exist: {0}", dumpRoot));

        int modelAssetFiles = Directory.Exists(dumpWeaponModels)
            ? Directory.EnumerateFiles(dumpWeaponModels, "*", SearchOption.AllDirectories)
                .Count(file => !string.Equals(Path.GetExtension(file), ".csv", StringComparison.OrdinalIgnoreCase))
            : 0;
        if (modelAssetFiles == 0)
        {
            throw new InvalidOperationException("ZoneTool generated model-zone CSVs but no converted model assets under dump\\weapon_models.");
        }

        int copiedFiles = 0;

        // ZoneTool writes weapon view/world model assets under dump/weapon_models.
        // Copy it too; CSV lists are removed from the staged mod afterward.
        foreach (string directory in Directory.EnumerateDirectories(dumpRoot))
        {
            string[] files = Directory.GetFiles(directory, "*", SearchOption.AllDirectories);
            CopyDirectoryContents(directory, destination);
            int assetFiles = files.Count(file =>
                !string.Equals(Path.GetExtension(file), ".csv", StringComparison.OrdinalIgnoreCase));
            copiedFiles += assetFiles;
            log(string.Format(CultureInfo.CurrentCulture, "Collected {0} asset file(s) from {1}.", assetFiles, Path.GetFileName(directory)));
        }

        // Also collect any files ZoneTool writes directly into dump/.
        foreach (string file in Directory.EnumerateFiles(dumpRoot))
        {
            if (string.Equals(Path.GetExtension(file), ".csv", StringComparison.OrdinalIgnoreCase))
                continue;

            Directory.CreateDirectory(destination);
            File.Copy(file, Path.Combine(destination, Path.GetFileName(file)), true);
            copiedFiles++;
        }

        log(string.Format(CultureInfo.CurrentCulture, "Collected {0} dumped asset file(s) in total.", copiedFiles));
        if (copiedFiles == 0)
        {
            throw new InvalidOperationException("ZoneTool generated no files in the dump directory. The viewmodel/worldmodel assets cannot be packaged. Fuck.");
        }
    }

    private static void EnsureExists(string path, string error)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException(error, path);
        }
    }

    private static void CopyDirectoryContents(string source, string destination)
    {
        foreach (string directory in Directory.EnumerateDirectories(source, "*", SearchOption.AllDirectories))
        {
            Directory.CreateDirectory(Path.Combine(destination, Path.GetRelativePath(source, directory)));
        }
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string target = Path.Combine(destination, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target, true);
        }
    }

    private static void RemoveCsvFiles(string directory)
    {
        foreach (string file in Directory.EnumerateFiles(directory, "*.csv", SearchOption.AllDirectories))
        {
            File.Delete(file);
        }
    }
}

internal static class BakedLightmapScaler
{
    private const int ImageRecordOffset = 6;
    private const int ImageRecordSize = 96;
    private const int Bc4UnormFormatIndex = 13;
    private const int R16G16B16A16FloatFormatIndex = 25;

    private static readonly Regex LightmapNamePattern = new(
        @"^_lightmap\d+_(?:primary|secondary)\.s2Image$",
        RegexOptions.Compiled | RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static bool IsLightmap(string fileName) => LightmapNamePattern.IsMatch(fileName);

    internal static void ScaleFile(string path, double scale)
    {
        if (!double.IsFinite(scale) || scale < 0 || scale > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), "Lightmap scale must be between 0 and 1.");
        }

        string fileName = Path.GetFileName(path);
        bool isPrimary = fileName.Contains("_primary.", StringComparison.OrdinalIgnoreCase);
        bool isSecondary = fileName.Contains("_secondary.", StringComparison.OrdinalIgnoreCase);
        if (!IsLightmap(fileName) || (!isPrimary && !isSecondary))
        {
            throw new ArgumentException("File is not a converted map lightmap.", nameof(path));
        }

        byte[] image = File.ReadAllBytes(path);
        if (image.Length < ImageRecordOffset + ImageRecordSize ||
            image[0] != 8 ||
            image[1] != 1 ||
            BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(2, 4)) != 1)
        {
            throw new InvalidDataException($"Unexpected S2 image dump structure in {fileName}.");
        }

        int formatIndex = BinaryPrimitives.ReadInt32LittleEndian(image.AsSpan(ImageRecordOffset + 72, 4));
        int expectedFormat = isPrimary ? Bc4UnormFormatIndex : R16G16B16A16FloatFormatIndex;
        if (formatIndex != expectedFormat)
        {
            throw new NotSupportedException($"expected image format {expectedFormat}, found {formatIndex}");
        }

        int width = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(ImageRecordOffset + 76, 2));
        int height = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(ImageRecordOffset + 78, 2));
        int depth = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(ImageRecordOffset + 80, 2));
        int elements = BinaryPrimitives.ReadUInt16LittleEndian(image.AsSpan(ImageRecordOffset + 82, 2));
        uint dataLength = BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(ImageRecordOffset + 84, 4));
        int levelCount = image[ImageRecordOffset + 92];
        bool streamed = image[ImageRecordOffset + 94] != 0;
        if (width == 0 || height == 0 || depth != 1 || elements > 1 || levelCount == 0 || streamed)
        {
            throw new NotSupportedException("unsupported dimensions, mip layout, or streamed image");
        }

        long expectedLength = GetPixelDataLength(width, height, levelCount, isPrimary);
        if (expectedLength != dataLength || dataLength > image.Length)
        {
            throw new InvalidDataException($"Unexpected pixel data length in {fileName}.");
        }

        int pixelOffset = image.Length - checked((int)dataLength);
        if (pixelOffset < ImageRecordOffset + ImageRecordSize + 2 ||
            image[pixelOffset - 6] != 8 ||
            image[pixelOffset - 5] != 1 ||
            BinaryPrimitives.ReadUInt32LittleEndian(image.AsSpan(pixelOffset - 4, 4)) != dataLength)
        {
            throw new InvalidDataException($"Could not locate pixel data in {fileName}.");
        }

        if (scale == 1)
        {
            return;
        }

        Span<byte> pixels = image.AsSpan(pixelOffset, checked((int)dataLength));
        if (isPrimary)
        {
            ScaleBc4Pixels(pixels, width, height, levelCount, scale);
        }
        else
        {
            ScaleFloatPixels(pixels, width, height, levelCount, scale);
        }

        File.WriteAllBytes(path, image);
    }

    private static long GetPixelDataLength(int width, int height, int levelCount, bool bc4)
    {
        long total = 0;
        for (int level = 0; level < levelCount; level++)
        {
            total += bc4
                ? (long)((width + 3) / 4) * ((height + 3) / 4) * 8
                : (long)width * height * 8;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
        return total;
    }

    private static void ScaleFloatPixels(Span<byte> pixels, int width, int height, int levelCount, double scale)
    {
        int offset = 0;
        float factor = (float)scale;
        for (int level = 0; level < levelCount; level++)
        {
            int pixelCount = checked(width * height);
            for (int pixel = 0; pixel < pixelCount; pixel++)
            {
                int channelOffset = offset + pixel * 8;
                for (int channel = 0; channel < 4; channel++)
                {
                    int componentOffset = channelOffset + channel * 2;
                    ushort bits = BinaryPrimitives.ReadUInt16LittleEndian(pixels.Slice(componentOffset, 2));
                    Half value = BitConverter.UInt16BitsToHalf(bits);
                    float component = (float)value;
                    if (float.IsFinite(component))
                    {
                        Half scaled = (Half)(component * factor);
                        BinaryPrimitives.WriteUInt16LittleEndian(
                            pixels.Slice(componentOffset, 2),
                            BitConverter.HalfToUInt16Bits(scaled));
                    }
                }
            }

            offset += pixelCount * 8;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
    }

    private static void ScaleBc4Pixels(Span<byte> pixels, int width, int height, int levelCount, double scale)
    {
        int offset = 0;
        for (int level = 0; level < levelCount; level++)
        {
            int blocksWide = (width + 3) / 4;
            int blocksHigh = (height + 3) / 4;
            for (int blockY = 0; blockY < blocksHigh; blockY++)
            {
                for (int blockX = 0; blockX < blocksWide; blockX++)
                {
                    Span<byte> block = pixels.Slice(offset + (blockY * blocksWide + blockX) * 8, 8);
                    byte endpoint0 = block[0];
                    byte endpoint1 = block[1];
                    byte scaled0 = ScaleByte(endpoint0, scale);
                    byte scaled1 = ScaleByte(endpoint1, scale);
                    if (endpoint0 <= endpoint1 || scaled0 <= scaled1)
                    {
                        ScaleBc4Block(block, scale);
                    }
                    else
                    {
                        block[0] = scaled0;
                        block[1] = scaled1;
                    }
                }
            }

            offset += blocksWide * blocksHigh * 8;
            width = Math.Max(1, width / 2);
            height = Math.Max(1, height / 2);
        }
    }

    private static void ScaleBc4Block(Span<byte> block, double scale)
    {
        Span<byte> palette = stackalloc byte[8];
        Span<byte> texels = stackalloc byte[16];
        BuildBc4Palette(block[0], block[1], palette);

        ulong selectors = ReadBc4Selectors(block);
        for (int texel = 0; texel < texels.Length; texel++)
        {
            int selector = (int)((selectors >> (texel * 3)) & 7);
            texels[texel] = ScaleByte(palette[selector], scale);
        }

        EncodeBc4Block(block, texels);
    }

    private static void EncodeBc4Block(Span<byte> block, ReadOnlySpan<byte> texels)
    {
        byte minimum = byte.MaxValue;
        byte maximum = byte.MinValue;
        foreach (byte value in texels)
        {
            minimum = Math.Min(minimum, value);
            maximum = Math.Max(maximum, value);
        }

        block[0] = maximum;
        block[1] = minimum;
        Span<byte> palette = stackalloc byte[8];
        BuildBc4Palette(maximum, minimum, palette);

        ulong selectors = 0;
        for (int texel = 0; texel < texels.Length; texel++)
        {
            int bestSelector = 0;
            int bestDifference = int.MaxValue;
            for (int selector = 0; selector < palette.Length; selector++)
            {
                int difference = Math.Abs(texels[texel] - palette[selector]);
                if (difference < bestDifference)
                {
                    bestDifference = difference;
                    bestSelector = selector;
                }
            }
            selectors |= (ulong)bestSelector << (texel * 3);
        }
        WriteBc4Selectors(block, selectors);
    }

    private static void BuildBc4Palette(byte endpoint0, byte endpoint1, Span<byte> palette)
    {
        palette[0] = endpoint0;
        palette[1] = endpoint1;
        if (endpoint0 > endpoint1)
        {
            for (int index = 2; index < 8; index++)
            {
                palette[index] = (byte)(((8 - index) * endpoint0 + (index - 1) * endpoint1) / 7);
            }
        }
        else
        {
            for (int index = 2; index < 6; index++)
            {
                palette[index] = (byte)(((6 - index) * endpoint0 + (index - 1) * endpoint1) / 5);
            }
            palette[6] = 0;
            palette[7] = byte.MaxValue;
        }
    }

    private static ulong ReadBc4Selectors(ReadOnlySpan<byte> block)
    {
        ulong selectors = 0;
        for (int index = 0; index < 6; index++)
        {
            selectors |= (ulong)block[index + 2] << (index * 8);
        }
        return selectors;
    }

    private static void WriteBc4Selectors(Span<byte> block, ulong selectors)
    {
        for (int index = 0; index < 6; index++)
        {
            block[index + 2] = (byte)(selectors >> (index * 8));
        }
    }

    private static byte ScaleByte(byte value, double scale) =>
        (byte)Math.Clamp(Math.Round(value * scale, MidpointRounding.AwayFromZero), 0, byte.MaxValue);
}
