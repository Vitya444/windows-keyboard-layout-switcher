using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Security;
using System.Threading;
using System.Windows.Forms;

[assembly: System.Reflection.AssemblyTitle("Смена раскладки")]
[assembly: System.Reflection.AssemblyProduct("Смена раскладки")]
[assembly: System.Reflection.AssemblyVersion("1.1.0.0")]

namespace LayoutSwitch
{
    internal static class App
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            bool background = Array.Exists(args, arg => arg == Startup.Argument);
            bool first;
            using (var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\LayoutSwitch.Settings.43ca0ebf"))
            using (var instance = new Mutex(true, @"Local\LayoutSwitch.43ca0ebf", out first))
            {
                if (!first)
                {
                    if (!background)
                        showSettings.Set();
                    return;
                }

                string path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "LayoutSwitch", "shortcut.txt");
                using (Icon icon = LoadIcon())
                using (var window = new SettingsWindow(path, icon))
                using (var context = new ApplicationContext())
                {
                    window.FormClosed += delegate { context.ExitThread(); };
                    RegisteredWaitHandle showRequest = ThreadPool.RegisterWaitForSingleObject(showSettings,
                        delegate { window.RequestOpenSettings(); }, null, Timeout.Infinite, false);
                    try
                    {
                        if (!background)
                            window.OpenSettings();
                        Application.Run(context);
                    }
                    finally { showRequest.Unregister(null); }
                }
            }
        }

        private static Icon LoadIcon()
        {
            using (Stream stream = typeof(App).Assembly.GetManifestResourceStream("LayoutSwitch.Icon"))
            using (var icon = new Icon(stream))
                return (Icon)icon.Clone();
        }
    }

    internal sealed class SettingsWindow : Form
    {
        internal const string Title = "Смена раскладки";
        private const uint Alt = 1;
        private const uint Ctrl = 2;
        private const uint Shift = 4;
        private const uint Win = 8;
        private const int FirstHotkey = 1;
        private const int SecondHotkey = 2;
        private readonly string settingsPath;
        private readonly CheckBox ctrl = new CheckBox { Text = "Ctrl", AutoSize = true };
        private readonly CheckBox alt = new CheckBox { Text = "Alt", AutoSize = true };
        private readonly CheckBox shift = new CheckBox { Text = "Shift", AutoSize = true };
        private readonly CheckBox win = new CheckBox { Text = "Win", AutoSize = true };
        private readonly ComboBox key = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 96 };
        private readonly Label status = new Label { Dock = DockStyle.Fill, AutoEllipsis = true };
        private readonly CheckBox startup = new CheckBox { Text = "Запускать вместе с Windows", AutoSize = true };
        private readonly NotifyIcon tray;
        private int activeId;
        private Keys activeKey;
        private uint activeModifiers;
        private bool replacing;
        private bool exiting;

        internal SettingsWindow(string settingsPath, Icon icon)
        {
            this.settingsPath = settingsPath;
            Text = Title;
            Icon = icon;
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Font;
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            ClientSize = new Size(464, 307);

            key.Items.AddRange(AvailableKeys().ToArray());
            key.AccessibleName = "Клавиша для смены раскладки";
            var modifiers = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            modifiers.Controls.AddRange(new Control[] { ctrl, alt, shift, win, key });

            var save = new Button { Text = "Сохранить", AutoSize = true, Padding = new Padding(6, 0, 6, 0) };
            var hide = new Button { Text = "Свернуть в трей", AutoSize = true, Padding = new Padding(6, 0, 6, 0) };
            var exit = new Button { Text = "Выход", AutoSize = true, Padding = new Padding(6, 0, 6, 0) };
            save.Click += delegate { SaveShortcut(); };
            hide.Click += delegate { Hide(); };
            exit.Click += delegate { Exit(); };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty };
            buttons.Controls.AddRange(new Control[] { save, hide, exit });

            var sample = new TextBox
            {
                Text = "ghbdtn rfr ltkf",
                Dock = DockStyle.Fill,
                AccessibleName = "Текст для проверки смены раскладки"
            };
            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(16),
                ColumnCount = 1,
                RowCount = 8
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            AddRow(layout, 0, 51, Label("Выделите текст и нажмите горячую клавишу.\nАнглийская ↔ русская раскладка."));
            AddRow(layout, 1, 24, Label("Горячая клавиша"));
            AddRow(layout, 2, 36, modifiers);
            AddRow(layout, 3, 32, buttons);
            AddRow(layout, 4, 33, status);
            AddRow(layout, 5, 31, startup);
            AddRow(layout, 6, 23, Label("Попробуйте на этом тексте"));
            AddRow(layout, 7, 28, sample);
            Controls.Add(layout);

            var menu = new ContextMenuStrip();
            menu.Items.Add("Настройки", null, delegate { OpenSettings(); });
            menu.Items.Add("Выход", null, delegate { Exit(); });
            tray = new NotifyIcon { Text = Title, Icon = Icon, ContextMenuStrip = menu, Visible = true };
            tray.DoubleClick += delegate { OpenSettings(); };

            uint savedModifiers;
            Keys savedKey;
            LoadShortcut(out savedModifiers, out savedKey);
            ctrl.Checked = (savedModifiers & Ctrl) != 0;
            alt.Checked = (savedModifiers & Alt) != 0;
            shift.Checked = (savedModifiers & Shift) != 0;
            win.Checked = (savedModifiers & Win) != 0;
            key.SelectedItem = savedKey;
            ApplyShortcut(savedModifiers, savedKey, false);

            try { startup.Checked = Startup.IsEnabled(); }
            catch (Exception error)
            {
                if (!IsStartupError(error))
                    throw;
                startup.Enabled = false;
                Report("Не удалось прочитать настройку автозапуска.");
            }
            startup.Click += delegate { SaveStartup(); };
        }

        private void SaveStartup()
        {
            try
            {
                Startup.SetEnabled(startup.Checked);
                status.Text = startup.Checked
                    ? "Автозапуск включён. Приложение будет ждать в трее."
                    : "Автозапуск выключен.";
            }
            catch (Exception error)
            {
                if (!IsStartupError(error))
                    throw;
                startup.Checked = !startup.Checked;
                Report("Не удалось изменить настройку автозапуска.");
            }
        }

        private static bool IsStartupError(Exception error)
        {
            return error is IOException || error is UnauthorizedAccessException || error is SecurityException;
        }

        private static Label Label(string value)
        {
            return new Label { Text = value, Dock = DockStyle.Fill };
        }

        private static void AddRow(TableLayoutPanel layout, int row, int height, Control control)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.Controls.Add(control, 0, row);
        }

        private static List<object> AvailableKeys()
        {
            var keys = new List<object>();
            for (Keys candidate = Keys.A; candidate <= Keys.Z; candidate++)
                keys.Add(candidate);
            for (Keys candidate = Keys.D0; candidate <= Keys.D9; candidate++)
                keys.Add(candidate);
            for (Keys candidate = Keys.F1; candidate <= Keys.F11; candidate++)
                keys.Add(candidate);
            keys.Add(Keys.Insert);
            keys.Add(Keys.Pause);
            return keys;
        }

        private static string ShortcutName(uint modifiers, Keys selected)
        {
            var names = new List<string>();
            if ((modifiers & Ctrl) != 0) names.Add("Ctrl");
            if ((modifiers & Alt) != 0) names.Add("Alt");
            if ((modifiers & Shift) != 0) names.Add("Shift");
            if ((modifiers & Win) != 0) names.Add("Win");
            names.Add(selected >= Keys.D0 && selected <= Keys.D9
                ? ((int)(selected - Keys.D0)).ToString(CultureInfo.InvariantCulture)
                : selected.ToString());
            return string.Join(" + ", names);
        }

        private void LoadShortcut(out uint modifiers, out Keys selected)
        {
            modifiers = Ctrl | Alt;
            selected = Keys.J;
            try
            {
                string[] values = File.ReadAllText(settingsPath).Trim().Split(',');
                uint storedModifiers;
                Keys storedKey;
                if (values.Length == 2 && uint.TryParse(values[0], out storedModifiers)
                    && (storedModifiers & ~15u) == 0 && (storedModifiers & (Ctrl | Alt | Win)) != 0
                    && Enum.TryParse(values[1], out storedKey) && key.Items.Contains(storedKey)
                    && !UsesCopyOrPaste(storedModifiers, storedKey))
                {
                    modifiers = storedModifiers;
                    selected = storedKey;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void SaveShortcut()
        {
            uint modifiers = (ctrl.Checked ? Ctrl : 0) | (alt.Checked ? Alt : 0)
                | (shift.Checked ? Shift : 0) | (win.Checked ? Win : 0);
            if ((modifiers & (Ctrl | Alt | Win)) == 0)
            {
                status.Text = "Добавьте Ctrl, Alt или Win.";
                return;
            }
            if (key.SelectedItem == null)
                return;
            Keys selected = (Keys)key.SelectedItem;
            if (UsesCopyOrPaste(modifiers, selected))
            {
                status.Text = "Ctrl + C и Ctrl + V нужны для копирования и вставки.";
                return;
            }
            ApplyShortcut(modifiers, selected, true);
        }

        private static bool UsesCopyOrPaste(uint modifiers, Keys selected)
        {
            return modifiers == Ctrl && (selected == Keys.C || selected == Keys.V);
        }

        private void ApplyShortcut(uint modifiers, Keys selected, bool save)
        {
            if (activeId == 0 || modifiers != activeModifiers || selected != activeKey)
            {
                int newId = activeId == FirstHotkey ? SecondHotkey : FirstHotkey;
                if (!WindowsInput.RegisterHotKey(Handle, newId, modifiers | WindowsInput.NoRepeat, (uint)selected))
                {
                    status.Text = activeId == 0
                        ? "Сочетание занято. Выберите другое."
                        : "Сочетание занято. Активно " + ShortcutName(activeModifiers, activeKey) + ".";
                    return;
                }
                if (activeId != 0)
                    WindowsInput.UnregisterHotKey(Handle, activeId);
                activeId = newId;
                activeModifiers = modifiers;
                activeKey = selected;
            }

            status.Text = "Активно " + ShortcutName(modifiers, selected) + ".";
            tray.Text = Title + " · " + ShortcutName(modifiers, selected);
            if (save)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(settingsPath));
                    File.WriteAllText(settingsPath, modifiers.ToString(CultureInfo.InvariantCulture) + "," + selected);
                }
                catch (IOException) { status.Text = "Сочетание активно до выхода. Сохранить его не удалось."; }
                catch (UnauthorizedAccessException) { status.Text = "Сочетание активно до выхода. Сохранить его не удалось."; }
            }
        }

        protected override void WndProc(ref Message message)
        {
            if (message.Msg == WindowsInput.HotkeyMessage && activeId != 0 && message.WParam.ToInt32() == activeId)
                ReplaceSelection();
            base.WndProc(ref message);
        }

        private async void ReplaceSelection()
        {
            if (replacing || exiting)
                return;
            replacing = true;
            try
            {
                string result = await Selection.Replace(Handle, activeKey, Report);
                if (result != null)
                    Report(result);
                else if (activeId != 0)
                    status.Text = "Активно " + ShortcutName(activeModifiers, activeKey) + ".";
            }
            finally { replacing = false; }
        }

        private void Report(string message)
        {
            status.Text = message;
            if (!Visible || WindowsInput.GetForegroundWindow() != Handle)
                tray.ShowBalloonTip(2200, Title, message, ToolTipIcon.Info);
        }

        internal void RequestOpenSettings()
        {
            try { BeginInvoke(new Action(OpenSettings)); }
            catch (InvalidOperationException) { }
        }

        internal void OpenSettings()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        private void Exit()
        {
            if (replacing)
            {
                Report("Дождитесь окончания замены текста.");
                return;
            }
            exiting = true;
            Close();
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!exiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
            }
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !IsDisposed && tray != null)
            {
                if (activeId != 0 && IsHandleCreated)
                    WindowsInput.UnregisterHotKey(Handle, activeId);
                tray.Visible = false;
                tray.ContextMenuStrip.Dispose();
                tray.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
