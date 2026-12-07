using System;
using System.Globalization;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace XbzTimer
{
    public partial class MainWindow : Window
    {
        // ---- colours -------------------------------------------------------
        static readonly Color ColAccent = Color.FromRgb(0x6C, 0x5C, 0xE7); // running
        static readonly Color ColWarn   = Color.FromRgb(0xF0, 0x8A, 0x24); // last minute
        static readonly Color ColDone   = Color.FromRgb(0xE0, 0x3E, 0x4E); // finished
        static readonly Color ColPaused = Color.FromRgb(0x6B, 0x72, 0x80); // paused
        static readonly Color ColIdle   = Color.FromRgb(0xE8, 0xEA, 0xF0);

        // ---- state ---------------------------------------------------------
        readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        TimeSpan _duration = TimeSpan.FromMinutes(25);
        TimeSpan _remaining = TimeSpan.FromMinutes(25);
        DateTime _endUtc;
        bool _running;
        bool _finished;
        string _overlayKey = "";

        // ---- taskbar thumbnail buttons ------------------------------------
        ThumbButtonInfo _thumbToggle;
        ThumbButtonInfo _thumbReset;
        static readonly ImageSource IconPlay  = MakeIcon("M 9,5 L 9,27 L 27,16 Z");
        static readonly ImageSource IconPause = MakeIcon("M 7,5 H 13 V 27 H 7 Z M 19,5 H 25 V 27 H 19 Z");
        static readonly ImageSource IconStop  = MakeIcon("M 7,7 H 25 V 25 H 7 Z");

        public MainWindow()
        {
            InitializeComponent();

            _thumbToggle = new ThumbButtonInfo { DismissWhenClicked = false, ImageSource = IconPlay, Description = "Start" };
            _thumbToggle.Click += (s, e) => ToggleStartPause();
            _thumbReset = new ThumbButtonInfo { DismissWhenClicked = false, ImageSource = IconStop, Description = "Reset" };
            _thumbReset.Click += (s, e) => Reset();
            Taskbar.ThumbButtonInfos.Add(_thumbToggle);
            Taskbar.ThumbButtonInfos.Add(_thumbReset);

            _tick.Tick += (s, e) => OnTick();
            SetDuration(TimeSpan.FromMinutes(25));
        }

        // ====================================================================
        //  Timer logic (end-time based, so it never drifts)
        // ====================================================================
        void SetDuration(TimeSpan d)
        {
            _tick.Stop();
            _running = false;
            _finished = false;
            _duration = d;
            _remaining = d;
            Refresh();
        }

        void Start()
        {
            if (_finished) Reset();
            if (_remaining <= TimeSpan.Zero) return;
            _endUtc = DateTime.UtcNow + _remaining;
            _running = true;
            _tick.Start();
            Refresh();
        }

        void Pause()
        {
            if (!_running) return;
            _remaining = _endUtc - DateTime.UtcNow;
            if (_remaining < TimeSpan.Zero) _remaining = TimeSpan.Zero;
            _running = false;
            _tick.Stop();
            Refresh();
        }

        void Reset()
        {
            _tick.Stop();
            _running = false;
            _finished = false;
            _remaining = _duration;
            StopFlash();
            Refresh();
        }

        void ToggleStartPause()
        {
            if (_running) Pause(); else Start();
        }

        void OnTick()
        {
            _remaining = _endUtc - DateTime.UtcNow;
            if (_remaining <= TimeSpan.Zero) Finish();
            else Refresh();
        }

        void Finish()
        {
            _tick.Stop();
            _running = false;
            _finished = true;
            _remaining = TimeSpan.Zero;
            Refresh();
            Flash();
            PlayAlarm();
        }

        // ====================================================================
        //  UI + taskbar refresh
        // ====================================================================
        void Refresh()
        {
            int secs = _finished ? 0 : (int)Math.Ceiling(Math.Max(0, _remaining.TotalSeconds));
            string time = FormatTime(secs);

            bool idle = !_running && !_finished && _remaining == _duration;
            bool paused = !_running && !_finished && !idle;

            Color c = _finished ? ColDone
                    : paused ? ColPaused
                    : idle ? ColIdle
                    : (secs < 60 ? ColWarn : ColAccent);

            txtTime.Text = time;
            txtTime.Foreground = new SolidColorBrush(c);

            btnMain.Content = _running ? "Pause" : paused ? "Resume" : _finished ? "Restart" : "Start";
            btnMain.Background = new SolidColorBrush(_running ? Color.FromRgb(0xB4, 0x6A, 0x12) : ColAccent);

            Title = _finished ? "Time's up! - XBZ Timer"
                  : idle ? "XBZ Timer"
                  : time + " - XBZ Timer";

            // progress bar on the taskbar button
            if (idle)
            {
                Taskbar.ProgressState = TaskbarItemProgressState.None;
            }
            else if (_finished)
            {
                Taskbar.ProgressState = TaskbarItemProgressState.Error;
                Taskbar.ProgressValue = 1;
            }
            else
            {
                Taskbar.ProgressState = paused ? TaskbarItemProgressState.Paused : TaskbarItemProgressState.Normal;
                double frac = 1.0 - (_remaining.TotalSeconds / _duration.TotalSeconds);
                Taskbar.ProgressValue = Math.Min(1, Math.Max(0, frac));
            }

            // countdown badge on the taskbar icon (only redraw when it changes)
            string label = _finished ? "!"
                         : secs > 5940 ? ((int)Math.Ceiling(secs / 3600.0)).ToString(CultureInfo.InvariantCulture) + "h"
                         : secs >= 60 ? ((int)Math.Ceiling(secs / 60.0)).ToString(CultureInfo.InvariantCulture)
                         : secs.ToString(CultureInfo.InvariantCulture);
            string key = idle ? "" : label + "|" + c.ToString();
            if (key != _overlayKey)
            {
                _overlayKey = key;
                Taskbar.Overlay = idle ? null : MakeBadge(label, c);
            }

            _thumbToggle.ImageSource = _running ? IconPause : IconPlay;
            _thumbToggle.Description = _running ? "Pause" : "Start";
        }

        static string FormatTime(int secs)
        {
            int h = secs / 3600, m = (secs % 3600) / 60, s = secs % 60;
            return h > 0
                ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", h, m, s)
                : string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", m, s);
        }

        // ====================================================================
        //  Drawing helpers (pure WPF, no System.Drawing needed)
        // ====================================================================
        static ImageSource MakeBadge(string text, Color bg)
        {
            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawRoundedRectangle(new SolidColorBrush(bg), null, new Rect(0, 0, 32, 32), 8, 8);
                double size = text.Length >= 3 ? 15 : text.Length == 2 ? 21 : 25;
                var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                    size, Brushes.White, 1.0);
                dc.DrawText(ft, new Point((32 - ft.Width) / 2, (32 - ft.Height) / 2));
            }
            var rtb = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        static ImageSource MakeIcon(string pathData)
        {
            var dv = new DrawingVisual();
            using (DrawingContext dc = dv.RenderOpen())
            {
                dc.DrawGeometry(Brushes.White, null, Geometry.Parse(pathData));
            }
            var rtb = new RenderTargetBitmap(32, 32, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        // ====================================================================
        //  Alarm: sound + flashing taskbar button
        // ====================================================================
        async void PlayAlarm()
        {
            for (int i = 0; i < 3; i++)
            {
                SystemSounds.Exclamation.Play();
                await Task.Delay(900);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct FLASHWINFO
        {
            public uint cbSize;
            public IntPtr hwnd;
            public uint dwFlags;
            public uint uCount;
            public uint dwTimeout;
        }

        [DllImport("user32.dll")]
        static extern bool FlashWindowEx(ref FLASHWINFO pwfi);

        void Flash()
        {
            DoFlash(0x3 | 0xC); // FLASHW_ALL | FLASHW_TIMERNOFG: flash until the window is focused
        }

        void StopFlash()
        {
            DoFlash(0); // FLASHW_STOP
        }

        void DoFlash(uint flags)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            var fi = new FLASHWINFO
            {
                cbSize = (uint)Marshal.SizeOf(typeof(FLASHWINFO)),
                hwnd = hwnd,
                dwFlags = flags,
                uCount = uint.MaxValue,
                dwTimeout = 0
            };
            FlashWindowEx(ref fi);
        }

        // ====================================================================
        //  UI events
        // ====================================================================
        void Preset_Click(object sender, RoutedEventArgs e)
        {
            int mins = int.Parse((string)((Button)sender).Tag, CultureInfo.InvariantCulture);
            txtCustom.Text = mins.ToString(CultureInfo.InvariantCulture);
            SetDuration(TimeSpan.FromMinutes(mins));
            Start();
        }

        void Main_Click(object sender, RoutedEventArgs e) { ToggleStartPause(); }
        void Reset_Click(object sender, RoutedEventArgs e) { Reset(); }
        void Top_Click(object sender, RoutedEventArgs e) { Topmost = chkTop.IsChecked == true; }

        void Window_Activated(object sender, EventArgs e) { if (_finished) StopFlash(); }

        void Custom_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            if (TryParseDuration(txtCustom.Text, out TimeSpan d))
            {
                SetDuration(d);
                Start();
                Keyboard.ClearFocus();
                Focus();
            }
            else
            {
                txtCustom.SelectAll();
                SystemSounds.Beep.Play();
            }
        }

        void Window_KeyDown(object sender, KeyEventArgs e)
        {
            if (Keyboard.FocusedElement is TextBox) return;
            if (e.Key == Key.Space) { ToggleStartPause(); e.Handled = true; }
            else if (e.Key == Key.Escape) { Reset(); e.Handled = true; }
        }

        // "25" = minutes, "1:30" = mm:ss, "1:00:00" = h:mm:ss
        static bool TryParseDuration(string text, out TimeSpan result)
        {
            result = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] parts = text.Trim().Split(':');
            int[] n = new int[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (!int.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out n[i])) return false;
            }
            long total;
            if (n.Length == 1) total = n[0] * 60L;
            else if (n.Length == 2) total = n[0] * 60L + n[1];
            else if (n.Length == 3) total = n[0] * 3600L + n[1] * 60L + n[2];
            else return false;
            if (total <= 0 || total > 99L * 3600) return false;
            result = TimeSpan.FromSeconds(total);
            return true;
        }
    }
}
