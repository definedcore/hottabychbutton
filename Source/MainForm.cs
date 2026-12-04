using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using Microsoft.Win32;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace HottabychInternet
{
    public class MainForm : Form
    {
        private string connectionName = "Internet";
        private string actionMode = "Shortcut"; // Shortcut, RasDial, Menu
        private string shortcutPath = "";
        private string state = "Проверка состояния…";
        private bool busy, closing;
        private bool dragging, wasDragged;
        private Point dragCursorStart, dragWindowStart;
        private System.Windows.Forms.Timer statusTimer;
        private ContextMenuStrip menu;
        private NotifyIcon trayIcon;
        private ContextMenuStrip trayMenu;
        private Icon trayImage;
        private bool explicitExit;
        private Image imageOff, imageOn, imageConnect, imagePressed;
        private Image currentImage;
        private const string ConfigPath = "settings.ini";
        private const string StartupRegistryPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "HottabychInternet";

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct RASCONN
        {
            public int dwSize;
            public IntPtr hrasconn;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 257)] public string szEntryName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 17)] public string szDeviceType;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 129)] public string szDeviceName;
        }

        [DllImport("rasapi32.dll", CharSet = CharSet.Auto, EntryPoint = "RasEnumConnections")]
        private static extern uint RasEnumConnections(IntPtr connections, ref uint bufferSize, ref uint count);

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= 0x00080000; // WS_EX_LAYERED: per-pixel alpha
                cp.ExStyle |= 0x00000080; // WS_EX_TOOLWINDOW: no taskbar button
                cp.ExStyle |= 0x08000000; // WS_EX_NOACTIVATE: clicking does not activate the form
                return cp;
            }
        }

        public MainForm()
        {
            LoadSettings();
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = false; // normal z-order: ordinary windows can cover the button
            StartPosition = FormStartPosition.Manual;
            // Do not set BackColor = Color.Transparent: standard WinForms controls reject it.
            // The layered window receives its per-pixel alpha through UpdateLayeredWindow below.
            ClientSize = new Size(buttonSize, buttonSize);
            Location = new Point(_x, _y);
            Cursor = Cursors.Hand;
            Text = "Хоттабыч";

            LoadImages();
            BuildMenu();
            BuildTrayIcon();
            FormClosing += OnMainFormClosing;
            MouseClick += OnMouseClick;
            MouseDown += OnButtonMouseDown;
            MouseMove += OnButtonMouseMove;
            MouseUp += OnButtonMouseUp;

            statusTimer = new System.Windows.Forms.Timer();
            statusTimer.Interval = 5000;
            statusTimer.Tick += delegate { CheckStateAsync(); };
            if (actionMode == "RasDial") statusTimer.Start();
            CheckStateAsync();
        }

        private void LoadSettings()
        {
            string file = Path.Combine(Application.StartupPath, ConfigPath);
            if (!File.Exists(file)) return;
            foreach (string line in File.ReadAllLines(file))
            {
                int p = line.IndexOf('=');
                if (p <= 0) continue;
                string key = line.Substring(0, p).Trim();
                string value = line.Substring(p + 1).Trim();
                if (key == "ConnectionName") connectionName = value;
                else if (key == "ActionMode") actionMode = value;
                else if (key == "ShortcutPath") shortcutPath = value;
                else if (key == "X") { int x; if (Int32.TryParse(value, out x)) _x = x; }
                else if (key == "Y") { int y; if (Int32.TryParse(value, out y)) _y = y; }
                else if (key == "Size") { int z; if (Int32.TryParse(value, out z)) buttonSize = Math.Max(64, Math.Min(480, z)); }
            }
        }

        private int _x = 650, _y = 350;
        private int buttonSize = 300;

        private void SaveSettings()
        {
            string file = Path.Combine(Application.StartupPath, ConfigPath);
            string[] lines = new string[] {
                "ConnectionName=" + connectionName,
                "ActionMode=" + actionMode,
                "ShortcutPath=" + shortcutPath,
                "X=" + Location.X,
                "Y=" + Location.Y,
                "Size=" + buttonSize
            };
            File.WriteAllLines(file, lines);
        }

        private void LoadImages()
        {
            imageOff = LoadImage("button_off.png");
            imageOn = LoadImage("button_on.png");
            imageConnect = LoadImage("button_connect.png");
            imagePressed = LoadImage("button_pressed.png");
            SetImage(imageOff);
        }

        private Image LoadImage(string file)
        {
            string path = Path.Combine(Application.StartupPath, "Resources\\" + file);
            if (!File.Exists(path)) path = Path.Combine(Application.StartupPath, file);
            if (!File.Exists(path)) return null;
            using (Image original = Image.FromFile(path)) return new Bitmap(original);
        }

        private void SetImage(Image img)
        {
            currentImage = img;
            if (IsHandleCreated && currentImage != null)
                UpdateLayeredBitmap();
        }

        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            if (currentImage != null) UpdateLayeredBitmap();
        }

        // Render the PNG into a 32-bit premultiplied-alpha DIB and pass it to
        // UpdateLayeredWindow. Unlike TransparencyKey, this preserves smooth edges
        // without a magenta/black halo.
        private void UpdateLayeredBitmap()
        {
            if (currentImage == null || !IsHandleCreated || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

            using (Bitmap canvas = new Bitmap(ClientSize.Width, ClientSize.Height, PixelFormat.Format32bppPArgb))
            using (Graphics graphics = Graphics.FromImage(canvas))
            {
                graphics.Clear(Color.Transparent);
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.HighQuality;
                graphics.DrawImage(currentImage, new Rectangle(0, 0, canvas.Width, canvas.Height));

                BitmapData data = canvas.LockBits(new Rectangle(0, 0, canvas.Width, canvas.Height),
                    ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
                IntPtr screenDc = IntPtr.Zero, memoryDc = IntPtr.Zero, dib = IntPtr.Zero, bits = IntPtr.Zero, oldObject = IntPtr.Zero;
                try
                {
                    BITMAPINFO info = new BITMAPINFO();
                    info.bmiHeader.biSize = (uint)Marshal.SizeOf(typeof(BITMAPINFOHEADER));
                    info.bmiHeader.biWidth = canvas.Width;
                    info.bmiHeader.biHeight = -canvas.Height; // top-down DIB
                    info.bmiHeader.biPlanes = 1;
                    info.bmiHeader.biBitCount = 32;
                    info.bmiHeader.biCompression = 0; // BI_RGB
                    info.bmiHeader.biSizeImage = (uint)(canvas.Width * canvas.Height * 4);

                    screenDc = GetDC(IntPtr.Zero);
                    memoryDc = CreateCompatibleDC(screenDc);
                    dib = CreateDIBSection(screenDc, ref info, 0, out bits, IntPtr.Zero, 0);
                    if (dib == IntPtr.Zero || bits == IntPtr.Zero) return;

                    byte[] row = new byte[canvas.Width * 4];
                    for (int y = 0; y < canvas.Height; y++)
                    {
                        Marshal.Copy(new IntPtr(data.Scan0.ToInt64() + (long)y * data.Stride), row, 0, row.Length);
                        Marshal.Copy(row, 0, new IntPtr(bits.ToInt64() + (long)y * row.Length), row.Length);
                    }

                    oldObject = SelectObject(memoryDc, dib);
                    POINT destination = new POINT(); destination.x = Left; destination.y = Top;
                    POINT source = new POINT(); source.x = 0; source.y = 0;
                    SIZE size = new SIZE(); size.cx = canvas.Width; size.cy = canvas.Height;
                    BLENDFUNCTION blend = new BLENDFUNCTION();
                    blend.BlendOp = 0; blend.BlendFlags = 0; blend.SourceConstantAlpha = 255; blend.AlphaFormat = 1;
                    UpdateLayeredWindow(Handle, screenDc, ref destination, ref size, memoryDc, ref source, 0, ref blend, 2);
                }
                finally
                {
                    canvas.UnlockBits(data);
                    if (oldObject != IntPtr.Zero && memoryDc != IntPtr.Zero) SelectObject(memoryDc, oldObject);
                    if (dib != IntPtr.Zero) DeleteObject(dib);
                    if (memoryDc != IntPtr.Zero) DeleteDC(memoryDc);
                    if (screenDc != IntPtr.Zero) ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int x; public int y; }
        [StructLayout(LayoutKind.Sequential)] private struct SIZE { public int cx; public int cy; }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] private struct BLENDFUNCTION
        { public byte BlendOp; public byte BlendFlags; public byte SourceConstantAlpha; public byte AlphaFormat; }
        [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFOHEADER
        {
            public uint biSize; public int biWidth; public int biHeight; public short biPlanes; public short biBitCount;
            public uint biCompression; public uint biSizeImage; public int biXPelsPerMeter; public int biYPelsPerMeter;
            public uint biClrUsed; public uint biClrImportant;
        }
        [StructLayout(LayoutKind.Sequential)] private struct BITMAPINFO { public BITMAPINFOHEADER bmiHeader; public uint bmiColors; }

        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr GetDC(IntPtr hwnd);
        [DllImport("user32.dll", SetLastError = true)] private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateCompatibleDC(IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern bool DeleteObject(IntPtr obj);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr SelectObject(IntPtr hdc, IntPtr obj);
        [DllImport("gdi32.dll", SetLastError = true)] private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BITMAPINFO info, uint usage, out IntPtr bits, IntPtr section, uint offset);
        [DllImport("user32.dll", SetLastError = true)] private static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pptSrc, int crKey, ref BLENDFUNCTION blend, int flags);

        private void UpdateImage()
        {
            if (closing || IsDisposed) return;
            if (state == "Подключено") SetImage(imageOn);
            else if (state == "Подключение…") SetImage(imageConnect);
            else SetImage(imageOff);
            Text = "Хоттабыч — " + state;
        }

        private void BuildMenu()
        {
            menu = new ContextMenuStrip();
            menu.Items.Add("Выполнить действие", null, delegate { PerformConfiguredAction(); });
            menu.Items.Add("Запустить ярлык", null, delegate { LaunchShortcut(); });
            menu.Items.Add("Настройки…", null, delegate { OpenSettings(); });
            menu.Items.Add("Проверить состояние PPPoE", null, delegate { CheckStateAsync(); });
            menu.Items.Add("Открыть папку обоев", null, delegate { OpenWallpapersFolder(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Выход", null, delegate { ExitApplication(); });
        }

        private void BuildTrayIcon()
        {
            trayMenu = new ContextMenuStrip();
            trayMenu.Items.Add("Настройки…", null, delegate { OpenSettings(); });
            trayMenu.Items.Add("Показать кнопку", null, delegate { ShowButton(); });
            trayMenu.Items.Add("Скрыть кнопку", null, delegate { HideButton(); });
            trayMenu.Items.Add(new ToolStripSeparator());
            trayMenu.Items.Add("Выход", null, delegate { ExitApplication(); });

            Bitmap iconBitmap = new Bitmap(32, 32);
            using (Graphics graphics = Graphics.FromImage(iconBitmap))
            {
                graphics.Clear(Color.Transparent);
                if (imageConnect != null)
                {
                    graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                    graphics.DrawImage(imageConnect, new Rectangle(0, 0, 32, 32));
                }
            }
            IntPtr iconHandle = iconBitmap.GetHicon();
            try
            {
                using (Icon temporary = Icon.FromHandle(iconHandle))
                    trayImage = (Icon)temporary.Clone();
            }
            finally { DestroyIcon(iconHandle); iconBitmap.Dispose(); }

            trayIcon = new NotifyIcon();
            trayIcon.Icon = trayImage;
            trayIcon.Text = "Хоттабыч — подключение к интернету";
            trayIcon.ContextMenuStrip = trayMenu;
            trayIcon.Visible = true;
            trayIcon.MouseClick += OnTrayMouseClick;
            trayIcon.DoubleClick += delegate { ShowButton(); };
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool DestroyIcon(IntPtr iconHandle);

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (Visible) HideButton(); else ShowButton();
            }
        }

        private void ShowButton()
        {
            if (closing || IsDisposed) return;
            Show();
            if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
            UpdateLayeredBitmap();
        }

        private void HideButton() { if (!IsDisposed) Hide(); }

        private void ExitApplication()
        {
            explicitExit = true;
            closing = true;
            if (trayIcon != null) trayIcon.Visible = false;
            Close();
        }

        private void OnMainFormClosing(object sender, FormClosingEventArgs e)
        {
            if (!explicitExit)
            {
                e.Cancel = true;
                SaveSettings();
                HideButton();
            }
        }

        private void ApplyButtonSize(int size)
        {
            buttonSize = Math.Max(64, Math.Min(480, size));
            ClientSize = new Size(buttonSize, buttonSize);
            UpdateLayeredBitmap();
            try { SaveSettings(); }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось сохранить размер кнопки в settings.ini:\r\n" + ex.Message,
                    "Хоттабыч", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OnButtonMouseDown(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            dragging = false;
            wasDragged = false;
            dragCursorStart = Cursor.Position;
            dragWindowStart = Location;
            Capture = true;

            if (imagePressed != null) SetImage(imagePressed);
        }

        private void OnButtonMouseMove(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left || !Capture) return;

            Point cursorNow = Cursor.Position;
            int dx = cursorNow.X - dragCursorStart.X;
            int dy = cursorNow.Y - dragCursorStart.Y;

            // Do not start dragging for tiny hand movements; this keeps normal clicks usable.
            if (!dragging)
            {
                Size threshold = SystemInformation.DragSize;
                if (Math.Abs(dx) < threshold.Width / 2 &&
                    Math.Abs(dy) < threshold.Height / 2) return;

                dragging = true;
                wasDragged = true;
            }

            int newX = dragWindowStart.X + dx;
            int newY = dragWindowStart.Y + dy;

            // Keep at least part of the button reachable on the current screen.
            Rectangle area = Screen.FromPoint(cursorNow).WorkingArea;
            newX = Math.Max(area.Left - ClientSize.Width + 24,
                Math.Min(newX, area.Right - 24));
            newY = Math.Max(area.Top - ClientSize.Height + 24,
                Math.Min(newY, area.Bottom - 24));

            Location = new Point(newX, newY);
        }

        private void OnButtonMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;

            Capture = false;
            bool moved = dragging;
            dragging = false;
            UpdateImage();

            if (moved)
            {
                try
                {
                    SaveSettings();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        "Кнопка перемещена, но не удалось сохранить её положение:\r\n" + ex.Message,
                        "Хоттабыч", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OnMouseClick(object sender, MouseEventArgs e)
        {
            // Windows raises MouseClick after MouseUp. Ignore the click if this gesture moved the button.
            if (e.Button == MouseButtons.Left && wasDragged)
            {
                wasDragged = false;
                return;
            }

            if (e.Button == MouseButtons.Right) { menu.Show(Cursor.Position); return; }
            if (e.Button != MouseButtons.Left) return;
            PerformConfiguredAction();
        }

        private void OpenWallpapersFolder()
        {
            string folder = Path.Combine(Application.StartupPath, "Wallpapers");
            if (!Directory.Exists(folder))
            {
                MessageBox.Show("Папка обоев не найдена. Переустановите комплект обоев.", "Хоттабыч");
                return;
            }
            Process.Start("explorer.exe", "\"" + folder + "\"");
        }

        private void PerformConfiguredAction()
        {
            if (actionMode == "Shortcut") { LaunchShortcut(); return; }
            if (actionMode == "RasDial") { ConnectOrDisconnect(state != "Подключено"); return; }
            menu.Show(Cursor.Position);
        }

        private void LaunchShortcut()
        {
            if (String.IsNullOrEmpty(shortcutPath) || !File.Exists(shortcutPath))
            {
                MessageBox.Show("Сначала выберите существующий ярлык в настройках.", "Хоттабыч",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
                OpenSettings();
                return;
            }
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = shortcutPath;
                psi.UseShellExecute = true; // Windows Shell opens .lnk target.
                Process.Start(psi);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось запустить ярлык:\r\n" + ex.Message, "Хоттабыч",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void OpenSettings()
        {
            using (SettingsForm f = new SettingsForm(connectionName, actionMode, shortcutPath, buttonSize, IsStartupEnabled(), ApplyButtonSize))
            {
                if (f.ShowDialog(this) == DialogResult.OK)
                {
                    connectionName = f.ConnectionName;
                    actionMode = f.ActionMode;
                    shortcutPath = f.ShortcutPath;
                    buttonSize = f.ButtonSize;
                    ApplyButtonSize(buttonSize);
                    try
                    {
                        SetStartupEnabled(f.StartAtStartup);
                    }
                    catch (Exception ex)
                    {
                        MessageBox.Show("Не удалось изменить параметр автозапуска:\r\n" + ex.Message,
                            "Хоттабыч", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                    if (statusTimer != null)
                    {
                        if (actionMode == "RasDial") statusTimer.Start();
                        else statusTimer.Stop();
                    }
                    SaveSettings();
                    CheckStateAsync();
                }
            }
        }

        private bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, false))
                    return key != null && key.GetValue(StartupValueName, null) != null;
            }
            catch { return false; }
        }

        private void SetStartupEnabled(bool enabled)
        {
            if (enabled)
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(StartupRegistryPath))
                {
                    if (key == null) throw new InvalidOperationException("Не удалось открыть раздел автозагрузки текущего пользователя.");
                    key.SetValue(StartupValueName, "\"" + Application.ExecutablePath + "\"", RegistryValueKind.String);
                }
            }
            else
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegistryPath, true))
                    if (key != null) key.DeleteValue(StartupValueName, false);
            }
        }

        private void ConnectOrDisconnect(bool connect)
        {
            if (busy || closing) return;
            busy = true;
            state = connect ? "Подключение…" : "Отключение…";
            UpdateImage();
            ThreadPool.QueueUserWorkItem(delegate
            {
                string error = null;
                try
                {
                    string args = "\"" + connectionName.Replace("\"", "") + "\"";
                    if (!connect) args += " /disconnect";
                    ProcessStartInfo psi = new ProcessStartInfo();
                    psi.FileName = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "rasdial.exe");
                    psi.Arguments = args;
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (Process p = Process.Start(psi))
                    {
                        if (!p.WaitForExit(60000)) { try { p.Kill(); } catch { } throw new Exception("Время ожидания истекло."); }
                        if (p.ExitCode != 0) throw new Exception("rasdial завершился с кодом " + p.ExitCode + ". Проверьте имя подключения и сохранённые учётные данные.");
                    }
                }
                catch (Exception ex) { error = ex.Message; }
                if (!IsDisposed) BeginInvoke((MethodInvoker)delegate
                {
                    busy = false;
                    if (error != null && !closing) MessageBox.Show(error, "Хоттабыч", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    CheckStateAsync();
                });
            });
        }

        private bool IsConnectionActive()
        {
            uint bytes = 0, count = 0;
            RasEnumConnections(IntPtr.Zero, ref bytes, ref count);
            if (bytes == 0) return false;
            IntPtr buffer = Marshal.AllocHGlobal((int)bytes);
            try
            {
                int size = Marshal.SizeOf(typeof(RASCONN));
                for (int i = 0; i < bytes / size; i++) Marshal.WriteInt32(new IntPtr(buffer.ToInt64() + (long)i * size), size);
                uint result = RasEnumConnections(buffer, ref bytes, ref count);
                if (result != 0) return false;
                int n = (int)Math.Min(count, (uint)(bytes / size));
                for (int i = 0; i < n; i++)
                {
                    IntPtr item = new IntPtr(buffer.ToInt64() + (long)i * size);
                    RASCONN conn = (RASCONN)Marshal.PtrToStructure(item, typeof(RASCONN));
                    if (String.Equals(conn.szEntryName, connectionName, StringComparison.OrdinalIgnoreCase)) return true;
                }
                return false;
            }
            finally { Marshal.FreeHGlobal(buffer); }
        }

        private void CheckStateAsync()
        {
            if (busy || closing || IsDisposed) return;
            ThreadPool.QueueUserWorkItem(delegate
            {
                bool active = false;
                try { active = IsConnectionActive(); } catch { }
                if (IsDisposed || closing) return;
                try { BeginInvoke((MethodInvoker)delegate
                {
                    if (closing) return;
                    state = active ? "Подключено" : "Отключено";
                    UpdateImage();
                }); } catch { }
            });
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            if (currentImage != null && IsHandleCreated) UpdateLayeredBitmap();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            closing = true;
            if (statusTimer != null) statusTimer.Dispose();
            if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); }
            if (trayMenu != null) trayMenu.Dispose();
            if (trayImage != null) trayImage.Dispose();
            if (imageOff != null) imageOff.Dispose();
            if (imageOn != null) imageOn.Dispose();
            if (imageConnect != null) imageConnect.Dispose();
            if (imagePressed != null) imagePressed.Dispose();
            base.OnFormClosed(e);
        }
    }
}

