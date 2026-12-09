using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;
using Timer = System.Windows.Forms.Timer;

internal static class WidgetProgram
{
    [STAThread]
    private static void Main()
    {
        bool created;
        using (var instance = new Mutex(false, "WidgetAudio", out created))
        {
            if (!created)
                return;

            WidgetNative.EnablePerMonitorDpi();
            Application.EnableVisualStyles();
            Loc.Load();
            using (var widget = new AudioWidget())
                Application.Run(widget);
        }
    }
}

internal sealed class AudioWidget : Form
{
    private const int LogicalWidth = 340;
    private const int LogicalArrowWidth = 18;
    private const int DefaultDpi = 96;
    private const int WmDpiChanged = 0x02E0;
    private static readonly Size UnboundedText = new Size(int.MaxValue, int.MaxValue);
    private const TextFormatFlags MeasureFlags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
    private const TextFormatFlags DrawFlags = MeasureFlags | TextFormatFlags.VerticalCenter |
        TextFormatFlags.PreserveGraphicsClipping;

    private static readonly Color MainText = Color.FromArgb(240, 242, 246);
    private static readonly Color SecondaryText = Color.FromArgb(181, 190, 203);
    private static readonly Color WarningText = Color.FromArgb(255, 173, 74);
    private static readonly Color DividerColor = Color.FromArgb(58, 64, 75);

    private readonly Timer audioTimer = new Timer { Interval = 1000 };
    private readonly Timer pointerTimer = new Timer { Interval = 15 };
    private readonly Timer statusTimer = new Timer { Interval = 4000 };
    private readonly NoActivateMenu settingsMenu = new NoActivateMenu();
    private readonly NoActivateMenu opacityMenu = new NoActivateMenu();
    private readonly NoActivateMenu languageMenu = new NoActivateMenu();
    private readonly NoActivateMenu deviceMenu = new NoActivateMenu();
    private readonly ToolStripMenuItem startWithWindows = new ToolStripMenuItem();
    private readonly ToolStripMenuItem opacityItem = new ToolStripMenuItem();
    private readonly ToolStripMenuItem languageItem = new ToolStripMenuItem();
    private readonly ToolStripMenuItem quit = new ToolStripMenuItem();
    private readonly NameToolTips toolTips = new NameToolTips();
    private readonly List<Line> lines = new List<Line>();
    private readonly Rectangle[] deviceButtons = new Rectangle[2];
    private readonly int dragButton = SystemInformation.MouseButtonsSwapped ? 2 : 1;

    private Snapshot snapshot;
    private List<Section> view;
    private Font textFont;
    private Font headingFont;
    private Font symbolFont;
    private int dpi = DefaultDpi;
    private int idleOpacity;
    private Rectangle closeButton;
    private Rectangle gearButton;
    private Rectangle divider;
    private Point dragOffset;
    private bool dragging;
    private WidgetAction pressedAction;
    private string statusKey;

    public AudioWidget()
    {
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = Color.FromArgb(28, 31, 37);
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        idleOpacity = WidgetSettings.LoadOpacity();
        UpdateOpacity();

        startWithWindows.Click += delegate
        {
            CloseMenus();
            if (WidgetSettings.SetStartup(!startWithWindows.Checked))
                startWithWindows.Checked = !startWithWindows.Checked;
        };
        opacityItem.DropDown = opacityMenu;
        foreach (int percent in new[] { 100, 80, 65, 50 })
        {
            var choice = new ToolStripMenuItem { Tag = percent };
            choice.Click += delegate
            {
                idleOpacity = percent;
                WidgetSettings.SaveOpacity(percent);
                CloseMenus();
            };
            opacityMenu.Items.Add(choice);
        }

        languageItem.DropDown = languageMenu;
        AddLanguageChoice(Loc.Auto, "Automatic");
        AddLanguageChoice(Loc.English, "English");
        AddLanguageChoice(Loc.French, "French");

        quit.Click += delegate { CloseMenus(); Close(); };
        settingsMenu.Items.Add(startWithWindows);
        settingsMenu.Items.Add(opacityItem);
        settingsMenu.Items.Add(languageItem);
        settingsMenu.Items.Add(quit);
        settingsMenu.VisibleChanged += delegate { UpdateOpacity(); };
        opacityMenu.VisibleChanged += delegate { UpdateOpacity(); };
        languageMenu.VisibleChanged += delegate { UpdateOpacity(); };
        deviceMenu.VisibleChanged += delegate { UpdateOpacity(); };

        UpdateLanguageText();
        snapshot = ReadAudio() ?? new Snapshot();
        view = ViewBuilder.Build(snapshot);
        PositionInitially();
        statusTimer.Tick += delegate { SetStatus(null); };
        pointerTimer.Tick += TrackPointer;
        audioTimer.Tick += RefreshAudio;
        audioTimer.Start();
    }

    protected override bool ShowWithoutActivation { get { return true; } }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams parameters = base.CreateParams;
            parameters.ExStyle |= WidgetNative.WsExNoActivate | WidgetNative.WsExToolWindow;
            return parameters;
        }
    }

    protected override void WndProc(ref Message message)
    {
        if (WidgetNative.IgnoreMouseActivation(ref message))
            return;

        if (message.Msg == WmDpiChanged && textFont != null)
        {
            var suggested = (WidgetNative.Rect)Marshal.PtrToStructure(message.LParam, typeof(WidgetNative.Rect));
            Rectangle bounds = Rectangle.FromLTRB(suggested.Left, suggested.Top, suggested.Right, suggested.Bottom);
            SetDpi((int)(message.WParam.ToInt64() & 0xffff));
            CloseMenus();
            UpdateLayout(bounds.Location);
            if (dragging)
                dragOffset = PointToClient(MousePosition);
            message.Result = IntPtr.Zero;
            return;
        }

        base.WndProc(ref message);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        using (var brush = new SolidBrush(DividerColor))
            e.Graphics.FillRectangle(brush, divider);

        foreach (Line line in lines)
        {
            TextRenderer.DrawText(e.Graphics, line.Text, line.Font, line.Bounds, line.Color, DrawFlags);
            if (!line.WarningBounds.IsEmpty)
                DrawSymbol(e.Graphics, Loc.T("WarningSymbol"), line.WarningBounds, WarningText);
        }

        if (symbolFont != null)
        {
            int arrowWidth = ScalePixel(LogicalArrowWidth);
            foreach (Rectangle button in deviceButtons)
            {
                var arrow = new Rectangle(button.Right - arrowWidth, button.Top, arrowWidth, button.Height);
                DrawSymbol(e.Graphics, Loc.T("DropdownSymbol"), arrow, SecondaryText);
            }
            DrawSymbol(e.Graphics, Loc.T("SettingsSymbol"), gearButton, SecondaryText);
            DrawSymbol(e.Graphics, Loc.T("CloseSymbol"), closeButton, SecondaryText);
        }
        base.OnPaint(e);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        UpdateOpacity();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        UpdateOpacity();
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        UpdateOpacity();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        Cursor = ActionAt(e.Location) == WidgetAction.None ? Cursors.Default : Cursors.Hand;
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        CloseMenus();
        if (e.Button != MouseButtons.Left)
            return;

        pressedAction = ActionAt(e.Location);
        dragging = pressedAction == WidgetAction.None;
        if (dragging)
        {
            dragOffset = e.Location;
            pointerTimer.Start();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button == MouseButtons.Left)
        {
            WidgetAction action = pressedAction;
            pressedAction = WidgetAction.None;
            if (dragging)
            {
                DragTo(PointToScreen(e.Location));
                FinishDrag();
            }
            pointerTimer.Stop();
            if (action == ActionAt(e.Location))
            {
                switch (action)
                {
                    case WidgetAction.Close:
                        Close();
                        break;
                    case WidgetAction.SoundPanel:
                        OpenSoundPanel();
                        break;
                    case WidgetAction.SelectOutput:
                        ShowDeviceMenu(0);
                        break;
                    case WidgetAction.SelectInput:
                        ShowDeviceMenu(1);
                        break;
                }
            }
        }
        else if (e.Button == MouseButtons.Right)
        {
            startWithWindows.Checked = WidgetSettings.StartsWithWindows();
            foreach (ToolStripMenuItem choice in opacityMenu.Items)
                choice.Checked = (int)choice.Tag == idleOpacity;
            opacityMenu.Font = textFont;
            languageMenu.Font = textFont;
            ShowMenu(settingsMenu, e.Location);
        }
    }

    private void AddLanguageChoice(string setting, string labelKey)
    {
        var choice = new ToolStripMenuItem { Name = labelKey, Tag = setting };
        choice.Click += delegate
        {
            CloseMenus();
            Loc.Setting = setting;
            Loc.Save();
            UpdateLanguageText();
            RefreshView(true);
        };
        languageMenu.Items.Add(choice);
    }

    private void UpdateLanguageText()
    {
        Text = Loc.T("WindowTitle");
        startWithWindows.Text = Loc.T("StartWithWindows");
        opacityItem.Text = Loc.T("Opacity");
        languageItem.Text = Loc.T("Language");
        quit.Text = Loc.T("Quit");

        foreach (ToolStripMenuItem choice in opacityMenu.Items)
            choice.Text = Loc.T("Percentage", (int)choice.Tag);

        foreach (ToolStripMenuItem choice in languageMenu.Items)
        {
            choice.Text = Loc.T(choice.Name);
            choice.Checked = (string)choice.Tag == Loc.Setting;
        }
    }

    private WidgetAction ActionAt(Point location)
    {
        if (closeButton.Contains(location))
            return WidgetAction.Close;
        if (gearButton.Contains(location))
            return WidgetAction.SoundPanel;
        if (deviceButtons[0].Contains(location))
            return WidgetAction.SelectOutput;
        if (deviceButtons[1].Contains(location))
            return WidgetAction.SelectInput;
        return WidgetAction.None;
    }

    private void ShowDeviceMenu(int sectionIndex)
    {
        while (deviceMenu.Items.Count > 0)
        {
            ToolStripItem oldItem = deviceMenu.Items[0];
            deviceMenu.Items.RemoveAt(0);
            oldItem.Dispose();
        }

        Section section = view[sectionIndex];
        foreach (Device device in section.Devices)
        {
            var item = new ToolStripMenuItem(device.Name.Replace("&", "&&"))
            {
                Checked = string.Equals(device.Id, section.DefaultId, StringComparison.Ordinal)
            };
            item.Click += delegate
            {
                CloseMenus();
                bool applied = PolicyConfig.SetDefault(device.Id);
                SetStatus(applied ? null : "DeviceChangeFailed");
                RefreshAudio(this, EventArgs.Empty);
            };
            deviceMenu.Items.Add(item);
        }

        if (deviceMenu.Items.Count == 0)
            deviceMenu.Items.Add(new ToolStripMenuItem(Loc.T("NoActiveDevice")) { Enabled = false });

        Rectangle button = deviceButtons[sectionIndex];
        ShowMenu(deviceMenu, new Point(button.Left, button.Bottom));
    }

    private void ShowMenu(NoActivateMenu menu, Point location)
    {
        menu.Font = textFont;
        menu.Show(this, location);
        pointerTimer.Start();
    }

    private void CloseMenus()
    {
        if (opacityMenu.Visible)
            opacityMenu.Close();
        if (languageMenu.Visible)
            languageMenu.Close();
        if (settingsMenu.Visible)
            settingsMenu.Close();
        if (deviceMenu.Visible)
            deviceMenu.Close();
    }

    private bool AnyMenuVisible
    {
        get { return settingsMenu.Visible || opacityMenu.Visible || languageMenu.Visible || deviceMenu.Visible; }
    }

    private void UpdateOpacity()
    {
        double opacity = AnyMenuVisible || (Visible && Bounds.Contains(MousePosition)) ? 1.0 : idleOpacity / 100.0;
        if (Opacity != opacity)
            Opacity = opacity;
    }

    private void OpenSoundPanel()
    {
        try
        {
            var launch = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "control.exe"),
                SoundPanel.Arguments) { UseShellExecute = false };
            using (Process.Start(launch)) { }
        }
        catch (Exception)
        {
            SetStatus("SoundSettingsFailed");
        }
    }

    private void SetStatus(string key)
    {
        statusTimer.Stop();
        if (statusKey != key)
        {
            statusKey = key;
            UpdateLayout(Location);
        }

        if (key != null)
            statusTimer.Start();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        base.OnFormClosing(e);
        if (!e.Cancel)
            WidgetSettings.SavePosition(Location);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            audioTimer.Dispose();
            pointerTimer.Dispose();
            statusTimer.Dispose();
            toolTips.Dispose();
            settingsMenu.Dispose();
            opacityMenu.Dispose();
            languageMenu.Dispose();
            deviceMenu.Dispose();
            DisposeFonts();
        }

        base.Dispose(disposing);
    }

    private static Snapshot ReadAudio()
    {
        try
        {
            return AudioReader.Read();
        }
        catch (Exception)
        {
            // Keep the previous view and retry on the next tick.
            return null;
        }
    }

    private void RefreshAudio(object sender, EventArgs e)
    {
        Snapshot next = ReadAudio();
        if (next == null)
            return;

        snapshot = next;
        RefreshView(false);
    }

    private void RefreshView(bool forceLayout)
    {
        List<Section> next = ViewBuilder.Build(snapshot);
        if (!forceLayout && ViewBuilder.SameView(view, next))
            return;

        view = next;
        UpdateLayout(Location);
        if (dragging)
            dragOffset = PointToClient(MousePosition);
    }

    private void PositionInitially()
    {
        Point? saved = WidgetSettings.LoadPosition();
        Rectangle primary = Screen.PrimaryScreen.WorkingArea;
        Rectangle[] areas = GetWorkingAreas();

        // Create the hidden window inside the intended monitor to get its actual DPI.
        Point anchor = Placement.Choose(saved, new Size(1, 1), areas, primary);
        Rectangle target = Screen.FromPoint(anchor).WorkingArea;
        ClientSize = new Size(1, 1);
        Location = new Point(target.Left + target.Width / 2, target.Top + target.Height / 2);
        SetDpi(WidgetNative.GetDpiForWindow(Handle));

        Size size = LayoutLines();
        saved = Placement.OnScreen(saved, size, areas);
        Point location = saved ??Placement.Choose(null, size, areas, primary);
        location = Placement.KeepCloseButtonVisible(location, size, closeButton, areas);
        Bounds = new Rectangle(location, size);
        if (!saved.HasValue)
        {
            // Moving back to the primary monitor may have changed the size above.
            location = Placement.Choose(null, Size, areas, primary);
            Location = Placement.KeepCloseButtonVisible(location, Size, closeButton, areas);
        }

        UpdateToolTips();
    }

    private void SetDpi(int newDpi)
    {
        if (newDpi <= 0)
            newDpi = DefaultDpi;
        if (newDpi == dpi && textFont != null)
            return;

        dpi = newDpi;
        settingsMenu.ResetFont();
        opacityMenu.ResetFont();
        languageMenu.ResetFont();
        deviceMenu.ResetFont();
        DisposeFonts();
        textFont = new Font("Segoe UI", ScalePixel(13), FontStyle.Regular, GraphicsUnit.Pixel);
        headingFont = new Font("Segoe UI", ScalePixel(12), FontStyle.Bold, GraphicsUnit.Pixel);
        symbolFont = new Font("Segoe UI Symbol", ScalePixel(15), FontStyle.Regular, GraphicsUnit.Pixel);
    }

    private void DisposeFonts()
    {
        if (textFont != null)
        {
            textFont.Dispose();
            headingFont.Dispose();
            symbolFont.Dispose();
            textFont = null;
        }
    }

    private int ScalePixel(int value)
    {
        return (value * dpi + DefaultDpi / 2) / DefaultDpi;
    }

    private Size LayoutLines()
    {
        lines.Clear();
        int width = ScalePixel(LogicalWidth);
        int inset = ScalePixel(12);
        int detailInset = ScalePixel(21);
        int deviceStart = ScalePixel(67);
        foreach (Section section in view)
            deviceStart = Math.Max(deviceStart, inset + Measure(section.Title, headingFont));

        int rowHeight = ScalePixel(22);
        int y = ScalePixel(8);
        closeButton = new Rectangle(width - ScalePixel(31), y, ScalePixel(25), rowHeight);
        gearButton = new Rectangle(closeButton.Left - closeButton.Width, y, closeButton.Width, rowHeight);
        int arrowWidth = ScalePixel(LogicalArrowWidth);

        for (int i = 0; i < view.Count; i++)
        {
            if (i != 0)
            {
                y += ScalePixel(6);
                divider = new Rectangle(inset, y, width - 2 * inset, ScalePixel(1));
                y += ScalePixel(6) + divider.Height;
            }

            Section section = view[i];
            int deviceRight = i == 0 ? gearButton.Left : width - inset;
            AddLine(section.Title, headingFont, SecondaryText, inset, y, deviceStart, rowHeight, false);
            Line deviceLine = AddLine(section.DeviceName, textFont, MainText, deviceStart, y,
                deviceRight - arrowWidth, rowHeight, false);
            int arrowLeft = Math.Min(deviceLine.Bounds.Right, deviceStart + Measure(deviceLine.Text, textFont));
            deviceButtons[i] = Rectangle.FromLTRB(deviceStart, y, arrowLeft + arrowWidth, y + rowHeight);
            y += rowHeight;
            if (section.Comm != null)
            {
                AddLine(section.Comm.Text, textFont, SecondaryText, detailInset, y, width - inset, rowHeight,
                    section.Comm.Warning);
                y += rowHeight;
            }

            foreach (Row app in section.Apps)
            {
                AddLine(app.Text, textFont, MainText, detailInset, y, width - inset, rowHeight, app.Warning);
                y += rowHeight;
            }
        }

        if (statusKey != null)
        {
            y += ScalePixel(6);
            AddLine(Loc.T(statusKey), textFont, WarningText, inset, y, width - inset, rowHeight, false);
            y += rowHeight;
        }

        return new Size(width, y + ScalePixel(8));
    }

    private Line AddLine(string text, Font font, Color color, int left, int top, int right, int height, bool warning)
    {
        int symbolWidth = warning ? ScalePixel(22) : 0;
        var bounds = new Rectangle(left, top, right - left - symbolWidth, height);
        string fullText = text ?? string.Empty;
        string visibleText = FitText(fullText, font, bounds.Width);
        var line = new Line
        {
            Text = visibleText,
            Font = font,
            Color = color,
            Bounds = bounds,
            WarningBounds = warning ? new Rectangle(bounds.Right, top, symbolWidth, height) : Rectangle.Empty,
            ToolTip = visibleText != fullText ? fullText : null
        };
        lines.Add(line);
        return line;
    }

    private static string FitText(string text, Font font, int width)
    {
        if (Measure(text, font) <= width)
            return text;

        string ellipsis = Loc.T("Ellipsis");
        // Search text-element boundaries to keep surrogate pairs and combining marks together.
        int[] starts = StringInfo.ParseCombiningCharacters(text);
        int low = 0;
        int high = starts.Length - 1;
        while (low < high)
        {
            int mid = low + (high - low + 1) / 2;
            if (Measure(text.Substring(0, starts[mid]) + ellipsis, font) <= width)
                low = mid;
            else
                high = mid - 1;
        }

        return text.Substring(0, starts[low]).TrimEnd() + ellipsis;
    }

    private static int Measure(string text, Font font)
    {
        return TextRenderer.MeasureText(text, font, UnboundedText, MeasureFlags).Width;
    }

    private void DrawSymbol(Graphics graphics, string text, Rectangle bounds, Color color)
    {
        TextRenderer.DrawText(graphics, text, symbolFont, bounds, color,
            DrawFlags | TextFormatFlags.HorizontalCenter);
    }

    private static Rectangle[] GetWorkingAreas()
    {
        return Array.ConvertAll(Screen.AllScreens, screen => screen.WorkingArea);
    }

    private void UpdateLayout(Point location)
    {
        Size size = LayoutLines();
        location = Placement.KeepCloseButtonVisible(location, size, closeButton, GetWorkingAreas());
        Bounds = new Rectangle(location, size);
        UpdateToolTips();
        UpdateOpacity();
        Invalidate();
    }

    private void UpdateToolTips()
    {
        toolTips.Clear();
        toolTips.Add(Handle, gearButton, Loc.T("OpenSoundSettings"), textFont);
        foreach (Line line in lines)
        {
            if (line.ToolTip == null)
                continue;

            Rectangle bounds = line.Bounds;
            if (!line.WarningBounds.IsEmpty)
                bounds.Width += line.WarningBounds.Width;

            toolTips.Add(Handle, bounds, line.ToolTip, textFont);
        }
    }

    private void TrackPointer(object sender, EventArgs e)
    {
        Point pointer = MousePosition;
        if (dragging)
        {
            if (WidgetNative.IsButtonDown(dragButton))
                DragTo(pointer);
            else
                FinishDrag();
        }

        if (AnyMenuVisible &&
            !ContainsPointer(settingsMenu, pointer) && !ContainsPointer(opacityMenu, pointer) &&
            !ContainsPointer(languageMenu, pointer) && !ContainsPointer(deviceMenu, pointer) &&
            (WidgetNative.IsButtonDown(1) || WidgetNative.IsButtonDown(2) || WidgetNative.IsButtonDown(4)))
            CloseMenus();

        UpdateOpacity();
        if (!dragging && !AnyMenuVisible)
            pointerTimer.Stop();
    }

    private static bool ContainsPointer(NoActivateMenu menu, Point pointer)
    {
        return menu.Visible && menu.Bounds.Contains(pointer);
    }

    private void DragTo(Point pointer)
    {
        // Background windows cannot capture the pointer outside their visible bounds.
        var location = new Point(pointer.X - dragOffset.X, pointer.Y - dragOffset.Y);
        if (Location != location)
            Location = location;
    }

    private void FinishDrag()
    {
        dragging = false;
        Location = Placement.KeepCloseButtonVisible(Location, Size, closeButton, GetWorkingAreas());
        UpdateOpacity();
    }

    private enum WidgetAction { None, Close, SoundPanel, SelectOutput, SelectInput }

    private sealed class Line
    {
        public string Text;
        public Font Font;
        public Color Color;
        public Rectangle Bounds;
        public Rectangle WarningBounds;
        public string ToolTip;
    }

    private sealed class NoActivateMenu : ContextMenuStrip
    {
        public NoActivateMenu()
        {
            AutoClose = false;
            SetStyle(ControlStyles.Selectable, false);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ExStyle |= WidgetNative.WsExNoActivate;
                return parameters;
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (!WidgetNative.IgnoreMouseActivation(ref message))
                base.WndProc(ref message);
        }
    }
}

internal static class Opacity
{
    public const int Default = 80;

    public static int Parse(string text)
    {
        int percent;
        if (int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out percent) &&
            (percent == 100 || percent == 80 || percent == 65 || percent == 50))
            return percent;

        return Default;
    }
}

internal static class WidgetSettings
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "WidgetAudio";

    public static bool StartsWithWindows()
    {
        try
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey))
                return key != null && key.GetValue(RunValue) != null;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static bool SetStartup(bool enabled)
    {
        try
        {
            using (RegistryKey key = enabled ? Registry.CurrentUser.CreateSubKey(RunKey) :
                Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (enabled)
                    key.SetValue(RunValue, "\"" + Application.ExecutablePath + "\"", RegistryValueKind.String);
                else if (key != null)
                    key.DeleteValue(RunValue, false);
            }

            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    public static Point? LoadPosition()
    {
        try
        {
            string path = GetSettingPath("position.txt");
            if (path == null)
                return null;

            string[] parts = File.ReadAllText(path).Split(',');
            int x;
            int y;
            if (parts.Length == 2 && TryParseCoordinate(parts[0], out x) && TryParseCoordinate(parts[1], out y))
                return new Point(x, y);
        }
        catch (Exception)
        {
            // An unavailable file is equivalent to an unsaved position.
        }

        return null;
    }

    public static void SavePosition(Point location)
    {
        SaveSetting("position.txt", string.Format(CultureInfo.InvariantCulture, "{0},{1}", location.X, location.Y));
    }

    public static int LoadOpacity()
    {
        try
        {
            string path = GetSettingPath("opacity.txt");
            if (path != null)
                return Opacity.Parse(File.ReadAllText(path));
        }
        catch (Exception)
        {
            // Use the default if the file is unavailable.
        }

        return Opacity.Default;
    }

    public static void SaveOpacity(int percent)
    {
        SaveSetting("opacity.txt", percent.ToString(CultureInfo.InvariantCulture));
    }

    public static void SaveSetting(string filename, string text)
    {
        string temporary = null;
        try
        {
            string path = GetSettingPath(filename);
            if (path == null)
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(path));
            temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            File.WriteAllText(temporary, text);
            if (File.Exists(path))
                File.Replace(temporary, path, null);
            else
                File.Move(temporary, path);
            temporary = null;
        }
        catch (Exception)
        {
            // An unavailable settings folder does not interrupt the widget.
        }
        finally
        {
            if (temporary != null)
            {
                try { File.Delete(temporary); }
                catch (Exception) { }
            }
        }
    }

    public static string GetSettingPath(string filename)
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return string.IsNullOrEmpty(appData) ? null : Path.Combine(appData, "WidgetAudio", filename);
    }

    private static bool TryParseCoordinate(string value, out int coordinate)
    {
        return int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out coordinate);
    }
}

internal sealed class NameToolTips : IDisposable
{
    private const int IccBarClasses = 0x0004;
    private const int WsExTopMost = 0x00000008;
    private const int WmSetFont = 0x0030;
    private const int TtmSetMaxTipWidth = 0x0418;
    private const int TtmAddToolW = 0x0432;
    private const int TtfSubclass = 0x0010;
    private const int TtfTransparent = 0x0100;
    private const int TooltipStyle = unchecked((int)0x80000000) | 0x0001 | 0x0002; // Popup, always tip, no prefix.

    private readonly List<IntPtr> captions = new List<IntPtr>();
    private IntPtr handle;
    private IntPtr fontHandle;

    public void Add(IntPtr owner, Rectangle bounds, string caption, Font font)
    {
        if (handle == IntPtr.Zero)
        {
            var controls = new CommonControls { Size = Marshal.SizeOf(typeof(CommonControls)), Classes = IccBarClasses };
            InitCommonControlsEx(ref controls);
            handle = CreateWindowEx(WsExTopMost | WidgetNative.WsExNoActivate, "tooltips_class32", null,
                TooltipStyle, 0, 0, 0, 0, owner, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
            if (handle == IntPtr.Zero)
                return;

            SendMessage(handle, TtmSetMaxTipWidth, IntPtr.Zero, (IntPtr)Screen.FromHandle(owner).WorkingArea.Width);
            fontHandle = font.ToHfont();
            SendMessage(handle, WmSetFont, fontHandle, IntPtr.Zero);
        }

        IntPtr text = Marshal.StringToHGlobalUni(caption);
        captions.Add(text);
        var tool = new ToolInfo
        {
            Size = Marshal.SizeOf(typeof(ToolInfo)),
            Flags = TtfSubclass | TtfTransparent,
            Window = owner,
            Id = (IntPtr)captions.Count,
            Bounds = new WidgetNative.Rect { Left = bounds.Left, Top = bounds.Top, Right = bounds.Right, Bottom = bounds.Bottom },
            Text = text
        };
        SendMessage(handle, TtmAddToolW, IntPtr.Zero, ref tool);
    }

    public void Clear()
    {
        if (handle != IntPtr.Zero)
        {
            DestroyWindow(handle);
            handle = IntPtr.Zero;
        }

        if (fontHandle != IntPtr.Zero)
        {
            DeleteObject(fontHandle);
            fontHandle = IntPtr.Zero;
        }

        foreach (IntPtr caption in captions)
            Marshal.FreeHGlobal(caption);
        captions.Clear();
    }

    public void Dispose()
    {
        Clear();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CommonControls
    {
        public int Size;
        public int Classes;
    }

    // The V2 layout is accepted by both the unthemed and themed common controls.
    [StructLayout(LayoutKind.Sequential)]
    private struct ToolInfo
    {
        public int Size;
        public int Flags;
        public IntPtr Window;
        public IntPtr Id;
        public WidgetNative.Rect Bounds;
        public IntPtr Instance;
        public IntPtr Text;
        public IntPtr Parameter;
    }

    [DllImport("comctl32.dll", ExactSpelling = true)]
    private static extern bool InitCommonControlsEx(ref CommonControls controls);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateWindowEx(int style, string className, string windowName, int windowStyle,
        int x, int y, int width, int height, IntPtr owner, IntPtr menu, IntPtr instance, IntPtr parameter);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool DestroyWindow(IntPtr window);

    [DllImport("gdi32.dll", ExactSpelling = true)]
    private static extern bool DeleteObject(IntPtr gdiObject);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, ref ToolInfo lParam);
}

internal static class WidgetNative
{
    public const int WsExNoActivate = 0x08000000;
    public const int WsExToolWindow = 0x00000080;
    private const int WmMouseActivate = 0x0021;
    private const int MaNoActivate = 3;

    public static void EnablePerMonitorDpi()
    {
        var perMonitorV2 = new IntPtr(-4);
        if (!SetProcessDpiAwarenessContext(perMonitorV2))
            SetThreadDpiAwarenessContext(perMonitorV2);
    }

    public static bool IgnoreMouseActivation(ref Message message)
    {
        if (message.Msg != WmMouseActivate)
            return false;

        message.Result = (IntPtr)MaNoActivate; // Deliver the mouse event without activating the window.
        return true;
    }

    public static bool IsButtonDown(int button)
    {
        return GetAsyncKeyState(button) < 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

    [DllImport("user32.dll", ExactSpelling = true)]
    public static extern int GetDpiForWindow(IntPtr window);

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern short GetAsyncKeyState(int key);
}
