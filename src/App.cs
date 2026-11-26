using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Management;
using System.Threading;
using System.Windows;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

namespace ClawAmbilight
{
    /// <summary>Entry point: single instance, tray icon, settings file watcher, engine lifetime.
    /// "--tray" starts hidden (autostart). A second launch shows the existing window.</summary>
    public sealed class App : Application
    {
        const string InstanceMutex = "Local\\ClawAmbilightApp";
        const string ShowEvent = "Local\\ClawAmbilightShow";
        const string QuitEvent = "Local\\ClawAmbilightQuit";  // "--quit": graceful exit, LEDs off
        const string PythonMutex = "Global\\MSIClawAmbilightSingletonMutex"; // keeps claw_ambilight.py from starting

        public static Engine Engine = null!;
        static Mutex? _mutex, _pyMutex;
        Forms.NotifyIcon _tray = null!;
        Forms.ToolStripMenuItem _trayToggle = null!, _traySettings = null!, _trayExit = null!;
        readonly List<Forms.ToolStripMenuItem> _trayModes = new();
        MainWindow? _win;  // only while the settings window is open

        [System.Runtime.InteropServices.DllImport("kernel32.dll")]
        static extern bool SetProcessWorkingSetSize(IntPtr process, nint min, nint max);
        System.Windows.Interop.HwndSource? _power;
        FileSystemWatcher? _watcher;
        public static DateTime IgnoreWatcherUntil;

        [STAThread]
        public static void Main(string[] args)
        {
            int ri = Array.IndexOf(args, "--render");
            if (ri >= 0 && ri + 1 < args.Length)
            {
                string variant = "";
                string? forceLang = null;
                for (int i = ri + 2; i < args.Length; i++)
                {
                    if (args[i] == "--ru" || args[i] == "ru") forceLang = "ru";
                    else if (args[i] == "--en" || args[i] == "en") forceLang = "en";
                    else variant = args[i];
                }
                Render(args[ri + 1], variant, forceLang);
                return;
            }
            int ai = Array.IndexOf(args, "--set-autostart");  // --set-autostart on|off: the installer, no window
            if (ai >= 0 && ai + 1 < args.Length) { Autostart.Apply(args[ai + 1] == "on"); return; }
            _mutex = new Mutex(true, InstanceMutex, out bool first);
            bool quit = Array.IndexOf(args, "--quit") >= 0;
            if (!first)
            {
                if (Array.IndexOf(args, "--tray") >= 0) return;  // autostart while already running: stay silent
                Responsive.AllowForeground();
                try { EventWaitHandle.OpenExisting(quit ? QuitEvent : ShowEvent).Set(); } catch { }
                if (quit)  // wait until the running copy has really exited (uninstaller deletes the exe next)
                {
                    try { _mutex.WaitOne(5000); }
                    catch (AbandonedMutexException) { }  // the owner exited without releasing: done
                }
                return;
            }
            if (quit) return;  // nothing running
            StopPythonVersion();
            _pyMutex = new Mutex(true, PythonMutex, out _);
            var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Startup += (_, _) => app.Start(Array.IndexOf(args, "--tray") >= 0);
            app.Run();
        }

        /// <summary>Draws the settings window to a PNG without showing it (UI checks). Optional
        /// "static" / "battery" variants switch the visible state.</summary>
        static void Render(string png, string variant, string? forceLang = null)
        {
            var app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.Startup += (_, _) =>
            {
                var s = Settings.Load();
                if (forceLang != null) s.Language = forceLang;
                Lang.Apply(app.Resources, s.Language);
                if (variant == "ambient") s.Mode = LightMode.Ambient;
                if (variant is "static" or "picker") { s.Mode = LightMode.Static; s.StaticLeft = Settings.JoyConBlue; s.StaticRight = Settings.JoyConRed; s.BrightnessSource = BrightnessSource.Manual; s.Brightness = 60; }
                if (variant == "buttons") { s.Mode = LightMode.Buttons; s.ButtonsColor = Settings.JoyConRed; s.BrightnessSource = BrightnessSource.Manual; s.Brightness = 60; }
                Engine = new Engine(s, run: false);
                float[] demo = { 255, 80, 40, 255, 140, 0, 60, 200, 255, 120, 60, 255, 40, 220, 120, 0, 160, 255, 255, 40, 120, 250, 200, 40, 60, 200, 255 };
                if (variant == "buttons") { Array.Clear(demo); demo[24] = 255; demo[25] = 60; demo[26] = 40; }
                if (variant == "static")
                    for (int i = 0; i < 9; i++)
                    {
                        bool left = i is >= 4 and <= 7;
                        demo[i * 3] = left ? 10 : 255; demo[i * 3 + 1] = left ? 185 : 60; demo[i * 3 + 2] = left ? 230 : 40;
                    }
                Array.Copy(demo, Engine.Current, 27);
                Engine.Status = EngineStatus.None;
                var w = new MainWindow();
                bool narrow = variant == "narrow";  // the portrait Claw layout, 690 DIP wide
                if (narrow) Responsive.Preview(w, true);
                var root = (System.Windows.FrameworkElement)w.Content;
                w.Content = null;
                w.RenderPreviewOnce();
                var holder = new System.Windows.Controls.Border { Background = System.Windows.Media.Brushes.DimGray };
                if (narrow) holder.Width = 690;  // the real window takes the full width, not just what it needs
                foreach (var k in w.Resources.Keys) holder.Resources[k] = w.Resources[k];  // styles and theme brushes
                holder.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "Fg");
                holder.SetValue(System.Windows.Documents.TextElement.FontFamilyProperty, new System.Windows.Media.FontFamily("Segoe UI Variable Text, Segoe UI"));
                holder.SetValue(System.Windows.Documents.TextElement.FontSizeProperty, 13.0);
                holder.Child = variant == "picker" ? w.PickerLeft.TakePopupContent() : root;
                holder.Measure(new System.Windows.Size(variant == "picker" ? 300 : narrow ? 690 : 840, double.PositiveInfinity));
                holder.Arrange(new System.Windows.Rect(holder.DesiredSize));
                holder.UpdateLayout();
                var bmp = new System.Windows.Media.Imaging.RenderTargetBitmap((int)holder.ActualWidth, (int)holder.ActualHeight, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                bmp.Render(holder);
                var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
                enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
                using (var f = File.Create(png)) enc.Save(f);
                app.Shutdown();
            };
            app.Run();
        }

        static void StopPythonVersion()
        {
            try
            {
                using var q = new ManagementObjectSearcher("SELECT ProcessId, CommandLine FROM Win32_Process WHERE Name LIKE 'python%'");
                foreach (ManagementObject o in q.Get())
                    if ((o["CommandLine"] as string ?? "").Contains("claw_ambilight", StringComparison.OrdinalIgnoreCase))
                    {
                        Process.GetProcessById(Convert.ToInt32(o["ProcessId"])).Kill();
                        Log.Write("stopped the Python ambilight");
                    }
            }
            catch (Exception e) { Log.Write("stop python: " + e.Message); }
        }

        void Start(bool hidden)
        {
            var s = Settings.Load();
            if (!File.Exists(Settings.FilePath))
            {
                s.Autostart = Autostart.IsSet();  // first run: keep what the installer's checkbox decided
                s.Save();
            }
            Autostart.Apply(s.Autostart);
            Lang.Apply(Resources, s.Language);
            Engine = new Engine(s);
            _power = ClawAmbilight.MainWindow.CreatePowerWindow();  // display on/off -> pause, without any window open

            _tray = new Forms.NotifyIcon { Icon = MakeIcon(), Visible = true };
            _tray.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) ShowWindow(); };
            _tray.ContextMenuStrip = BuildMenu();
            RefreshTrayTexts();
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += (_, e) => Dispatcher.Invoke(() =>
            {
                if (e.Category == Microsoft.Win32.UserPreferenceCategory.Locale || Lang.Preference == "auto")
                {
                    if (Lang.Apply(Resources, Engine.Settings.Language))
                    {
                        RefreshTrayTexts();
                        _win?.RefreshLanguage();
                    }
                }
            });

            _watcher = new FileSystemWatcher(Settings.Dir, "settings.json") { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName };
            _watcher.Changed += (_, _) => OnExternalChange();
            _watcher.Renamed += (_, _) => OnExternalChange();
            _watcher.EnableRaisingEvents = true;

            var showSignal = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEvent);
            new Thread(() => { while (showSignal.WaitOne()) Dispatcher.Invoke(ShowWindow); }) { IsBackground = true }.Start();
            var quitSignal = new EventWaitHandle(false, EventResetMode.AutoReset, QuitEvent);
            new Thread(() => { quitSignal.WaitOne(); Dispatcher.Invoke(Quit); }) { IsBackground = true }.Start();

            if (!hidden) ShowWindow();
            else
            {
                // started to the tray: WPF's start-up allocations (~280 MB) are not needed until the window opens
                var trim = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
                trim.Tick += (_, _) =>
                {
                    trim.Stop();
                    GC.Collect();
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, -1, -1);
                };
                trim.Start();
            }
        }

        void OnExternalChange()
        {
            if (DateTime.Now < IgnoreWatcherUntil) return;
            Thread.Sleep(150);  // let the writer finish
            Dispatcher.Invoke(() =>
            {
                var s = Settings.Load();
                Engine.Settings = s;
                Autostart.Apply(s.Autostart);
                Lang.Apply(Resources, s.Language);
                RefreshTrayTexts();
                _win?.LoadFrom(s);
                Log.Write("settings changed externally");
            });
        }

        /// <summary>Called by the window and the tray menu.</summary>
        public static void Apply(Settings s)
        {
            Engine.Settings = s;
            IgnoreWatcherUntil = DateTime.Now.AddMilliseconds(800);
            try { s.Save(); } catch (Exception e) { Log.Write("save: " + e.Message); }
            Autostart.Apply(s.Autostart);
        }

        void ShowWindow()
        {
            var opening = Stopwatch.StartNew();
            if (_win == null)
            {
                _win = new MainWindow();
                _win.Closed += (_, _) =>
                {
                    _win = null;
                    GC.Collect();  // give the window's buffers back now, not at some later collection
                    GC.WaitForPendingFinalizers();
                    GC.Collect();
                    // WPF keeps ~80 MB of native render buffers after the first window; nothing uses them
                    // while the window is closed, so let Windows page them out of RAM
                    SetProcessWorkingSetSize(Process.GetCurrentProcess().Handle, -1, -1);
                };
            }
            if (!_win.IsVisible)
            {
                EventHandler? shown = null;  // how long the user waits, kept in the log: first opens are the slow ones
                shown = (_, _) => { Log.Write($"window on screen after {opening.ElapsedMilliseconds} ms"); _win.ContentRendered -= shown; };
                _win.ContentRendered += shown;
            }
            Responsive.BringToFront(_win);
        }

        public void RefreshTrayTexts()
        {
            if (_tray != null)
            {
                string tip = Lang.S("TrayTip");
                _tray.Text = tip.Length > 63 ? tip[..63] : tip;
            }
            if (_trayToggle != null) _trayToggle.Text = Lang.S("TrayToggle");
            foreach (var item in _trayModes)
            {
                if (item.Tag is LightMode lm)
                {
                    item.Text = lm switch
                    {
                        LightMode.Ambient => Lang.S("ModeAmbient"),
                        LightMode.Vibrant => Lang.S("ModeVibrant"),
                        LightMode.Static => Lang.S("ModeStatic"),
                        LightMode.Buttons => Lang.S("ModeButtons"),
                        _ => ""
                    };
                }
            }
            if (_traySettings != null) _traySettings.Text = Lang.S("TraySettings");
            if (_trayExit != null) _trayExit.Text = Lang.S("TrayExit");
        }

        Forms.ContextMenuStrip BuildMenu()
        {
            var m = new Forms.ContextMenuStrip();
            _trayToggle = new Forms.ToolStripMenuItem { CheckOnClick = false };
            _trayToggle.Click += (_, _) => { var s = Engine.Settings.Clone(); s.Enabled = !s.Enabled; Apply(s); _win?.LoadFrom(s); };
            m.Items.Add(_trayToggle);
            m.Items.Add(new Forms.ToolStripSeparator());
            _trayModes.Clear();
            foreach (var mode in new[] { LightMode.Ambient, LightMode.Vibrant, LightMode.Static, LightMode.Buttons })
            {
                var item = new Forms.ToolStripMenuItem { Tag = mode };
                item.Click += (_, _) => { var s = Engine.Settings.Clone(); s.Mode = mode; s.Enabled = true; Apply(s); _win?.LoadFrom(s); };
                _trayModes.Add(item);
                m.Items.Add(item);
            }
            m.Items.Add(new Forms.ToolStripSeparator());
            _traySettings = new Forms.ToolStripMenuItem("", null, (_, _) => ShowWindow());
            _trayExit = new Forms.ToolStripMenuItem("", null, (_, _) => Quit());
            m.Items.Add(_traySettings);
            m.Items.Add(_trayExit);
            m.Opening += (_, _) =>
            {
                RefreshTrayTexts();
                var s = Engine.Settings;
                _trayToggle.Checked = s.Enabled;
                foreach (var mi in _trayModes) if (mi.Tag is LightMode lm) mi.Checked = lm == s.Mode;
            };
            return m;
        }

        public void Quit()
        {
            _tray.Visible = false;
            _tray.Dispose();
            Engine.Dispose();  // turns the LEDs off
            Shutdown();
        }

        static Icon MakeIcon()
        {
            try
            {
                var own = Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
                if (own != null) return new Icon(own, Forms.SystemInformation.SmallIconSize);
            }
            catch { }
            using var bmp = new Bitmap(32, 32);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                using var ring = new LinearGradientBrush(new Rectangle(0, 0, 32, 32), Color.FromArgb(62, 123, 250), Color.FromArgb(229, 72, 77), 45f);
                g.FillEllipse(ring, 2, 2, 28, 28);
                g.FillEllipse(Brushes.Black, 9, 9, 14, 14);
            }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }

    /// <summary>Autostart = the logon task "ClawAmbilight" (see LogonTask: the Run key waits for the desktop in Xbox
    /// mode). The Run key is only a fallback when the task cannot be created; an old Run entry is migrated.</summary>
    static class Autostart
    {
        const string Key = @"Software\Microsoft\Windows\CurrentVersion\Run", Name = "ClawAmbilight";
        static bool? _applied;  // Apply runs on every settings change: schtasks only when the wish changes

        static bool InRun()
        {
            using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key);
            return k?.GetValue(Name) != null;
        }

        public static bool IsSet() => LogonTask.Exists(Name) || InRun();

        public static void Apply(bool on)
        {
            if (_applied == on) return;
            _applied = on;
            try
            {
                bool task = on && LogonTask.Create(Name, Environment.ProcessPath!, "--tray", "Claw stick LEDs follow the screen (tray)");
                if (on && !task) Log.Write("autostart: logon task failed, using the Run key");
                if (!task) LogonTask.Delete(Name);
                using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(Key, true);
                if (k == null) return;
                if (on && !task) k.SetValue(Name, $"\"{Environment.ProcessPath}\" --tray");
                else if (k.GetValue(Name) != null) k.DeleteValue(Name);
            }
            catch (Exception e) { Log.Write("autostart: " + e.Message); }
        }
    }
}
