using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GlanceMonitor {
    static class Program {
        [STAThread]
        static void Main() {
            bool first;
            using (var instance = new Mutex(true, @"Local\GlanceMonitor-Prototype", out first)) {
                if (!first) return;
                Native.EnableDpi();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (var form = new Overlay()) Application.Run(form);
            }
        }
    }

    sealed class Overlay : Form {
        const int ExStyle = -20, Transparent = 0x20, ToolWindow = 0x80, NoActivate = 0x08000000, Layered = 0x80000;
        static readonly string SettingsPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GlanceMonitor", "position.txt");
        static readonly string AppearancePath = Path.Combine(Path.GetDirectoryName(SettingsPath), "appearance.txt");
        static readonly string[] Labels = { "CPU", "GPU", "MEM", "DISK" };
        static readonly Color Dim = Color.FromArgb(176, 181, 193);
        static readonly Color Value = Color.FromArgb(241, 243, 247);
        static readonly Color Hot = Color.FromArgb(255, 191, 113);
        readonly NotifyIcon tray;
        readonly Icon appIcon;
        readonly ContextMenuStrip menu;
        readonly ToolStripMenuItem disableClickThrough, startAtSignIn, useThisCopy;
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly System.Windows.Forms.Timer statusTimer = new System.Windows.Forms.Timer { Interval = 500 };
        double?[] rates = new double?[4];
        bool interactive, dragging, editingAppearance;
        Point grab, dragStart;
        Rectangle resizeStart, resizeArea, dragOriginalBounds;
        Corner resizeCorner;
        bool dragMoved;
        int displayGeneration, dragGeneration;
        volatile bool displayDirty = true;
        DisplayArea[] displays = new DisplayArea[0];
        DateTime lastIdentityRead;
        PositionPreference preferred = PositionPreference.Load(SettingsPath);
        float dpiScale = 1, scale = 1;
        Appearance appearance = Appearance.Load(AppearancePath);
        Font labelFont, valueFont;

        public Overlay() {
            Text = "Glance Monitor";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            TopMost = true;
            menu = new ContextMenuStrip();
            menu.Opening += delegate(object sender, System.ComponentModel.CancelEventArgs e) {
                if (editingAppearance) e.Cancel = true;
                else RefreshStartupMenu();
            };
            menu.Items.Add("Appearance...", null, delegate { EditAppearance(); });
            disableClickThrough = new ToolStripMenuItem("Disable click-through", null, delegate {
                SetInteractive(!interactive);
            });
            menu.Items.Add(disableClickThrough);
            startAtSignIn = new ToolStripMenuItem("Start at sign-in", null, delegate { ChangeStartup(false); });
            useThisCopy = new ToolStripMenuItem("Use this copy at sign-in", null, delegate { ChangeStartup(true); })
                { Visible = false };
            menu.Items.Add(startAtSignIn);
            menu.Items.Add(useThisCopy);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Exit", null, delegate { Close(); });
            appIcon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            tray = new NotifyIcon { Icon = appIcon ?? SystemIcons.Information, Text = "Glance Monitor", ContextMenuStrip = menu, Visible = true };
            SystemEvents.DisplaySettingsChanged += DisplaySettingsChanged;
            Rescale(1);
            Place();
            statusTimer.Tick += delegate { TickWindow(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams {
            get {
                var cp = base.CreateParams;
                cp.ExStyle |= ToolWindow | Layered;
                if (!interactive) cp.ExStyle |= Transparent | NoActivate;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e) {
            base.OnHandleCreated(e);
            RenderOverlay();
        }

        protected override void OnVisibleChanged(EventArgs e) {
            base.OnVisibleChanged(e);
            if (Visible) RenderOverlay();
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
        protected override void OnPaint(PaintEventArgs e) { }

        protected override void OnShown(EventArgs e) {
            base.OnShown(e);
            var dpi = Native.GetDpiForWindow(Handle);
            Rescale(dpi == 0 ? 1 : dpi / 96f);
            Place();
            RenderOverlay();
            statusTimer.Start();
            Sample(stop.Token);
        }

        void Sample(CancellationToken token) {
            Task.Run(async delegate {
                using (var input = new Metrics()) {
                    while (!token.IsCancellationRequested) {
                        var result = input.Collect();
                        if (token.IsCancellationRequested) return;
                        try { BeginInvoke((Action)(() => { rates = result; if (Visible) RenderOverlay(); })); }
                        catch (InvalidOperationException) { return; }
                        try { await Task.Delay(1000, token).ConfigureAwait(false); }
                        catch (OperationCanceledException) { return; }
                    }
                }
            });
        }

        void Rescale(float next) {
            if (next <= 0) next = 1;
            dpiScale = next;
            ClientSize = new Size(DevicePx(appearance.Width), DevicePx(appearance.Height));
            FitFonts(ClientSize);
        }
        void FitFonts(Size size) {
            float next = Math.Min(size.Width / (float)Appearance.DefaultWidth,
                size.Height / (float)Appearance.DefaultHeight);
            if (labelFont != null && Math.Abs(scale - next) < .001) return;
            scale = next;
            if (labelFont != null) labelFont.Dispose();
            if (valueFont != null) valueFont.Dispose();
            labelFont = new Font("Segoe UI", 11 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            valueFont = new Font("Consolas", 16 * scale, FontStyle.Regular, GraphicsUnit.Pixel);
        }
        int Px(float v) { return (int)Math.Round(v * scale); }
        int DevicePx(float v) { return (int)Math.Round(v * dpiScale); }

        void RenderOverlay() {
            if (!IsHandleCreated || labelFont == null || valueFont == null) return;
            var size = ClientSize;
            LayerSurface.Present(Handle, size, g => DrawOverlay(g, size));
        }

        void DrawOverlay(Graphics g, Size size) {
            g.CompositingMode = CompositingMode.SourceCopy;
            g.Clear(Color.FromArgb(appearance.BackgroundAlpha(interactive), 27, 30, 36));
            g.CompositingMode = CompositingMode.SourceOver;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            using (var left = (StringFormat)StringFormat.GenericTypographic.Clone())
            using (var right = (StringFormat)StringFormat.GenericTypographic.Clone())
            using (var dimText = new SolidBrush(Dim))
            using (var valueText = new SolidBrush(Value))
            using (var hotText = new SolidBrush(Hot)) {
                left.LineAlignment = right.LineAlignment = StringAlignment.Center;
                right.Alignment = StringAlignment.Far;
                for (int i = 0; i < Labels.Length; i++) {
                    var pad = Px(13);
                    float rowHeight = (size.Height - 2 * Px(8)) / 4f;
                    var row = new RectangleF(pad, Px(8) + rowHeight * i, size.Width - 2 * pad, rowHeight);
                    g.DrawString(Labels[i], labelFont, dimText, row, left);
                    int n = rates[i].HasValue ? (int)Math.Round(rates[i].Value, MidpointRounding.AwayFromZero) : -1;
                    g.DrawString(n < 0 ? "—" : n.ToString(CultureInfo.InvariantCulture) + "%",
                        valueFont, n >= 85 ? hotText : valueText, row, right);
                }
            }
        }

        static bool StartupError(Exception error) {
            return error is IOException || error is UnauthorizedAccessException ||
                error is SecurityException || error is InvalidOperationException || error is ArgumentException;
        }

        void RefreshStartupMenu() {
            try {
                var state = Startup.GetStatus(Application.ExecutablePath);
                startAtSignIn.Checked = state == StartupStatus.ThisCopy || state == StartupStatus.OtherCopy;
                startAtSignIn.Enabled = state != StartupStatus.Conflict;
                startAtSignIn.Text = state == StartupStatus.OtherCopy ? "Start at sign-in (another copy)" :
                    state == StartupStatus.Conflict ? "Start at sign-in (entry conflict)" : "Start at sign-in";
                useThisCopy.Visible = state == StartupStatus.OtherCopy;
            } catch (Exception error) {
                if (!StartupError(error)) throw;
                startAtSignIn.Checked = false;
                startAtSignIn.Enabled = false;
                startAtSignIn.Text = "Start at sign-in (unavailable)";
                useThisCopy.Visible = false;
            }
        }

        void ChangeStartup(bool updatePath) {
            try {
                var state = Startup.GetStatus(Application.ExecutablePath);
                if (updatePath && state != StartupStatus.OtherCopy) return;
                Startup.SetEnabled(Application.ExecutablePath, updatePath || state == StartupStatus.Off);
            } catch (Exception error) {
                if (!StartupError(error)) throw;
                var reason = error is InvalidOperationException ? error.Message : "Windows denied access to the startup settings.";
                MessageBox.Show(reason, "Glance Monitor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            } finally {
                RefreshStartupMenu();
            }
        }

        void EditAppearance() {
            if (editingAppearance) return;
            FinishDrag(false);
            var initial = appearance;
            var anchor = Bounds;
            bool applied = false;
            editingAppearance = true;
            ApplyVisibility();
            try {
                using (var dialog = new AppearanceDialog(initial, PreviewAppearance)) {
                    var dialogArea = Screen.FromRectangle(anchor).WorkingArea;
                    dialog.StartPosition = FormStartPosition.Manual;
                    dialog.Location = new Point(dialogArea.Left + Math.Max(0, (dialogArea.Width - dialog.Width) / 2),
                        dialogArea.Top + Math.Max(0, (dialogArea.Height - dialog.Height) / 2));
                    if (dialog.ShowDialog() == DialogResult.OK) {
                        try {
                            dialog.SelectedAppearance.Save(AppearancePath);
                            applied = true;
                        } catch (IOException) {
                            ShowSaveError();
                        } catch (UnauthorizedAccessException) {
                            ShowSaveError();
                        }
                    }
                }
            } finally {
                if (!applied) PreviewAppearance(initial);
                editingAppearance = false;
                ApplyVisibility();
            }
        }

        static void ShowSaveError() {
            MessageBox.Show("Appearance could not be saved. The previous settings were kept.",
                "Glance Monitor", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        void PreviewAppearance(Appearance next) {
            // Transparency edits do not move the widget or save its position.
            appearance = next;
            RenderOverlay();
        }

        void SetInteractive(bool enabled) {
            FinishDrag(false);
            interactive = enabled;
            disableClickThrough.Checked = enabled;
            SetClickThrough(!enabled);
            Cursor = enabled ? Cursors.SizeAll : Cursors.Default;
            RenderOverlay();
            ApplyVisibility();
        }

        void FinishDrag(bool completed) {
            if (!dragging) return;
            var areas = RefreshDisplays();
            bool changed = completed && dragMoved && dragGeneration == displayGeneration
                && dragOriginalBounds != Bounds;
            bool resizing = resizeCorner != Corner.None;
            dragging = false;
            Capture = false;
            resizeCorner = Corner.None;
            if (changed) {
                var screen = Screen.FromRectangle(Bounds);
                var target = areas.FirstOrDefault(d => d.Name == screen.DeviceName);
                if (target != null) {
                    PlaceInside(target.Work);
                    if (resizing && ClientSize != dragOriginalBounds.Size) {
                        appearance = new Appearance(appearance.Transparency,
                            (int)Math.Round(ClientSize.Width / dpiScale), (int)Math.Round(ClientSize.Height / dpiScale));
                        try { appearance.Save(AppearancePath); }
                        catch (IOException) { WarnSizeNotSaved(); }
                        catch (UnauthorizedAccessException) { WarnSizeNotSaved(); }
                    }
                    if (preferred.ShouldRemember(target, dragOriginalBounds, Bounds, resizing))
                        SavePosition(PositionPreference.Capture(target, Bounds, dpiScale));
                }
            }
            // Capture loss or a topology change cancels the unfinished drag.
            // Neither is permission to save an OS-selected fallback location.
            Rescale(dpiScale);
            Place();
            RenderOverlay();
        }
        void WarnSizeNotSaved() {
            tray.ShowBalloonTip(3000, "Glance Monitor", "The new widget size could not be saved.", ToolTipIcon.Warning);
        }
        void SetClickThrough(bool pass) {
            int old = Native.GetWindowLongW(Handle, ExStyle);
            int flags = Transparent | NoActivate;
            int next = pass ? old | flags : old & ~flags;
            if (old != next) {
                Native.SetWindowLongW(Handle, ExStyle, next);
                Native.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, 0x37); // no size/move/z-order/activation; frame changed
            }
        }
        Corner HitCorner(Point p) { return ResizeGeometry.Hit(p, ClientSize, DevicePx(14)); }
        void UpdateCursor(Corner c) {
            switch (c) {
                case Corner.Top | Corner.Left:
                case Corner.Bottom | Corner.Right:
                    Cursor = Cursors.SizeNWSE; break;
                case Corner.Top | Corner.Right:
                case Corner.Bottom | Corner.Left:
                    Cursor = Cursors.SizeNESW; break;
                default:
                    Cursor = Cursors.SizeAll; break;
            }
        }
        protected override void OnMouseDown(MouseEventArgs e) {
            base.OnMouseDown(e);
            if (!interactive || e.Button != MouseButtons.Left) return;
            var point = System.Windows.Forms.Cursor.Position;
            grab = new Point(point.X - Left, point.Y - Top);
            dragStart = point;
            RefreshDisplays();
            dragGeneration = displayGeneration;
            dragMoved = false;
            dragOriginalBounds = Bounds;
            resizeCorner = HitCorner(e.Location);
            resizeStart = Bounds;
            resizeArea = Screen.FromRectangle(Bounds).WorkingArea;
            UpdateCursor(resizeCorner);
            dragging = true;
            Capture = true;
        }
        void UpdateDrag() {
            var point = System.Windows.Forms.Cursor.Position;
            if (resizeCorner == Corner.None) {
                var nextLocation = new Point(point.X - grab.X, point.Y - grab.Y);
                if (nextLocation != Location) { dragMoved = true; Location = nextLocation; }
                return;
            }
            var next = ResizeGeometry.Drag(resizeStart, resizeCorner,
                new Point(point.X - dragStart.X, point.Y - dragStart.Y), resizeArea,
                new Size(DevicePx(Appearance.MinWidth), DevicePx(Appearance.MinHeight)),
                new Size(DevicePx(Appearance.MaxWidth), DevicePx(Appearance.MaxHeight)));
            if (next == Bounds) return;
            dragMoved = true;
            Bounds = next;
            FitFonts(ClientSize);
            RenderOverlay();
        }
        protected override void OnMouseMove(MouseEventArgs e) {
            base.OnMouseMove(e);
            if (!interactive) return;
            if (dragging) UpdateDrag();
            else UpdateCursor(HitCorner(e.Location));
        }
        protected override void OnMouseUp(MouseEventArgs e) {
            base.OnMouseUp(e);
            if (dragging && e.Button == MouseButtons.Left) {
                UpdateDrag();
                FinishDrag(true);
            }
        }
        protected override void OnMouseCaptureChanged(EventArgs e) {
            base.OnMouseCaptureChanged(e);
            // Defer ending the drag so a queued MouseUp can save the final pointer position.
            if (dragging && !Capture && !Disposing && !IsDisposed && IsHandleCreated)
                BeginInvoke((Action)(() => { if (dragging && !Capture) FinishDrag(false); }));
        }

        void DisplaySettingsChanged(object sender, EventArgs e) { displayDirty = true; }

        DisplayArea[] RefreshDisplays() {
            var screens = Screen.AllScreens;
            bool changed = displayDirty || screens.Length != displays.Length
                || screens.Any(s => !displays.Any(d => d.Name == s.DeviceName
                    && d.Bounds == s.Bounds && d.Work == s.WorkingArea));
            // A failed device lookup during reconnect must be retried, but
            // not on every timer tick while the preferred monitor is absent.
            bool retryIdentity = !String.IsNullOrEmpty(preferred.Identity) && !displays.Any(preferred.Matches)
                && (DateTime.UtcNow - lastIdentityRead).TotalSeconds >= 5;
            if (changed || retryIdentity) {
                displayDirty = false;
                lastIdentityRead = DateTime.UtcNow;
                var next = screens.Select(s => new DisplayArea(s.DeviceName,
                    Native.MonitorIdentity(s.DeviceName), s.Bounds, s.WorkingArea)).ToArray();
                if (changed || next.Any(n => !displays.Any(d => d.Name == n.Name && d.Identity == n.Identity)))
                    displayGeneration++;
                displays = next;
            }
            return displays;
        }
        void SavePosition(PositionPreference next) {
            preferred = next;
            try { preferred.Save(SettingsPath); }
            catch (IOException) { WarnPositionNotSaved(); }
            catch (UnauthorizedAccessException) { WarnPositionNotSaved(); }
        }
        void WarnPositionNotSaved() {
            tray.ShowBalloonTip(3000, "Glance Monitor", "The widget position could not be saved.", ToolTipIcon.Warning);
        }
        void Place() {
            Place(RefreshDisplays());
        }
        void Place(DisplayArea[] areas) {
            var target = preferred.Target(areas);
            if (target == null) return;
            var migrated = preferred.BindLegacyIdentity(target);
            if (!Object.ReferenceEquals(preferred, migrated)) SavePosition(migrated);
            // Moving across monitors can synchronously deliver WM_DPICHANGED
            // and change the size. Reapply the anchor with the resulting DPI.
            for (int i = 0; i < 2; i++) {
                var next = preferred.Location(target, Size, dpiScale);
                if (Location == next) break;
                Location = next;
            }
        }
        void PlaceInside(Rectangle area) {
            Left = Math.Max(area.Left, Math.Min(Left, area.Right - Width));
            Top = Math.Max(area.Top, Math.Min(Top, area.Bottom - Height));
        }
        void TickWindow() {
            var areas = RefreshDisplays();
            if (dragging && dragGeneration != displayGeneration) FinishDrag(false);
            if (!dragging) Place(areas);
            ApplyVisibility();
        }
        void ApplyVisibility() {
            bool shouldShow = !Native.CoversMonitor(Screen.FromRectangle(Bounds).Bounds, Handle);
            if (shouldShow && !Visible) Show();
            if (!shouldShow && Visible) {
                FinishDrag(false);
                Hide();
            }
        }
        protected override void WndProc(ref Message msg) {
            if (msg.Msg == 0x02E0 && msg.LParam != IntPtr.Zero) {
                var proposed = (Native.Rect)Marshal.PtrToStructure(msg.LParam, typeof(Native.Rect));
                var dpi = (int)(msg.WParam.ToInt64() & 0xffff);
                Rescale(dpi / 96f);
                Location = new Point(proposed.Left, proposed.Top);
                RenderOverlay();
                if (dragging) {
                    var point = System.Windows.Forms.Cursor.Position;
                    grab = new Point(point.X - Left, point.Y - Top);
                    dragStart = point;
                    resizeStart = Bounds;
                    resizeArea = Screen.FromRectangle(Bounds).WorkingArea;
                }
                return;
            }
            base.WndProc(ref msg);
        }
        protected override void OnFormClosed(FormClosedEventArgs e) {
            SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged;
            statusTimer.Stop();
            stop.Cancel();
            tray.Visible = false;
            tray.Dispose();
            if (appIcon != null) appIcon.Dispose();
            menu.Dispose();
            statusTimer.Dispose();
            if (labelFont != null) labelFont.Dispose();
            if (valueFont != null) valueFont.Dispose();
            base.OnFormClosed(e);
        }
    }

    static class Native {
        internal static void EnableDpi() {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch (EntryPointNotFoundException) { SetProcessDPIAware(); }
        }
        internal static bool CoversMonitor(Rectangle screen, IntPtr ourWindow) {
            IntPtr foreground = GetForegroundWindow();
            if (foreground == IntPtr.Zero || foreground == ourWindow || foreground == GetShellWindow()) return false;
            if (IsZoomed(foreground) && (GetWindowLongW(foreground, -16) & 0x00C00000) != 0) return false;
            Rect bounds;
            if (!GetWindowRect(foreground, out bounds)) return false;
            const int g = 2;
            return bounds.Left <= screen.Left + g && bounds.Top <= screen.Top + g &&
                   bounds.Right >= screen.Right - g && bounds.Bottom >= screen.Bottom - g;
        }
        // EDD_GET_DEVICE_INTERFACE_NAME obtains the OS monitor interface,
        // not the session's changeable DISPLAY number. Mirrored/ambiguous
        // devices deliberately fall back to the older logical name format.
        internal static string MonitorIdentity(string screenName) {
            string identity = null;
            for (uint index = 0; ; index++) {
                var device = new DisplayDevice { Size = Marshal.SizeOf(typeof(DisplayDevice)) };
                if (!EnumDisplayDevicesW(screenName, index, ref device, 1)) break;
                if ((device.Flags & 1) == 0 || String.IsNullOrEmpty(device.DeviceId)) continue;
                if (identity != null && !String.Equals(identity, device.DeviceId, StringComparison.OrdinalIgnoreCase))
                    return null;
                identity = device.DeviceId;
            }
            return identity;
        }
        [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)]
        struct DisplayDevice {
            internal int Size;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=32)] internal string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] internal string DeviceString;
            internal uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] internal string DeviceId;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst=128)] internal string DeviceKey;
        }
        [DllImport("user32.dll", CharSet=CharSet.Unicode, ExactSpelling=true)]
        static extern bool EnumDisplayDevicesW(string name, uint index, ref DisplayDevice device, uint flags);
        [StructLayout(LayoutKind.Sequential)]
        internal struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll", ExactSpelling=true)] internal static extern uint GetDpiForWindow(IntPtr hwnd);
        [DllImport("user32.dll", ExactSpelling=true)] internal static extern int GetWindowLongW(IntPtr hwnd, int index);
        [DllImport("user32.dll", ExactSpelling=true)] internal static extern int SetWindowLongW(IntPtr hwnd, int index, int value);
        [DllImport("user32.dll", ExactSpelling=true)] internal static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int w, int h, uint flags);
        [DllImport("user32.dll", ExactSpelling=true)] static extern bool SetProcessDpiAwarenessContext(IntPtr context);
        [DllImport("user32.dll", ExactSpelling=true)] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll", ExactSpelling=true)] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", ExactSpelling=true)] static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", ExactSpelling=true)] static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll", ExactSpelling=true)] static extern bool GetWindowRect(IntPtr hwnd, out Rect bounds);
    }
}
