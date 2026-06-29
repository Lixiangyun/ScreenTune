using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace ScreenTune
{
    internal static class Native
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        internal struct PhysicalMonitor
        {
            internal IntPtr Handle;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] internal string Description;
        }

        [StructLayout(LayoutKind.Sequential)]
        internal struct PointNative { internal int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        internal struct GammaRamp
        {
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] internal ushort[] Red;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] internal ushort[] Green;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)] internal ushort[] Blue;
            internal static GammaRamp Create()
            {
                return new GammaRamp { Red = new ushort[256], Green = new ushort[256], Blue = new ushort[256] };
            }
        }

        [DllImport("user32.dll")] internal static extern IntPtr MonitorFromPoint(PointNative point, uint flags);
        [DllImport("dxva2.dll", SetLastError = true)] internal static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
        [DllImport("dxva2.dll", SetLastError = true)] internal static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] monitors);
        [DllImport("dxva2.dll", SetLastError = true)] internal static extern bool DestroyPhysicalMonitors(uint count, PhysicalMonitor[] monitors);
        [DllImport("dxva2.dll", SetLastError = true)] internal static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);
        [DllImport("dxva2.dll", SetLastError = true)] internal static extern bool SetMonitorBrightness(IntPtr monitor, uint value);
        [DllImport("dxva2.dll", SetLastError = true)] internal static extern bool GetMonitorContrast(IntPtr monitor, out uint min, out uint current, out uint max);
        [DllImport("dxva2.dll", SetLastError = true)] internal static extern bool SetMonitorContrast(IntPtr monitor, uint value);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] internal static extern IntPtr CreateDC(string driver, string device, string output, IntPtr initData);
        [DllImport("gdi32.dll")] internal static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] internal static extern bool SetDeviceGammaRamp(IntPtr dc, ref GammaRamp ramp);
        [DllImport("gdi32.dll")] internal static extern bool GetDeviceGammaRamp(IntPtr dc, ref GammaRamp ramp);
    }

    internal sealed class Profile
    {
        public int Brightness { get; set; }
        public int Contrast { get; set; }
        public int Gamma { get; set; }
        public int Red { get; set; }
        public int Green { get; set; }
        public int Blue { get; set; }
    }

    internal sealed class MainForm : Form
    {
        private readonly ComboBox displays = new ComboBox();
        private readonly ComboBox temperature = new ComboBox();
        private readonly TrackBar brightness = Slider(0, 100, 50);
        private readonly TrackBar contrast = Slider(0, 100, 50);
        private readonly TrackBar gamma = Slider(50, 250, 100);
        private readonly TrackBar red = Slider(50, 150, 100);
        private readonly TrackBar green = Slider(50, 150, 100);
        private readonly TrackBar blue = Slider(50, 150, 100);
        private readonly Label brightnessValue = ValueLabel();
        private readonly Label contrastValue = ValueLabel();
        private readonly Label gammaValue = ValueLabel();
        private readonly Label redValue = ValueLabel();
        private readonly Label greenValue = ValueLabel();
        private readonly Label blueValue = ValueLabel();
        private readonly Label ddcStatus = ValueLabel();
        private readonly Label status = ValueLabel();
        private Native.PhysicalMonitor[] physicalMonitors = new Native.PhysicalMonitor[0];
        private readonly Dictionary<string, Native.GammaRamp> originalRamps = new Dictionary<string, Native.GammaRamp>();
        private Dictionary<string, Profile> profiles;
        private Screen selectedScreen;
        private bool loading;
        private readonly string profilePath;

        internal MainForm()
        {
            profilePath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "profiles.json");
            profiles = LoadProfiles();
            Text = "ScreenTune - 双屏色彩匹配";
            ClientSize = new Size(760, 650);
            MinimumSize = new Size(776, 689);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(245, 247, 250);
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BuildUi();
            LoadDisplays();
        }

        private static TrackBar Slider(int min, int max, int value)
        {
            return new TrackBar { Minimum = min, Maximum = max, Value = value, TickStyle = TickStyle.None, SmallChange = 1, LargeChange = Math.Max(1, (max - min) / 10), Size = new Size(315, 42) };
        }

        private static Label ValueLabel()
        {
            return new Label { AutoSize = false, Size = new Size(150, 24), ForeColor = Color.FromArgb(45, 52, 64), TextAlign = ContentAlignment.MiddleLeft };
        }

        private Label AddLabel(Control parent, string text, int x, int y, int width)
        {
            Label label = new Label { Text = text, Location = new Point(x, y), Size = new Size(width, 25), ForeColor = Color.FromArgb(45, 52, 64) };
            parent.Controls.Add(label);
            return label;
        }

        private void PlaceSlider(Panel panel, string name, TrackBar slider, Label value, int y)
        {
            AddLabel(panel, name, 20, y + 9, 100);
            slider.Location = new Point(130, y); panel.Controls.Add(slider);
            value.Location = new Point(465, y + 9); value.Size = new Size(65, 24); panel.Controls.Add(value);
            slider.ValueChanged += delegate { UpdateValueLabels(); };
        }

        private Button AddButton(string text, int x, EventHandler action, bool primary)
        {
            Button button = new Button { Text = text, Location = new Point(x, 596), Size = new Size(105, 36), FlatStyle = FlatStyle.Flat };
            if (primary) { button.BackColor = Color.FromArgb(44, 105, 210); button.ForeColor = Color.White; button.FlatAppearance.BorderSize = 0; }
            button.Click += action; Controls.Add(button); return button;
        }

        private void BuildUi()
        {
            Label title = AddLabel(this, "ScreenTune", 28, 16, 300);
            title.Font = new Font("Segoe UI Semibold", 22f); title.ForeColor = Color.FromArgb(25, 32, 45);
            AddLabel(this, "分别调节每台显示器，使左右屏幕的亮度与颜色尽量一致。", 30, 57, 650).ForeColor = Color.FromArgb(90, 100, 115);
            AddLabel(this, "显示器", 30, 98, 90);
            displays.Location = new Point(125, 93); displays.Size = new Size(585, 32); displays.DropDownStyle = ComboBoxStyle.DropDownList;
            displays.SelectedIndexChanged += delegate { SelectDisplay(); }; Controls.Add(displays);

            Panel panel = new Panel { Location = new Point(25, 138), Size = new Size(710, 412), BackColor = Color.White, BorderStyle = BorderStyle.FixedSingle };
            Controls.Add(panel);
            Label hardware = AddLabel(panel, "显示器硬件调节（DDC/CI）", 20, 14, 330); hardware.Font = new Font(Font, FontStyle.Bold);
            ddcStatus.Location = new Point(470, 14); ddcStatus.Size = new Size(210, 25); ddcStatus.TextAlign = ContentAlignment.MiddleRight; panel.Controls.Add(ddcStatus);
            PlaceSlider(panel, "亮度", brightness, brightnessValue, 48);
            PlaceSlider(panel, "对比度", contrast, contrastValue, 98);
            Label line = new Label { Location = new Point(20, 151), Size = new Size(665, 1), BackColor = Color.FromArgb(225, 228, 234) }; panel.Controls.Add(line);
            Label software = AddLabel(panel, "显卡色彩调节（每屏 Gamma Ramp）", 20, 166, 390); software.Font = new Font(Font, FontStyle.Bold);
            PlaceSlider(panel, "Gamma", gamma, gammaValue, 199);
            PlaceSlider(panel, "红色增益", red, redValue, 244);
            PlaceSlider(panel, "绿色增益", green, greenValue, 289);
            PlaceSlider(panel, "蓝色增益", blue, blueValue, 334);
            foreach (TrackBar bar in new[] { gamma, red, green, blue }) bar.MouseUp += delegate { Apply(false); };

            AddLabel(panel, "色温预设", 535, 205, 120);
            temperature.Location = new Point(535, 232); temperature.Size = new Size(145, 30); temperature.DropDownStyle = ComboBoxStyle.DropDownList;
            temperature.Items.AddRange(new object[] { "自定义", "暖色 5000K", "中性 6500K", "冷色 7500K" }); temperature.SelectedIndex = 0;
            temperature.SelectedIndexChanged += TemperatureChanged; panel.Controls.Add(temperature);

            Label tip = AddLabel(this, "建议：先匹配亮度，再用中性灰画面调 RGB，最后微调对比度。显示器菜单中需开启 DDC/CI。", 30, 560, 700);
            tip.ForeColor = Color.FromArgb(93, 82, 55);
            status.Location = new Point(30, 601); status.Size = new Size(320, 26); Controls.Add(status);
            AddButton("应用", 375, delegate { Apply(true); }, true);
            AddButton("保存配置", 490, delegate { SaveProfile(); }, false);
            AddButton("重置色彩", 605, delegate { ResetColor(); }, false);
            FormClosed += delegate { ReleasePhysicalMonitors(); };
        }

        private void LoadDisplays()
        {
            Screen[] screens = Screen.AllScreens;
            for (int i = 0; i < screens.Length; i++)
            {
                Screen s = screens[i];
                displays.Items.Add(string.Format("{0} - {1} - {2}x{3}", s.Primary ? "主屏" : "副屏", s.DeviceName, s.Bounds.Width, s.Bounds.Height));
                Native.GammaRamp ramp;
                if (TryGetGammaRamp(s.DeviceName, out ramp)) originalRamps[s.DeviceName] = ramp;
            }
            if (displays.Items.Count > 0) displays.SelectedIndex = 0;
        }

        private void ReleasePhysicalMonitors()
        {
            if (physicalMonitors.Length > 0) Native.DestroyPhysicalMonitors((uint)physicalMonitors.Length, physicalMonitors);
            physicalMonitors = new Native.PhysicalMonitor[0];
        }

        private void SelectDisplay()
        {
            if (displays.SelectedIndex < 0) return;
            loading = true;
            try
            {
                selectedScreen = Screen.AllScreens[displays.SelectedIndex];
                ReleasePhysicalMonitors();
                Rectangle b = selectedScreen.Bounds;
                Native.PointNative p = new Native.PointNative { X = b.X + b.Width / 2, Y = b.Y + b.Height / 2 };
                IntPtr logical = Native.MonitorFromPoint(p, 2);
                uint count;
                if (logical != IntPtr.Zero && Native.GetNumberOfPhysicalMonitorsFromHMONITOR(logical, out count) && count > 0)
                {
                    Native.PhysicalMonitor[] found = new Native.PhysicalMonitor[count];
                    if (Native.GetPhysicalMonitorsFromHMONITOR(logical, count, found)) physicalMonitors = found;
                }

                bool hasBrightness = false, hasContrast = false;
                if (physicalMonitors.Length > 0)
                {
                    uint min, current, max;
                    IntPtr handle = physicalMonitors[0].Handle;
                    if (Native.GetMonitorBrightness(handle, out min, out current, out max)) { brightness.Value = ToPercent(min, current, max); hasBrightness = true; }
                    if (Native.GetMonitorContrast(handle, out min, out current, out max)) { contrast.Value = ToPercent(min, current, max); hasContrast = true; }
                }
                brightness.Enabled = hasBrightness; contrast.Enabled = hasContrast;
                ddcStatus.Text = hasBrightness || hasContrast ? "DDC/CI 可用" : "DDC/CI 不可用";
                ddcStatus.ForeColor = hasBrightness || hasContrast ? Color.SeaGreen : Color.IndianRed;

                Profile saved;
                if (profiles.TryGetValue(selectedScreen.DeviceName, out saved))
                {
                    gamma.Value = Clamp(saved.Gamma, 50, 250); red.Value = Clamp(saved.Red, 50, 150); green.Value = Clamp(saved.Green, 50, 150); blue.Value = Clamp(saved.Blue, 50, 150);
                    if (hasBrightness) brightness.Value = Clamp(saved.Brightness, 0, 100);
                    if (hasContrast) contrast.Value = Clamp(saved.Contrast, 0, 100);
                    status.Text = "已载入此显示器的配置。";
                }
                else { gamma.Value = red.Value = green.Value = blue.Value = 100; status.Text = "此显示器尚无保存配置。"; }
                temperature.SelectedIndex = 0; UpdateValueLabels();
            }
            finally { loading = false; }
        }

        private static int Clamp(int value, int min, int max) { return Math.Max(min, Math.Min(max, value)); }
        private static int ToPercent(uint min, uint current, uint max) { return max <= min ? 0 : Clamp((int)Math.Round((current - min) * 100.0 / (max - min)), 0, 100); }
        private static uint FromPercent(int percent, uint min, uint max) { return (uint)Math.Round(min + (max - min) * percent / 100.0); }

        private void UpdateValueLabels()
        {
            brightnessValue.Text = brightness.Value + "%"; contrastValue.Text = contrast.Value + "%";
            gammaValue.Text = (gamma.Value / 100.0).ToString("0.00");
            redValue.Text = red.Value + "%"; greenValue.Text = green.Value + "%"; blueValue.Text = blue.Value + "%";
        }

        private void TemperatureChanged(object sender, EventArgs e)
        {
            if (loading) return;
            if (temperature.SelectedIndex == 1) { red.Value = 110; green.Value = 100; blue.Value = 86; }
            else if (temperature.SelectedIndex == 2) { red.Value = green.Value = blue.Value = 100; }
            else if (temperature.SelectedIndex == 3) { red.Value = 94; green.Value = 100; blue.Value = 110; }
            if (temperature.SelectedIndex > 0) Apply(false);
        }

        private void Apply(bool includeHardware)
        {
            if (selectedScreen == null || loading) return;
            bool colorOk = SetGammaRamp(selectedScreen.DeviceName, gamma.Value / 100.0, red.Value, green.Value, blue.Value);
            bool hardwareOk = true;
            if (includeHardware && physicalMonitors.Length > 0)
            {
                uint min, current, max; IntPtr handle = physicalMonitors[0].Handle;
                if (brightness.Enabled && Native.GetMonitorBrightness(handle, out min, out current, out max)) hardwareOk &= Native.SetMonitorBrightness(handle, FromPercent(brightness.Value, min, max));
                if (contrast.Enabled && Native.GetMonitorContrast(handle, out min, out current, out max)) hardwareOk &= Native.SetMonitorContrast(handle, FromPercent(contrast.Value, min, max));
            }
            status.Text = colorOk && hardwareOk ? "已应用到当前显示器。" : "显示器或显卡驱动拒绝了部分设置。";
        }

        private static bool SetGammaRamp(string deviceName, double gammaValue, int r, int g, int b)
        {
            IntPtr dc = Native.CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try
            {
                Native.GammaRamp ramp = Native.GammaRamp.Create(); double[] gains = { r / 100.0, g / 100.0, b / 100.0 };
                for (int i = 0; i < 256; i++)
                {
                    double value = Math.Pow(i / 255.0, 1.0 / gammaValue) * 65535.0;
                    ramp.Red[i] = (ushort)Math.Min(65535, Math.Round(value * gains[0]));
                    ramp.Green[i] = (ushort)Math.Min(65535, Math.Round(value * gains[1]));
                    ramp.Blue[i] = (ushort)Math.Min(65535, Math.Round(value * gains[2]));
                }
                return Native.SetDeviceGammaRamp(dc, ref ramp);
            }
            finally { Native.DeleteDC(dc); }
        }

        private static bool TryGetGammaRamp(string deviceName, out Native.GammaRamp ramp)
        {
            ramp = Native.GammaRamp.Create(); IntPtr dc = Native.CreateDC("DISPLAY", deviceName, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try { return Native.GetDeviceGammaRamp(dc, ref ramp); }
            finally { Native.DeleteDC(dc); }
        }

        private void ResetColor()
        {
            if (selectedScreen == null) return;
            loading = true;
            try { gamma.Value = red.Value = green.Value = blue.Value = 100; temperature.SelectedIndex = 0; }
            finally { loading = false; }
            Native.GammaRamp original;
            if (originalRamps.TryGetValue(selectedScreen.DeviceName, out original))
            {
                IntPtr dc = Native.CreateDC("DISPLAY", selectedScreen.DeviceName, null, IntPtr.Zero);
                if (dc != IntPtr.Zero) { try { Native.SetDeviceGammaRamp(dc, ref original); } finally { Native.DeleteDC(dc); } }
            }
            UpdateValueLabels(); status.Text = "软件色彩已重置；硬件亮度和对比度未改动。";
        }

        private Dictionary<string, Profile> LoadProfiles()
        {
            try
            {
                if (!File.Exists(profilePath)) return new Dictionary<string, Profile>();
                return new JavaScriptSerializer().Deserialize<Dictionary<string, Profile>>(File.ReadAllText(profilePath)) ?? new Dictionary<string, Profile>();
            }
            catch { return new Dictionary<string, Profile>(); }
        }

        private void SaveProfile()
        {
            if (selectedScreen == null) return;
            Apply(true);
            profiles[selectedScreen.DeviceName] = new Profile { Brightness = brightness.Value, Contrast = contrast.Value, Gamma = gamma.Value, Red = red.Value, Green = green.Value, Blue = blue.Value };
            try { File.WriteAllText(profilePath, new JavaScriptSerializer().Serialize(profiles)); status.Text = "配置已保存。"; }
            catch (Exception ex) { status.Text = "保存失败：" + ex.Message; }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
