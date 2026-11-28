using System.Security.Principal;

namespace FpsAtolyesi;

public static class Program
{
    static Mutex mutex;

    [STAThread]
    static void Main(string[] args)
    {
        // Geliştirici öz-testi: veriler ayrı klasöre yazılır (kullanıcının gerçek yedeğine dokunulmaz).
        int st = Array.IndexOf(args, "--selftest");
        string selfTestDir = null;
        if (st >= 0)
        {
            selfTestDir = st + 1 < args.Length ? args[st + 1]
                : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "UPO-oztest-" + DateTime.Now.ToString("yyyyMMdd-HHmmss"));
            Paths.Override = Path.Combine(selfTestDir, "veri");
        }
        Settings.Load();
        L.Init();
        // Yeniden açılışta eski pencerenin kapanmasını bekle (en fazla 15 sn).
        bool restart = args.Contains("--restart");
        mutex = new Mutex(false, @"Global\UPOUltimatePerformanceOptimizer");
        bool first;
        try { first = mutex.WaitOne(restart ? 15000 : 0); } catch (AbandonedMutexException) { first = true; }
        if (!first)
        {
            // Açık olan UPO'ya "öne gel" sinyali gönder (tepsiye gizlenmiş olabilir).
            if (selfTestDir == null && EventWaitHandle.TryOpenExisting(ShowEventName, out var ev)) { ev.Set(); ev.Dispose(); return; }
            MessageBox.Show(L.T("UPO zaten açık."), "UPO", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);
        Application.SetHighDpiMode(HighDpiMode.SystemAware);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => Fatal(e.Exception);
        AppDomain.CurrentDomain.UnhandledException += (_, e) => Fatal(e.ExceptionObject as Exception);

        if (!new WindowsPrincipal(WindowsIdentity.GetCurrent()).IsInRole(WindowsBuiltInRole.Administrator))
        {
            MessageBox.Show(L.T("UPO'nun Windows ayarlarını değiştirebilmesi için yönetici olarak çalıştırılması gerekir.\n\nDosyaya sağ tıklayıp \"Yönetici olarak çalıştır\"ı seçin."),
                "UPO", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        Paths.Secure(Paths.Data);
        Theme.Init();
        State.Load();
        Backup.Load();
        if (selfTestDir != null)
        {
            int code = SelfTest.Run(selfTestDir);
            try { mutex.ReleaseMutex(); } catch { }
            Environment.Exit(code);
        }
        MainForm.StartArgs = args.Where(a => a != "--restart").ToArray();
        var form = new MainForm();
        using var showEv = new EventWaitHandle(false, EventResetMode.AutoReset, ShowEventName);
        var waiter = new Thread(() =>
        {
            while (showEv.WaitOne())
                try { if (!form.IsDisposed) form.BeginInvoke(form.BringUp); } catch { return; }
        }) { IsBackground = true };
        waiter.Start();
        Application.Run(form);
        try { mutex.ReleaseMutex(); } catch { }
    }

    /// <summary>Uygulamayı kapatıp yeniden açar (dil/renk değişikliği için). Yönetici yetkisi korunur.</summary>
    /// <summary>Güncelleme kurulumu için uygulamayı hemen kapatır.</summary>
    const string ShowEventName = @"Local\UPOUltimatePerformanceOptimizer.Show";

    public static void ExitNow()
    {
        MainForm.I?.DisposeTray();
        try { mutex.ReleaseMutex(); } catch { }
        Environment.Exit(0);
    }

    public static void Restart()
    {
        try
        {
            MainForm.I?.DisposeTray();
            Process.Start(new ProcessStartInfo(Environment.ProcessPath, "--restart") { UseShellExecute = false });
            try { mutex.ReleaseMutex(); } catch { }
            Environment.Exit(0);
        }
        catch (Exception ex) { MessageBox.Show(ex.Message, "UPO", MessageBoxButtons.OK, MessageBoxIcon.Error); }
    }

    static void Fatal(Exception ex)
    {
        try { File.AppendAllText(Path.Combine(Paths.Data, "hata.log"), $"[{DateTime.Now}] {ex}\n\n"); } catch { }
        try { Log.Err(L.T("Beklenmeyen hata: ") + ex?.Message); } catch { }
        MessageBox.Show(L.T("Beklenmeyen bir hata oluştu:\n\n") + ex?.Message + L.T("\n\nAyrıntılar: ") + Path.Combine(Paths.Data, "hata.log"),
            "UPO", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }
}
