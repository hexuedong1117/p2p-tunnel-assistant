using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("P2P 隧道助手 安装程序")]
[assembly: System.Reflection.AssemblyProduct("P2P 隧道助手")]
[assembly: System.Reflection.AssemblyFileVersion("2.3.5.0")]
[assembly: System.Reflection.AssemblyVersion("2.3.5.0")]
namespace P2PTunnelSetup
{
    public class SetupForm : Form
    {
        [DllImport("user32.dll")]
        static extern bool SetProcessDPIAware();

        const string AppName = "P2P 隧道助手";
        const string Version = "2.3.5";
        TextBox txtPath;
        Label lbl;
        ProgressBar bar;
        Button btn;

        public SetupForm()
        {
            Text = AppName + " 安装程序";
            ClientSize = new Size(520, 250);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false; MinimizeBox = false;
            Font = new Font("Microsoft YaHei UI", 9f);
            AutoScaleMode = AutoScaleMode.None;

            Label t = new Label();
            t.Text = AppName + "  " + Version;
            t.Font = new Font("Microsoft YaHei UI", 13f, FontStyle.Bold);
            t.SetBounds(20, 16, 470, 30);

            Label l0 = new Label();
            l0.Text = "安装位置（可改）：";
            l0.AutoSize = true;
            l0.Location = new Point(20, 60);

            txtPath = new TextBox();
            txtPath.SetBounds(20, 86, 380, 26);
            txtPath.Text = Paths.TargetDir;

            Button browse = new Button();
            browse.Text = "浏览...";
            browse.SetBounds(408, 85, 92, 28);
            browse.Click += new EventHandler(delegate (object s, EventArgs e)
            {
                FolderBrowserDialog d = new FolderBrowserDialog();
                d.Description = "选择安装到哪个文件夹";
                d.SelectedPath = txtPath.Text;
                if (d.ShowDialog() == DialogResult.OK)
                    txtPath.Text = Path.Combine(d.SelectedPath, "P2PTunnel");
            });

            lbl = new Label();
            lbl.Text = "将释放主程序和 frpc.exe，并创建快捷方式。";
            lbl.SetBounds(20, 120, 480, 34);
            lbl.ForeColor = Color.DimGray;

            bar = new ProgressBar();
            bar.SetBounds(20, 160, 480, 16);
            bar.Style = ProgressBarStyle.Continuous;

            btn = new Button();
            btn.Text = "安装";
            btn.SetBounds(390, 192, 110, 34);
            btn.Click += new EventHandler(delegate (object s, EventArgs e) { DoInstall(true, txtPath.Text); });

            Button cancel = new Button();
            cancel.Text = "取消";
            cancel.SetBounds(270, 192, 110, 34);
            cancel.Click += new EventHandler(delegate (object s, EventArgs e) { Close(); });

            Controls.AddRange(new Control[] { t, l0, txtPath, browse, lbl, bar, btn, cancel });
            ScaleForDpi();
        }

        void ScaleForDpi()
        {
            using (Graphics g = CreateGraphics())
            {
                float s = g.DpiX / 96f;
                if (s <= 1.01f) return;
                ClientSize = new Size((int)Math.Round(ClientSize.Width * s), (int)Math.Round(ClientSize.Height * s));
                foreach (Control c in Controls)
                    c.SetBounds((int)Math.Round(c.Left * s), (int)Math.Round(c.Top * s), (int)Math.Round(c.Width * s), (int)Math.Round(c.Height * s));
            }
        }

        void DoInstall(bool interactive, string target)
        {
            try
            {
                btn.Enabled = false;
                target = (target == null ? "" : target.Trim().TrimEnd('\\'));
                if (target.Length == 0) target = Paths.DefaultDir;
                Paths.TargetDir = target;

                lbl.Text = "正在释放文件到 " + target;
                Application.DoEvents();
                Directory.CreateDirectory(target);

                Paths.Extract("app.exe", Path.Combine(target, "P2P隧道助手.exe"));
                bar.Value = 35;
                Application.DoEvents();

                Paths.Extract("frpc.exe", Path.Combine(target, "frpc.exe"));
                bar.Value = 65;
                Application.DoEvents();

                lbl.Text = "正在创建快捷方式和卸载信息...";
                Application.DoEvents();
                string exe = Path.Combine(target, "P2P隧道助手.exe");
                Paths.MakeShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), AppName + ".lnk"), exe);
                Paths.MakeShortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), AppName + ".lnk"), exe);
                Paths.WriteUninstall();

                try { File.Copy(Application.ExecutablePath, Path.Combine(target, "uninstall.exe"), true); } catch { }
                bar.Value = 100;
                Application.DoEvents();

                if (interactive)
                {
                    lbl.Text = "安装完成：" + target;
                    if (MessageBox.Show("安装完成，现在启动吗？", AppName, MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
                        Process.Start(exe);
                    Close();
                }
            }
            catch (UnauthorizedAccessException)
            {
                string m = "没有权限写入该目录。Program Files 这类位置需要管理员身份运行安装程序，建议改装到 " + Paths.DefaultDir;
                if (interactive) MessageBox.Show(m, AppName, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                Environment.ExitCode = 2;
            }
            catch (Exception ex)
            {
                if (interactive) MessageBox.Show("安装失败：" + ex.Message, AppName, MessageBoxButtons.OK, MessageBoxIcon.Error);
                Environment.ExitCode = 1;
            }
        }

        [STAThread]
        static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            bool silent = false, uninstall = false;
            string dir = null;
            foreach (string a in args)
            {
                if (a.Equals("/S", StringComparison.OrdinalIgnoreCase) || a.Equals("/silent", StringComparison.OrdinalIgnoreCase)) silent = true;
                else if (a.Equals("/uninstall", StringComparison.OrdinalIgnoreCase) || a.Equals("/U", StringComparison.OrdinalIgnoreCase)) uninstall = true;
                else if (a.StartsWith("/D=", StringComparison.OrdinalIgnoreCase)) dir = a.Substring(3).Trim('"');
            }

            if (uninstall) { Paths.DoUninstall(silent); return; }

            if (silent)
            {
                SetupForm f = new SetupForm();
                f.DoInstall(false, dir);
                return;
            }

            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
        }
    }

    static class Paths
    {
        static string targetDir = null;

        public static string DefaultDir
        {
            get
            {
                return Path.Combine(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"), "P2PTunnel");
            }
        }

        public static string TargetDir
        {
            get { return targetDir == null ? DefaultDir : targetDir; }
            set { targetDir = value; }
        }

        public static void Extract(string resName, string path)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string hit = null;
            foreach (string n in asm.GetManifestResourceNames())
                if (n.Equals(resName, StringComparison.OrdinalIgnoreCase) || n.EndsWith("." + resName, StringComparison.OrdinalIgnoreCase))
                    { hit = n; break; }
            if (hit == null) throw new Exception("安装包内缺少资源：" + resName);
            using (Stream s = asm.GetManifestResourceStream(hit))
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                byte[] buf = new byte[81920];
                int n;
                while ((n = s.Read(buf, 0, buf.Length)) > 0) fs.Write(buf, 0, n);
            }
        }

        public static void MakeShortcut(string lnkPath, string target)
        {
            try
            {
                Type t = Type.GetTypeFromProgID("WScript.Shell");
                if (t == null) return;
                object shell = Activator.CreateInstance(t);
                object lnk = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type lt = lnk.GetType();
                lt.InvokeMember("TargetPath", BindingFlags.SetProperty, null, lnk, new object[] { target });
                lt.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, lnk, new object[] { Path.GetDirectoryName(target) });
                lt.InvokeMember("IconLocation", BindingFlags.SetProperty, null, lnk, new object[] { target + ",0" });
                lt.InvokeMember("Description", BindingFlags.SetProperty, null, lnk, new object[] { "NAS / 远程电脑 P2P 隧道工具" });
                lt.InvokeMember("Save", BindingFlags.InvokeMethod, null, lnk, null);
            }
            catch { }
        }

        public static void WriteUninstall()
        {
            string key = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\P2PTunnel";
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(key))
            {
                k.SetValue("DisplayName", "P2P 隧道助手");
                k.SetValue("DisplayVersion", "2.3.5");
                k.SetValue("Publisher", "自制工具");
                k.SetValue("InstallLocation", TargetDir);
                k.SetValue("DisplayIcon", Path.Combine(TargetDir, "P2P隧道助手.exe"));
                k.SetValue("UninstallString", "\"" + Path.Combine(TargetDir, "uninstall.exe") + "\" /uninstall");
                k.SetValue("QuietUninstallString", "\"" + Path.Combine(TargetDir, "uninstall.exe") + "\" /uninstall /S");
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        static string ReadInstallLocation()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\P2PTunnel"))
                {
                    if (k != null)
                    {
                        object v = k.GetValue("InstallLocation");
                        if (v != null && v.ToString().Trim().Length > 0) return v.ToString().Trim();
                    }
                }
            }
            catch { }
            return null;
        }

        public static void DoUninstall(bool silent)
        {
            try
            {
                string dir = ReadInstallLocation();
                if (dir == null || dir.Length == 0) dir = Path.GetDirectoryName(Application.ExecutablePath);

                foreach (Process p in Process.GetProcessesByName("P2P隧道助手")) { try { p.Kill(); } catch { } }

                string lnk1 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "P2P 隧道助手.lnk");
                string lnk2 = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "P2P 隧道助手.lnk");
                try { if (File.Exists(lnk1)) File.Delete(lnk1); } catch { }
                try { if (File.Exists(lnk2)) File.Delete(lnk2); } catch { }

                try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\P2PTunnel", false); } catch { }
                try
                {
                    using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
                        if (k != null) k.DeleteValue("P2PTunnel", false);
                }
                catch { }

                string bat = Path.Combine(Path.GetTempPath(), "p2ptunnel_uninst.bat");
                string content =
                    "@echo off\r\n" +
                    "timeout /t 2 /nobreak >nul\r\n" +
                    "rmdir /s /q \"" + dir + "\"\r\n" +
                    "del \"%~f0\"\r\n";
                File.WriteAllText(bat, content, System.Text.Encoding.Default);
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c \"" + bat + "\"");
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.CreateNoWindow = true;
                Process.Start(psi);

                if (!silent) MessageBox.Show("已卸载。配置保留在 %APPDATA%\\P2PTunnel。", "P2P 隧道助手", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception ex)
            {
                if (!silent) MessageBox.Show("卸载出错：" + ex.Message);
            }
        }
    }
}



