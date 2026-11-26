using System.ComponentModel;
using System.Diagnostics;
using System.Drawing.Imaging;
using System.Media;
using System.Runtime.InteropServices;

namespace AMOS.WinForms;

internal sealed class MainForm : Form
{
    private static readonly Color[] TribeColors =
    [
        Color.Red, Color.Lime, Color.Blue, Color.Magenta,
        Color.Yellow, Color.Cyan, Color.FromArgb(255, 127, 0),
        Color.FromArgb(0, 127, 255)
    ];

    private static readonly string[] TribeNames =
        ["RED", "GREEN", "BLUE", "MAGENTA", "YELLOW", "CYAN", "ORANGE", "TURQUOISE"];

    private readonly Simulation simulation = new();
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 100 };
    private readonly SoundPlayer startSound = new(Path.Combine(AppContext.BaseDirectory, "start.wav"));
    private readonly SoundPlayer deathSound = new(Path.Combine(AppContext.BaseDirectory, "death.wav"));
    private readonly SoundPlayer totalDeathSound = new(Path.Combine(AppContext.BaseDirectory, "totaldeath.wav"));
    private readonly Dictionary<int, ToolStripMenuItem> tribeMenuItems = [];
    private readonly Dictionary<MigrationStrategy, ToolStripMenuItem> migrationMenuItems = [];
    private readonly Dictionary<int, ToolStripMenuItem> speedMenuItems = [];
    private readonly Dictionary<int, ToolStripMenuItem> unitsMenuItems = [];
    private readonly Dictionary<int, ToolStripMenuItem> birthFoodMenuItems = [];
    private readonly Dictionary<string, ToolStripMenuItem> toggleMenuItems = [];
    private int unitsPerFrame = 1;
    private int speed = 100;
    private bool isRunning = true;
    private bool useSystemSoundCues;
    private bool playedStartSound;

    public MainForm()
    {
        Text = "A-MOS - Intrafoundation.com - v15";
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1280, 720);
        MinimumSize = new Size(1280, 720);
        BackColor = SystemColors.Window;
        DoubleBuffered = true;
        KeyPreview = true;
        Font = new Font("Segoe UI", 9F);
        Icon = new Icon(Path.Combine(AppContext.BaseDirectory, "AMOS.ICO"));

        BuildMenu();
        timer.Tick += OnTimerTick;
        timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        e.Graphics.Clear(BackColor);
        e.Graphics.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

        using var tribes = CreateBitmap(Simulation.Width, Simulation.Height, (y, x) =>
        {
            var tribe = simulation.World[y, x].Tribe;
            return tribe < Simulation.NoTribe ? TribeColors[tribe] : Color.Black;
        });
        using var resources = CreateBitmap(Simulation.Width, Simulation.Height, (y, x) =>
        {
            var value = simulation.World[y, x].Resources * 16;
            return Color.FromArgb(value, value, value);
        });
        using var food = CreateBitmap(Simulation.Width, Simulation.Height, (y, x) =>
        {
            var value = simulation.World[y, x].Food * 16;
            return Color.FromArgb(value, value, value);
        });
        using var composite = CreateCompositeBitmap();
        using var centers = CreateCenterBitmap();
        using var paths = CreateBitmap(Simulation.Width, Simulation.Height, (y, x) =>
            PathColor(simulation.World[y, x].Direction));

        var contentTop = MainMenuStrip?.Bottom ?? 0;
        var statisticsLeft = ClientSize.Width * 2 / 3;
        var textHeight = Font.GetHeight(e.Graphics);
        var gap = Math.Max(8f, textHeight * 0.75f);
        var margin = gap;
        var grid = new RectangleF(
            margin,
            contentTop + margin,
            statisticsLeft - margin * 2,
            ClientSize.Height - contentTop - margin * 2);
        var cellWidth = (grid.Width - gap * 2) / 3;
        var cellHeight = (grid.Height - gap * 2) / 3;
        var secondColumn = grid.Left + cellWidth + gap;
        var thirdColumn = secondColumn + cellWidth + gap;
        var secondRow = grid.Top + cellHeight + gap;
        var thirdRow = secondRow + cellHeight + gap;

        DrawPanel(e.Graphics, tribes, "Tribes",
            new RectangleF(grid.Left, grid.Top, cellWidth, cellHeight));
        DrawPanel(e.Graphics, resources, "Resources (Nonrenewing)",
            new RectangleF(secondColumn, grid.Top, cellWidth, cellHeight));
        DrawPanel(e.Graphics, food, "Food (Renewing)",
            new RectangleF(thirdColumn, grid.Top, cellWidth, cellHeight));

        DrawPanel(e.Graphics, composite, "Composite View",
            new RectangleF(grid.Left, secondRow, cellWidth * 2 + gap, cellHeight * 2 + gap));
        DrawPanel(e.Graphics, centers, "Center of Population",
            new RectangleF(thirdColumn, secondRow, cellWidth, cellHeight));
        DrawPanel(e.Graphics, paths, "Direction / Path",
            new RectangleF(thirdColumn, thirdRow, cellWidth, cellHeight));
        DrawStatistics(e.Graphics, statisticsLeft, contentTop);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        timer.Stop();
        timer.Dispose();
        startSound.Dispose();
        deathSound.Dispose();
        totalDeathSound.Dispose();
        base.OnFormClosed(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        var numericKey = (int)keyData - (int)Keys.D0;
        if ((int)keyData >= (int)Keys.D1 && (int)keyData <= (int)Keys.D8)
        {
            simulation.NumberOfTribes = numericKey;
            ResetSimulation();
            return true;
        }

        switch (keyData)
        {
            case Keys.Back:
                ResetSimulation();
                return true;
            case Keys.Pause:
                isRunning = false;
                Invalidate();
                return true;
            case Keys.Home:
                simulation.SuperFortune();
                Invalidate();
                return true;
            case Keys.Space:
                isRunning = true;
                Invalidate();
                return true;
            case Keys.Scroll:
                simulation.Wraparound = true;
                UpdateChecks();
                Invalidate();
                return true;
            case Keys.Alt | Keys.Scroll:
                simulation.Wraparound = false;
                UpdateChecks();
                Invalidate();
                return true;
            case Keys.W:
                simulation.AllowWar = true;
                break;
            case Keys.Alt | Keys.W:
                simulation.AllowWar = false;
                break;
            case Keys.R:
                simulation.AllowRebellion = true;
                break;
            case Keys.Alt | Keys.R:
                simulation.AllowRebellion = false;
                break;
            case Keys.C:
                simulation.AllowCities = true;
                break;
            case Keys.Alt | Keys.C:
                simulation.AllowCities = false;
                break;
            case Keys.X:
                simulation.AllowCarrying = true;
                break;
            case Keys.Alt | Keys.X:
                simulation.AllowCarrying = false;
                break;
            case Keys.L:
                simulation.AllowWastelands = true;
                break;
            case Keys.Alt | Keys.L:
                simulation.AllowWastelands = false;
                break;
            default:
                return base.ProcessCmdKey(ref msg, keyData);
        }

        UpdateChecks();
        Invalidate();
        return true;
    }

    private void BuildMenu()
    {
        var menu = new MenuStrip();
        var app = new ToolStripMenuItem("&App");
        AddItem(app, "E&xit", Close);

        var controls = new ToolStripMenuItem("&Controls");
        AddItem(controls, "Reset", ResetSimulation);
        controls.DropDownItems.Add(new ToolStripSeparator());
        AddItem(controls, "Pause", () => isRunning = false);
        AddItem(controls, "Resume", () => isRunning = true);

        var speedMenu = new ToolStripMenuItem("Speed");
        foreach (var (milliseconds, label) in new[]
                 {
                     (1, "1 ms"), (10, "10 ms"), (50, "50 ms"), (100, "100 ms"),
                     (500, "0.5 seconds"), (1000, "1 second"), (10000, "10 seconds")
                 })
        {
            var item = AddItem(speedMenu, label, () => SetSpeed(milliseconds));
            speedMenuItems[milliseconds] = item;
        }
        controls.DropDownItems.Add(speedMenu);

        var unitsMenu = new ToolStripMenuItem("Units Per Frame");
        foreach (var count in new[] { 1, 10, 100 })
        {
            var item = AddItem(unitsMenu, count.ToString(), () => SetUnits(count));
            unitsMenuItems[count] = item;
        }
        controls.DropDownItems.Add(unitsMenu);

        var options = new ToolStripMenuItem("&Options");
        var tribesMenu = new ToolStripMenuItem("Number of Tribes");
        for (var count = 1; count <= Simulation.NoTribe; count++)
        {
            var tribeCount = count;
            var item = AddItem(tribesMenu, $"{NumberWord(count)}\t{count}", () =>
            {
                simulation.NumberOfTribes = tribeCount;
                ResetSimulation();
            });
            tribeMenuItems[count] = item;
        }
        options.DropDownItems.Add(tribesMenu);
        options.DropDownItems.Add(new ToolStripSeparator());

        var migrationMenu = new ToolStripMenuItem("Migration");
        var migrationShortcuts = new Dictionary<MigrationStrategy, Keys>
        {
            [MigrationStrategy.None] = Keys.Control | Keys.N,
            [MigrationStrategy.Inward] = Keys.Control | Keys.I,
            [MigrationStrategy.Outward] = Keys.Control | Keys.O,
            [MigrationStrategy.Aggression] = Keys.Control | Keys.A,
            [MigrationStrategy.Center] = Keys.Control | Keys.C,
            [MigrationStrategy.HelterSkelter] = Keys.Control | Keys.H,
            [MigrationStrategy.OffPath] = Keys.Control | Keys.L,
            [MigrationStrategy.Path] = Keys.Control | Keys.P,
            [MigrationStrategy.Food] = Keys.Control | Keys.F
        };
        foreach (var strategy in Enum.GetValues<MigrationStrategy>())
        {
            var current = strategy;
            var label = strategy switch
            {
                MigrationStrategy.None => "No Collective Strategy",
                MigrationStrategy.HelterSkelter => "Helter Skelter (global round-robin)",
                MigrationStrategy.OffPath => "Off Path (local round-robin)",
                MigrationStrategy.YourRoutine1 => "Your Routine 1",
                MigrationStrategy.YourRoutine2 => "Your Routine 2",
                _ => strategy.ToString()
            };
            var item = AddItem(migrationMenu, label, () =>
            {
                simulation.Migration = current;
                UpdateChecks();
                Invalidate();
            }, migrationShortcuts.GetValueOrDefault(strategy));
            migrationMenuItems[strategy] = item;
        }
        options.DropDownItems.Add(migrationMenu);

        var birthFoodMenu = new ToolStripMenuItem("Birth Food");
        foreach (var (value, label) in new[]
                 {
                     (1, "Constant Birth (1)"), (4, "Low (4)"), (8, "Moderate (8)"),
                     (12, "High (12)"), (15, "No Births (15)")
                 })
        {
            var birthFood = value;
            var item = AddItem(birthFoodMenu, label, () =>
            {
                simulation.BirthFood = birthFood;
                UpdateChecks();
                Invalidate();
            });
            birthFoodMenuItems[value] = item;
        }
        options.DropDownItems.Add(birthFoodMenu);
        options.DropDownItems.Add(new ToolStripSeparator());

        var soundCues = new ToolStripMenuItem("Use System Sound Cues")
        {
            CheckOnClick = true
        };
        soundCues.CheckedChanged += (_, _) => useSystemSoundCues = soundCues.Checked;
        options.DropDownItems.Add(soundCues);

        var acts = new ToolStripMenuItem("&Acts of God");
        AddItem(acts, "Disaster", () =>
        {
            simulation.Disaster();
            Invalidate();
        }, Keys.Delete);
        AddItem(acts, "Fortune", () =>
        {
            simulation.Fortune();
            Invalidate();
        }, Keys.Insert);
        AddItem(acts, "Super Fortune", () =>
        {
            simulation.SuperFortune();
            Invalidate();
        });

        var toggles = new ToolStripMenuItem("&Toggles");
        AddTogglePair(toggles, "Wrap Around", "Wrap Off", "Wrap On",
            () => simulation.Wraparound, value => simulation.Wraparound = value);
        AddTogglePair(toggles, "War", "Off", "On",
            () => simulation.AllowWar, value => simulation.AllowWar = value);
        AddTogglePair(toggles, "Rebellion", "Off", "On",
            () => simulation.AllowRebellion, value => simulation.AllowRebellion = value);
        AddTogglePair(toggles, "Cities", "Off", "On",
            () => simulation.AllowCities, value => simulation.AllowCities = value);
        AddTogglePair(toggles, "Carrying", "Off", "On",
            () => simulation.AllowCarrying, value => simulation.AllowCarrying = value);
        AddTogglePair(toggles, "Wastelands", "Off", "On",
            () => simulation.AllowWastelands, value => simulation.AllowWastelands = value);

        var help = new ToolStripMenuItem("&Help");
        AddItem(help, "&Readme.md", OpenReadme);
        help.DropDownItems.Add(new ToolStripSeparator());
        AddItem(help, "&About ...", ShowAbout, Keys.Alt | Keys.OemQuestion);

        menu.Items.AddRange([app, controls, options, acts, toggles, help]);
        MainMenuStrip = menu;
        Controls.Add(menu);
        UpdateChecks();
    }

    private ToolStripMenuItem AddItem(
        ToolStripMenuItem parent,
        string text,
        Action action,
        Keys shortcut = Keys.None)
    {
        var item = new ToolStripMenuItem(text);
        if (shortcut != Keys.None)
            item.ShortcutKeys = shortcut;
        item.Click += (_, _) => action();
        parent.DropDownItems.Add(item);
        return item;
    }

    private void AddTogglePair(
        ToolStripMenuItem parent,
        string name,
        string offText,
        string onText,
        Func<bool> getValue,
        Action<bool> setValue)
    {
        var menu = new ToolStripMenuItem(name);
        var off = AddItem(menu, offText, () => SetToggle(false));
        var on = AddItem(menu, onText, () => SetToggle(true));
        toggleMenuItems[name + " Off"] = off;
        toggleMenuItems[name + " On"] = on;
        parent.DropDownItems.Add(menu);

        void SetToggle(bool value)
        {
            setValue(value);
            UpdateChecks();
            Invalidate();
        }

        off.Checked = !getValue();
        on.Checked = getValue();
    }

    private void SetSpeed(int milliseconds)
    {
        speed = milliseconds;
        timer.Interval = milliseconds;
        UpdateChecks();
        Invalidate();
    }

    private void SetUnits(int count)
    {
        unitsPerFrame = count;
        UpdateChecks();
    }

    private void ResetSimulation()
    {
        simulation.Reset();
        simulation.NextGeneration();
        isRunning = true;
        playedStartSound = false;
        Invalidate();
    }

    private void UpdateChecks()
    {
        SetRadioChecks(tribeMenuItems, simulation.NumberOfTribes);
        SetRadioChecks(migrationMenuItems, simulation.Migration);
        SetRadioChecks(speedMenuItems, speed);
        SetRadioChecks(unitsMenuItems, unitsPerFrame);
        SetRadioChecks(birthFoodMenuItems, simulation.BirthFood);
        SetToggleChecks("Wrap Around", simulation.Wraparound);
        SetToggleChecks("War", simulation.AllowWar);
        SetToggleChecks("Rebellion", simulation.AllowRebellion);
        SetToggleChecks("Cities", simulation.AllowCities);
        SetToggleChecks("Carrying", simulation.AllowCarrying);
        SetToggleChecks("Wastelands", simulation.AllowWastelands);
    }

    private static void SetRadioChecks<TKey>(
        IReadOnlyDictionary<TKey, ToolStripMenuItem> items,
        TKey selected) where TKey : notnull
    {
        foreach (var (key, item) in items)
            item.Checked = EqualityComparer<TKey>.Default.Equals(key, selected);
    }

    private void SetToggleChecks(string name, bool enabled)
    {
        toggleMenuItems[name + " Off"].Checked = !enabled;
        toggleMenuItems[name + " On"].Checked = enabled;
    }

    private void OnTimerTick(object? sender, EventArgs e)
    {
        if (isRunning)
        {
            for (var unit = 0; unit < unitsPerFrame; unit++)
                simulation.NextGeneration();

            if (!playedStartSound && simulation.Generation >= 1)
            {
                PlayCue(startSound, SystemSounds.Question);
                playedStartSound = true;
            }

            ProcessDeathEvents();
            Invalidate();
        }
    }

    private void ProcessDeathEvents()
    {
        var hasDeath = false;
        for (var tribe = 0; tribe < simulation.NumberOfTribes; tribe++)
            hasDeath |= simulation.Tribes[tribe].DeathEvent;
        if (!hasDeath) return;

        var allDead = Enumerable.Range(0, simulation.NumberOfTribes)
            .All(tribe => simulation.Tribes[tribe].Population == 0);
        if (allDead)
        {
            isRunning = false;
            PlayCue(totalDeathSound, SystemSounds.Asterisk);
        }
        else
        {
            PlayCue(deathSound, SystemSounds.Exclamation);
        }

        simulation.ClearDeathEvents();
    }

    private void PlayCue(SoundPlayer sound, SystemSound systemSound)
    {
        if (useSystemSoundCues)
            systemSound.Play();
        else
            sound.Play();
    }

    private void DrawPanel(Graphics graphics, Bitmap bitmap, string title, RectangleF bounds)
    {
        using var brush = new SolidBrush(ForeColor);
        using var format = new StringFormat { Alignment = StringAlignment.Center };
        var textHeight = Font.GetHeight(graphics);
        var textGap = textHeight * 0.35f;
        graphics.DrawString(title, Font, brush,
            new RectangleF(bounds.X, bounds.Y, bounds.Width, textHeight), format);

        var imageBounds = new RectangleF(
            bounds.X,
            bounds.Y + textHeight + textGap,
            bounds.Width,
            bounds.Height - textHeight - textGap);
        var scale = Math.Min(imageBounds.Width / bitmap.Width, imageBounds.Height / bitmap.Height);
        var imageWidth = bitmap.Width * scale;
        var imageHeight = bitmap.Height * scale;
        var image = new RectangleF(
            imageBounds.X + (imageBounds.Width - imageWidth) / 2,
            imageBounds.Y + (imageBounds.Height - imageHeight) / 2,
            imageWidth,
            imageHeight);
        graphics.DrawImage(bitmap, image);
    }

    private Bitmap CreateCompositeBitmap()
    {
        return CreateBitmap(Simulation.Width * 2, Simulation.Height * 2, (y, x) =>
        {
            var cell = simulation.World[y / 2, x / 2];
            var value = (cell.Food * 16 + cell.Resources) & 255;
            return cell.Tribe switch
            {
                0 => Color.FromArgb(value, 0, 0),
                1 => Color.FromArgb(0, value, 0),
                2 => Color.FromArgb(0, 0, value),
                3 => Color.FromArgb(value, 0, value),
                4 => Color.FromArgb(value, value, 0),
                5 => Color.FromArgb(0, value, value),
                6 => Color.FromArgb(value, value >> 1, 0),
                7 => Color.FromArgb(0, value >> 1, value),
                _ => Color.FromArgb(value, value, value)
            };
        });
    }

    private Bitmap CreateCenterBitmap()
    {
        var bitmap = CreateBitmap(Simulation.Width, Simulation.Height, (_, _) => Color.Black);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.FillRectangle(Brushes.Gray, simulation.FoodX - 3, simulation.FoodY - 3, 7, 7);
        for (var tribe = 0; tribe < simulation.NumberOfTribes; tribe++)
        {
            var population = simulation.Tribes[tribe];
            if (population.Population > 0)
                using (var brush = new SolidBrush(TribeColors[tribe]))
                    graphics.FillRectangle(brush, population.MigrationX - 2, population.MigrationY - 2, 5, 5);
        }
        return bitmap;
    }

    private static Bitmap CreateBitmap(int width, int height, Func<int, int, Color> getColor)
    {
        var bitmap = new Bitmap(width, height, PixelFormat.Format32bppArgb);
        var data = bitmap.LockBits(
            new Rectangle(0, 0, width, height),
            ImageLockMode.WriteOnly,
            PixelFormat.Format32bppArgb);
        try
        {
            var pixels = new int[width];
            for (var y = 0; y < height; y++)
            {
                for (var x = 0; x < width; x++)
                    pixels[x] = getColor(y, x).ToArgb();
                Marshal.Copy(pixels, 0, IntPtr.Add(data.Scan0, y * data.Stride), width);
            }
        }
        finally
        {
            bitmap.UnlockBits(data);
        }

        return bitmap;
    }

    private static Color PathColor(int direction) => direction switch
    {
        0 => Color.Red,
        1 => Color.Yellow,
        2 => Color.Lime,
        3 => Color.White,
        4 => Color.Blue,
        5 => Color.FromArgb(0, 128, 255),
        6 => Color.FromArgb(0, 128, 0),
        7 => Color.FromArgb(255, 128, 0),
        _ => Color.Black
    };

    private void DrawStatistics(Graphics graphics, int left, int contentTop)
    {
        using var brush = new SolidBrush(ForeColor);
        var x = left + 16;
        var y = contentTop + 8;
        var width = ClientSize.Width - x - 16;
        var lineHeight = Font.Height + 3;
        void Draw(string text)
        {
            graphics.DrawString(text, Font, brush, new RectangleF(x, y, width, lineHeight * 2));
            y += lineHeight;
        }

        Draw($"Generation: {simulation.Generation:N0}");
        Draw($"Speed: {speed:N0} ms  |  Units per frame: {unitsPerFrame:N0}");
        y += 8;
        Draw($"Births: {simulation.Births:N0}");
        Draw($"Deaths: {simulation.Deaths:N0}");
        Draw($"Fights: {simulation.Fights:N0}");
        Draw($"Starvations: {simulation.Starvations:N0}");
        Draw($"Rebellions: {simulation.Rebellions:N0}");
        Draw($"Cities: {simulation.Cities:N0}");
        Draw($"Migration decisions: {simulation.MigrationDecisions:N0}");
        Draw($"Resources: {simulation.TotalResources:N0}");
        Draw($"Food: {simulation.TotalFood:N0}");
        Draw($"Single children: {simulation.MultipleBirths[1]:N0}");
        Draw($"Twins: {simulation.MultipleBirths[2]:N0}");
        y += 8;
        Draw($"Migration: {simulation.Migration}");
        Draw($"Wraparound: {YesNo(simulation.Wraparound)}");
        Draw($"Allow war: {YesNo(simulation.AllowWar)}");
        Draw($"Allow rebellion: {YesNo(simulation.AllowRebellion)}");
        Draw($"Allow cities: {YesNo(simulation.AllowCities)}");
        Draw($"Allow carrying: {YesNo(simulation.AllowCarrying)}");
        Draw($"Allow wastelands: {YesNo(simulation.AllowWastelands)}");
        Draw($"Birth food: {simulation.BirthFood} (0-15)");
        y += 8;
        for (var tribe = 0; tribe < simulation.NumberOfTribes; tribe++)
            Draw($"Tribe {TribeNames[tribe],-9} [{tribe + 1}] population {simulation.Tribes[tribe].Population:N0}");

        Draw(simulation.NumberOfTribes > 0 && Enumerable.Range(0, simulation.NumberOfTribes)
            .All(tribe => simulation.Tribes[tribe].Population == 0)
            ? "All tribes are extinct. Reset to begin again."
            : isRunning ? "Simulation running" : "Paused");
    }

    private static string YesNo(bool value) => value ? "YES" : "NO";

    private static string NumberWord(int number) => number switch
    {
        1 => "One",
        2 => "Two",
        3 => "Three",
        4 => "Four",
        5 => "Five",
        6 => "Six",
        7 => "Seven",
        8 => "Eight",
        _ => number.ToString()
    };

    private void ShowAbout()
    {
        MessageBox.Show(this,
            "A-MOS Version 15\nA-World Sim\nCopyright (C) 2003, 2004 by Lewis A. Sellers\nIntrafoundation.com\n\n.NET 10 WinForms conversion",
            "About A-MOS",
            MessageBoxButtons.OK,
            MessageBoxIcon.Information);
    }

    private void OpenReadme()
    {
        var readmePath = Path.Combine(AppContext.BaseDirectory, "Readme.md");
        if (!File.Exists(readmePath))
        {
            MessageBox.Show(this,
                $"The help file could not be found:\n{readmePath}",
                "Unable to Open Help",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(readmePath) { UseShellExecute = true });
        }
        catch (Win32Exception exception)
        {
            MessageBox.Show(this,
                $"Windows could not open the help file:\n{exception.Message}",
                "Unable to Open Help",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }
}
