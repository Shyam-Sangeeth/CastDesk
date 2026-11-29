using System.Runtime.InteropServices;
using CastDesk.Interop;
using Microsoft.Win32;

namespace CastDesk.UI;

/// <summary>
/// Dark colours for the Settings window and the tray menu, used when Windows' app mode is dark
/// (Settings → Personalization → Colors). The setting is read each time, so a change applies the next time the
/// menu or the window opens. High contrast keeps Windows' own colours.
/// </summary>
internal static class DarkTheme
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    // Close to Windows 11's own dark dialogs and menus.
    private static readonly Color Background = Color.FromArgb(32, 32, 32);
    private static readonly Color Text = Color.FromArgb(243, 243, 243);
    private static readonly Color HintText = Color.FromArgb(160, 160, 160);
    private static readonly Color DisabledText = Color.FromArgb(120, 120, 120);
    private static readonly Color FieldBackground = Color.FromArgb(45, 45, 45);
    private static readonly Color ButtonBackground = Color.FromArgb(55, 55, 55);
    private static readonly Color ButtonHover = Color.FromArgb(66, 66, 66);
    private static readonly Color ButtonPressed = Color.FromArgb(78, 78, 78);
    private static readonly Color Border = Color.FromArgb(90, 90, 90);
    private static readonly Color Link = Color.FromArgb(96, 205, 255);
    private static readonly Color MenuBackground = Color.FromArgb(43, 43, 43);
    private static readonly Color MenuHover = Color.FromArgb(65, 65, 65);
    private static readonly Color MenuSeparator = Color.FromArgb(70, 70, 70);

    /// <summary>For screenshot tools: forces dark (true) or light (false) instead of reading Windows' setting.</summary>
    internal static bool? Override { get; set; }

    /// <summary>Whether Windows' apps are set to dark mode (and high contrast is off).</summary>
    public static bool IsDark => Override ?? (!SystemInformation.HighContrast && WindowsAppsUseDarkMode());

    /// <summary>Dark or default colours for the tray menu, following Windows' current setting.</summary>
    public static void Apply(ContextMenuStrip menu)
    {
        if (IsDark)
        {
            if (menu.Renderer is not DarkMenuRenderer) menu.Renderer = new DarkMenuRenderer();
            menu.BackColor = MenuBackground;
            menu.ForeColor = Text;
        }
        else if (menu.Renderer is DarkMenuRenderer)
        {
            menu.RenderMode = ToolStripRenderMode.ManagerRenderMode;
            menu.ResetBackColor();
            menu.ResetForeColor();
        }
    }

    /// <summary>
    /// Dark colours for a window and all its controls, when Windows is in dark mode; otherwise nothing changes.
    /// Call after the controls are added.
    /// </summary>
    public static void Apply(Form form)
    {
        if (!IsDark) return;
        form.BackColor = Background;
        form.ForeColor = Text;
        WhenHandleCreated(form, () => WindowTheme.UseDarkTitleBar(form.Handle));
        ApplyToChildren(form);
    }

    private static void ApplyToChildren(Control parent)
    {
        foreach (Control control in parent.Controls)
        {
            switch (control)
            {
                case LinkLabel link:
                    link.LinkColor = Link;
                    link.ActiveLinkColor = Link;
                    link.VisitedLinkColor = Link;
                    link.DisabledLinkColor = DisabledText;
                    break;
                case Label label when label.ForeColor == SystemColors.GrayText: // the hints under settings
                    label.ForeColor = HintText;
                    break;
                case Button button:
                    button.FlatStyle = FlatStyle.Flat;
                    button.BackColor = ButtonBackground;
                    button.ForeColor = Text;
                    button.FlatAppearance.BorderColor = Border;
                    button.FlatAppearance.MouseOverBackColor = ButtonHover;
                    button.FlatAppearance.MouseDownBackColor = ButtonPressed;
                    break;
                case CheckBox checkBox:
                    // Windows draws the box itself, with the same blue tick as in light mode.
                    // WinForms draws a disabled box's text embossed, which blurs on a dark background: plain grey instead.
                    checkBox.Paint += (_, e) => RedrawDisabledText(checkBox, e.Graphics);
                    break;
                case TextBox textBox:
                    textBox.BackColor = FieldBackground;
                    textBox.ForeColor = Text;
                    textBox.BorderStyle = BorderStyle.FixedSingle;
                    UseDarkScrollBars(textBox); // the user agent box
                    break;
                case NumericUpDown number:
                    number.BackColor = FieldBackground;
                    number.ForeColor = Text;
                    number.BorderStyle = BorderStyle.FixedSingle;
                    // The arrow buttons (its first child) are drawn light whatever the colours: drawn over in dark.
                    if (number.Controls.Count > 0 && number.Controls[0] is var arrows and not TextBoxBase)
                        arrows.Paint += (_, e) => DrawUpDownArrows(arrows, e.Graphics);
                    continue; // its children are its own parts
                case ComboBox comboBox:
                    comboBox.BackColor = FieldBackground;
                    comboBox.ForeColor = Text;
                    WhenHandleCreated(comboBox, () => _ = SetWindowTheme(comboBox.Handle, "DarkMode_CFD", null));
                    break;
            }
            ApplyToChildren(control);
        }
    }

    private static void RedrawDisabledText(CheckBox checkBox, Graphics graphics)
    {
        if (checkBox.Enabled) return;
        const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine;
        var textSize = TextRenderer.MeasureText(graphics, checkBox.Text, checkBox.Font, Size.Empty, flags);
        var area = checkBox.ClientRectangle;
        area.X = area.Right - checkBox.Padding.Right - textSize.Width;
        area.Width = textSize.Width;
        using (var background = new SolidBrush(checkBox.BackColor))
            graphics.FillRectangle(background, area);
        TextRenderer.DrawText(graphics, checkBox.Text, checkBox.Font, area, DisabledText, flags);
    }

    private static void DrawUpDownArrows(Control arrows, Graphics graphics)
    {
        var bounds = arrows.ClientRectangle;
        graphics.Clear(ButtonBackground);
        var half = bounds.Height / 2;
        using (var line = new Pen(Border))
        {
            graphics.DrawLine(line, 0, 0, 0, bounds.Height);
            graphics.DrawLine(line, 0, half, bounds.Width, half);
        }
        var size = Math.Max(2, bounds.Width / 5);
        var middleX = bounds.Width / 2f;
        float upY = half / 2f, downY = half + (bounds.Height - half) / 2f;
        using var arrow = new SolidBrush(Text);
        graphics.FillPolygon(arrow, new PointF[] { new(middleX - size, upY + size / 2f), new(middleX + size, upY + size / 2f), new(middleX, upY - size / 2f) });
        graphics.FillPolygon(arrow, new PointF[] { new(middleX - size, downY - size / 2f), new(middleX + size, downY - size / 2f), new(middleX, downY + size / 2f) });
    }

    private static void UseDarkScrollBars(Control control) =>
        WhenHandleCreated(control, () => _ = SetWindowTheme(control.Handle, "DarkMode_Explorer", null));

    private static void WhenHandleCreated(Control control, Action action)
    {
        if (control.IsHandleCreated) action();
        control.HandleCreated += (_, _) => action();
    }

    private static bool WindowsAppsUseDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("AppsUseLightTheme") is int light && light == 0;
        }
        catch (Exception) // no access or an odd value: keep the light look
        {
            return false;
        }
    }

    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    private static extern int SetWindowTheme(IntPtr windowHandle, string? subAppName, string? subIdList);

    /// <summary>The tray menu in dark colours, with a readable greyed status line.</summary>
    private sealed class DarkMenuRenderer() : ToolStripProfessionalRenderer(new DarkMenuColors())
    {
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            e.TextColor = e.Item.Enabled ? Text : HintText;
            base.OnRenderItemText(e);
        }

        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
        {
            if (!e.Item.Selected || !e.Item.Enabled) return; // the menu's own background shows through
            using var hover = new SolidBrush(MenuHover);
            e.Graphics.FillRectangle(hover, new Rectangle(2, 0, e.Item.Width - 4, e.Item.Height));
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            var middle = e.Item.Height / 2;
            using var pen = new Pen(MenuSeparator);
            e.Graphics.DrawLine(pen, 4, middle, e.Item.Width - 4, middle);
        }
    }

    private sealed class DarkMenuColors : ProfessionalColorTable
    {
        public DarkMenuColors() => UseSystemColors = false;

        public override Color ToolStripDropDownBackground => MenuBackground;
        public override Color ImageMarginGradientBegin => MenuBackground;
        public override Color ImageMarginGradientMiddle => MenuBackground;
        public override Color ImageMarginGradientEnd => MenuBackground;
        public override Color MenuBorder => MenuSeparator;
        public override Color MenuItemBorder => MenuHover;
        public override Color MenuItemSelected => MenuHover;
        public override Color SeparatorDark => MenuSeparator;
        public override Color SeparatorLight => MenuSeparator;
    }
}
