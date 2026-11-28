using FpsAtolyesi.Pages;

namespace FpsAtolyesi.UI;

/// <summary>
/// Geliştirici öz-testi: <c>UPO.exe --selftest [klasör]</c>
/// Her ayarı gerçekten uygular, uygulandığını doğrular, Modül 08'in kullandığı yedekten geri alır ve sistemin
/// ilk hâline döndüğünü karşılaştırır. Ardından tarama, donanım, yedek dışa/içe aktarma, güncelleme denetimi ve
/// tüm sayfaları açıp ekran görüntüsü alır. Veriler ayrı bir klasöre yazılır; kullanıcının gerçek yedeğine dokunulmaz.
/// </summary>
public static class SelfTest
{
    static readonly StringBuilder Report = new();
    static int pass, fail, skip;

    static void Line(string s) { Report.AppendLine(s); }
    static void Pass(string name, string detail = "") { pass++; Line($"[PASS] {name}{(detail != "" ? " · " + detail : "")}"); }
    static void Fail(string name, string detail) { fail++; Line($"[FAIL] {name} · {detail}"); }
    static void Skip(string name, string detail) { skip++; Line($"[SKIP] {name} · {detail}"); }

    static void Step(string name, Func<string> body)
    {
        try { Pass(name, body() ?? ""); }
        catch (Exception ex) { Fail(name, ex.GetType().Name + ": " + ex.Message); }
    }

    public static int Run(string outDir)
    {
        Directory.CreateDirectory(outDir);
        var logLines = new List<string>();
        Log.Line += (s, k) => { lock (logLines) logLines.Add($"[{k}] {s}"); };
        Line($"UPO öz-test · v{Updater.CurrentVersion} · {DateTime.Now:yyyy-MM-dd HH:mm:ss}");
        Line($"Veri klasörü (izole): {Paths.Data}");
        Line("");

        // 0) Gerçek sisteme dokunmadan önce Windows geri yükleme noktası
        Step("Geri yükleme noktası", () =>
        {
            Backup.EnsureRestorePoint().GetAwaiter().GetResult();
            return State.Data.LastRestorePoint != null ? "oluşturuldu" : "oluşturulamadı (Sistem Koruması kapalı olabilir)";
        });

        // 1) Donanım ve tarama
        SysInfo sys = null;
        Step("SysInfo.Load", () => { sys = SysInfo.Load(); return $"{sys.Cpu} | {sys.Gpu} | {sys.RamText} | {sys.Os}"; });
        Step("Tarama (Scanner.Run)", () =>
        {
            var r = Scanner.Run(sys);
            if (r.Score < 0 || r.Score > 100) throw new Exception("skor aralık dışı: " + r.Score);
            if (r.Items.Any(i => Tweaks.All.FirstOrDefault(t => t.Id == i.Id) is Tweak t && !t.Scored)) throw new Exception("deneysel/özel ayar skora girmiş");
            return $"skor {r.Score}/100, {r.Items.Count} madde, {r.Missing} eksik";
        });

        // 2) Ayarlar: uygula → doğrula → geri al → karşılaştır
        Line("");
        Line("── Ayarlar (uygula / geri al) ──");
        foreach (var t in Tweaks.All) TestTweak(t);

        // 2b) Zaten uygulanmış ayarlar: geçici olarak bozulur, böylece "değeri değiştir → eski değere döndür" yolu da denenir.
        Line("");
        Line("── Zaten uygulanmış ayarlar (geçici bozma ile) ──");
        foreach (var t in Tweaks.All.Where(t => t.Id != "telemetry")) TestPerturbed(t);

        // 3) Diğer modüller (salt okunur veya geçici dosyalı)
        Line("");
        Line("── Modüller ──");
        Step("Başlangıç uygulamaları (okuma)", () => { var s = Startup.Load(); return $"{s.Count} giriş, {s.Count(e => e.Enabled)} açık"; });
        Step("Temizlik boyutları (okuma)", () => string.Join(", ", Cleaner.Targets().Where(c => !c.Dism).Select(c => $"{c.Id}={Fmt.Size(Cleaner.Size(c))}")));
        Step("VBS durumu", () => { var (v, h) = Vbs.Runtime(); return $"vbs={v}, hvci={h}"; });
        Step("Donanım algılama", () => { var h = HwInfo.Detect(sys); return h == null ? throw new Exception("null") : "tamam"; });
        Step("İşlemci testi (1 sn)", () => Bench.CpuSingle(1, CancellationToken.None).ToString("0"));
        Step("Bellek testi (1 sn)", () => Bench.RamCopy(1, CancellationToken.None).ToString("0.0") + " GB/s");
        Step("Disk testi (1 GB geçici dosya)", () =>
        {
            var (rd, wr, r4, sk) = Bench.Disk(Path.GetTempPath(), null, CancellationToken.None);
            return sk ?? $"okuma {rd:0} MB/s, yazma {wr:0} MB/s, 4K {r4:0}";
        });
        Step("Yedek dışa/içe aktarma", () =>
        {
            var f = Path.Combine(outDir, "test.upobackup");
            Reg.Set("selftest", "HKCU", @"Software\UPO-SelfTest", "X", 1, RegistryValueKind.DWord);
            int n = Backup.Export(f);
            Backup.Restore(e => e.Group == "selftest");
            var (add, _, _) = Backup.Import(f);
            if (add != n) throw new Exception($"dışa {n}, içe {add}");
            var (ok, bad) = Backup.Restore(e => e.Group == "selftest");
            using (var b = Reg.Base("HKCU")) b.DeleteSubKeyTree(@"Software\UPO-SelfTest", false);
            return $"{n} kayıt, geri alma {ok}/{ok + bad}";
        });
        Step("Güncelleme denetimi (imza doğrulamalı)", () =>
        {
            var m = Updater.Check().GetAwaiter().GetResult();
            return m == null ? $"güncel (v{Updater.CurrentVersion})" : "yeni sürüm: v" + m.Version;
        });
        Step("Güncelleme sonrası kontrol (sıfırlanan ayarı bulma)", () =>
        {
            var t = Tweaks.All.First(x => x.Id == "maps");
            if (ResetCheck.Find().Count != 0) throw new Exception("ilk kontrolde liste boş olmalıydı");
            t.Apply(Profile.Balanced);
            ResetCheck.Remember();
            if (State.Data.AppliedTweaks?.Contains("maps") != true) throw new Exception("uygulanan ayar hatırlanmadı");
            var undo = Perturb(t) ?? throw new Exception("bozulamadı");
            string res;
            try
            {
                var found = ResetCheck.Find();
                if (found.Count != 1 || found[0].Id != "maps") throw new Exception("bulunan: " + string.Join(",", found.Select(x => x.Id)));
                t.Apply(ResetCheck.ProfileFor());
                if (!t.IsApplied()) throw new Exception("tekrar uygulanamadı");
                ResetCheck.Remember();
                if (ResetCheck.Find().Count != 0) throw new Exception("tekrar uygulandıktan sonra hâlâ sıfırlanmış görünüyor");
                res = "sıfırlanan ayar bulundu ve tekrar uygulandı";
            }
            finally { undo(); }
            var (ok, bad) = Backup.Restore(e => e.Group == "maps");
            if (bad > 0) throw new Exception("geri alma başarısız");
            State.Data.AppliedTweaks = null; State.Save();
            return res + $", Windows {ResetCheck.WindowsBuild()}";
        });
        Step("Veri klasörü izinleri", () =>
        {
            var acl = new DirectoryInfo(Paths.Data).GetAccessControl();
            var users = new System.Security.Principal.SecurityIdentifier(System.Security.Principal.WellKnownSidType.BuiltinUsersSid, null);
            foreach (System.Security.AccessControl.FileSystemAccessRule r in acl.GetAccessRules(true, true, typeof(System.Security.Principal.SecurityIdentifier)))
                if (r.IdentityReference.Equals(users) && r.AccessControlType == System.Security.AccessControl.AccessControlType.Allow &&
                    (r.FileSystemRights & (System.Security.AccessControl.FileSystemRights.CreateFiles | System.Security.AccessControl.FileSystemRights.WriteData | System.Security.AccessControl.FileSystemRights.AppendData)) != 0)
                    throw new Exception("Users grubunun yazma izni var: " + r.FileSystemRights);
            return "yalnızca SYSTEM ve Yöneticiler yazabilir";
        });

        // 4) Arayüz: her sayfayı aç, hata var mı bak, ekran görüntüsü al
        Line("");
        Line("── Sayfalar ──");
        TestUi(outDir);
        List<string> errs;
        lock (logLines) errs = logLines.Where(l => l.StartsWith("[Error]")).ToList();
        if (errs.Count > 0) Fail("Canlı kayıtta hata", string.Join(" | ", errs.Take(5)));
        else Pass("Canlı kayıtta hata yok");

        // 5) Son güvenlik ağı: test sırasında alınmış ama geri alınamamış yedek kalmış mı?
        Line("");
        if (Backup.Entries.Count > 0)
        {
            var (ok, bad) = Backup.Restore(_ => true);
            Fail("Artık yedek kaydı", $"{ok + bad} kayıt test sonunda geri alındı ({bad} başarısız)");
        }
        else Pass("Artık yedek kaydı yok");

        Line("");
        Line($"SONUÇ: {pass} başarılı, {fail} başarısız, {skip} atlandı");
        File.WriteAllText(Path.Combine(outDir, "rapor.txt"), Report.ToString());
        lock (logLines) File.WriteAllLines(Path.Combine(outDir, "canli-kayit.txt"), logLines);
        return fail == 0 ? 0 : 1;
    }

    // ───────────── Ayar testi ─────────────

    static void TestTweak(Tweak t)
    {
        var name = $"{t.Id} · {t.Title}";
        bool sup;
        try { sup = t.Supported; } catch (Exception ex) { Fail(name, "Supported: " + ex.Message); return; }
        if (!sup) { Skip(name, "bu sistemde desteklenmiyor"); return; }
        try
        {
            var before = Snapshot(t);
            bool wasApplied = t.IsApplied();
            t.Apply(t.Competitive ? Profile.Competitive : Profile.Balanced);
            bool nowApplied = t.IsApplied();
            var (ok, bad) = Backup.Restore(e => e.Group == t.Id);
            var after = Snapshot(t);
            var diff = before.Where(kv => !after.TryGetValue(kv.Key, out var v) || v != kv.Value)
                             .Select(kv => $"{kv.Key}: {kv.Value} → {(after.TryGetValue(kv.Key, out var v) ? v : "(yok)")}").ToList();
            if (!nowApplied) Fail(name, "uygulandıktan sonra IsApplied=false");
            else if (bad > 0) Fail(name, $"geri alma: {bad} kayıt başarısız");
            else if (diff.Count > 0) Fail(name, "geri alındıktan sonra fark var: " + string.Join("; ", diff.Take(5)));
            else Pass(name, $"{(wasApplied ? "zaten uygulanmıştı" : "uygulandı")}, {ok} kayıt geri alındı, {before.Count} değer aynı");
        }
        catch (Exception ex)
        {
            Fail(name, ex.GetType().Name + ": " + ex.Message);
            try { Backup.Restore(e => e.Group == t.Id); } catch { }
        }
    }

    static void TestPerturbed(Tweak t)
    {
        var name = $"{t.Id} (bozulmuş hâlden)";
        try
        {
            if (!t.Supported || !t.IsApplied()) return;   // uygulanmamışsa ilk turda zaten gerçek değişiklik denendi
            Action undo = Perturb(t);
            if (undo == null) { Skip(name, "bozma yöntemi yok"); return; }
            try
            {
                if (t.IsApplied()) { Fail(name, "bozulduktan sonra hâlâ uygulanmış görünüyor"); return; }
                var before = Snapshot(t);
                t.Apply(t.Competitive ? Profile.Competitive : Profile.Balanced);
                bool nowApplied = t.IsApplied();
                var (ok, bad) = Backup.Restore(e => e.Group == t.Id);
                var after = Snapshot(t);
                var diff = before.Where(kv => !after.TryGetValue(kv.Key, out var v) || v != kv.Value).Select(kv => kv.Key).ToList();
                if (!nowApplied) Fail(name, "uygulandıktan sonra IsApplied=false");
                else if (bad > 0) Fail(name, $"geri alma: {bad} kayıt başarısız");
                else if (diff.Count > 0) Fail(name, "bozulmuş değere dönmedi: " + string.Join("; ", diff.Take(5)));
                else Pass(name, $"uygulandı ve bozulmuş değere geri döndü ({ok} kayıt)");
            }
            finally
            {
                undo();
                if (!t.IsApplied()) Fail(name + " · eski hâle dönüş", "test sonrası ayar ilk hâline dönmedi");
            }
        }
        catch (Exception ex)
        {
            Fail(name, ex.GetType().Name + ": " + ex.Message);
            try { Backup.Restore(e => e.Group == t.Id); } catch { }
        }
    }

    /// <summary>Ayarı geçici olarak "uygulanmamış" hâle getirir; geri döndüren işlemi verir.</summary>
    static Action Perturb(Tweak t)
    {
        void Pcfg(string a) { if (ProcRunner.Exec("powercfg.exe", a).Code != 0) throw new Exception("powercfg " + a); }
        Action PowerValue(string sub, string set, int tmp)
        {
            var g = Power.Active().Guid;
            int orig = Power.QueryAc(sub, set) ?? throw new Exception("güç ayarı okunamadı");
            Pcfg($"/setacvalueindex {g} {sub} {set} {tmp}"); Pcfg("/setactive " + g);
            return () => { Pcfg($"/setacvalueindex {g} {sub} {set} {orig}"); Pcfg("/setactive " + g); };
        }
        switch (t.Id)
        {
            case "power":
            {
                // Etkin planın geçici bir kopyası "performans dışı" bir adla oluşturulup etkinleştirilir.
                // (Bazı sistemlerde Windows'un hazır planları tamamen silinmiştir; kopyalanamazlar.)
                var g = Power.Active().Guid;
                var o = ProcRunner.Capture("powercfg.exe", "-duplicatescheme " + g);
                var m = Regex.Match(o, @"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
                if (!m.Success) throw new Exception("geçici plan oluşturulamadı");
                var tmp = m.Value.ToLowerInvariant();
                Pcfg($"-changename {tmp} \"UPO Test\"");
                Pcfg("/setactive " + tmp);
                return () => { Pcfg("/setactive " + g); ProcRunner.Exec("powercfg.exe", "-delete " + tmp); };
            }
            case "gamemode":
            {
                const string gb = @"Software\Microsoft\GameBar";
                var a = Reg.Get("HKCU", gb, "AutoGameModeEnabled");
                Reg.RawSet("HKCU", gb, "AutoGameModeEnabled", 0, RegistryValueKind.DWord);
                return () => { if (a == null) { using var b = Reg.Base("HKCU"); using var k = b.OpenSubKey(gb, true); k?.DeleteValue("AutoGameModeEnabled", false); } else Reg.RawSet("HKCU", gb, "AutoGameModeEnabled", a, RegistryValueKind.DWord); };
            }
            case "mouse":
            {
                // Windows fare ayarlarını SystemParametersInfo ile kendisi yeniden yazar; silmek yerine varsayılan değere çekilir.
                var a = Reg.Get("HKCU", @"Control Panel\Mouse", "MouseSpeed");
                Reg.RawSet("HKCU", @"Control Panel\Mouse", "MouseSpeed", "1", RegistryValueKind.String);
                return () => { Reg.RawSet("HKCU", @"Control Panel\Mouse", "MouseSpeed", a ?? "0", RegistryValueKind.String); Native.RefreshMouse(); };
            }
            case "usb": return PowerValue(Power.UsbSub, Power.UsbSuspend, 1);
            case "pcie": return PowerValue(Power.PciSub, Power.PciAspm, 1);
            case "cpu":
            {
                var u1 = PowerValue(Power.CpuSub, Power.CpuMinCores, 50);
                return u1;
            }
            case "tcpglobal":
            {
                if (ProcRunner.Exec("netsh.exe", "int tcp set global timestamps=enabled").Code != 0) throw new Exception("netsh");
                return () => ProcRunner.Exec("netsh.exe", "int tcp set global timestamps=disabled");
            }
        }
        // Kayıt defteri ayarları: ilk değeri geçici olarak sil (Windows varsayılanı), sonra aynen geri yaz.
        var op = t.AllOps.FirstOrDefault(o => !o.MissingOk);
        if (op == null) return null;
        using (var b = Reg.Base(op.Hive))
        using (var k = b.OpenSubKey(op.Path, true))
        {
            var v = k?.GetValue(op.Name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (v == null) return null;
            var kind = k.GetValueKind(op.Name);
            k.DeleteValue(op.Name);
            return () => Reg.RawSet(op.Hive, op.Path, op.Name, v, kind);
        }
    }

    /// <summary>Ayarın dokunduğu her şeyin ham hâli: kayıt defteri değerleri, güç planı, güç ayarları, TCP ayarları, hizmet durumu.</summary>
    static Dictionary<string, string> Snapshot(Tweak t)
    {
        var d = new Dictionary<string, string>();
        foreach (var o in t.AllOps) d[$"{o.Hive}\\{o.Path}\\{o.Name}"] = RegRaw(o.Hive, o.Path, o.Name);
        switch (t.Id)
        {
            case "power": d["scheme"] = Power.Active().Guid; break;
            case "usb": d["usb"] = Power.QueryAc(Power.UsbSub, Power.UsbSuspend)?.ToString(); break;
            case "pcie": d["pcie"] = Power.QueryAc(Power.PciSub, Power.PciAspm)?.ToString(); break;
            case "cpu":
                d["cores"] = Power.QueryAc(Power.CpuSub, Power.CpuMinCores)?.ToString();
                d["minstate"] = Power.QueryAc(Power.CpuSub, Power.CpuMinState)?.ToString();
                break;
            case "tcpglobal": foreach (var kv in Devices.ReadTcpGlobals()) d["tcp." + kv.Key] = kv.Value; break;
            case "dxwindowed": d["dx"] = RegRaw("HKCU", @"Software\Microsoft\DirectX\UserGpuPreferences", "DirectXUserGlobalSettings"); break;
            case "telemetry": d["DiagTrack.state"] = ServiceState("DiagTrack"); break;
        }
        return d;
    }

    static string RegRaw(string hive, string path, string name)
    {
        try
        {
            using var b = Reg.Base(hive);
            using var k = b.OpenSubKey(path);
            var v = k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
            if (v == null) return "(yok)";
            var kind = k.GetValueKind(name);
            return kind + ":" + (v is byte[] bb ? Convert.ToHexString(bb) : v is string[] ss ? string.Join("|", ss) : v.ToString());
        }
        catch (Exception ex) { return "(okunamadı: " + ex.Message + ")"; }
    }

    static string ServiceState(string name)
    {
        var m = Regex.Match(ProcRunner.Capture("sc.exe", "query " + name), @"STATE\s*:\s*(\d+)");
        return m.Success ? m.Groups[1].Value : "(yok)";
    }

    // ───────────── Arayüz testi ─────────────

    static void TestUi(string outDir)
    {
        // Gerçek uygulamayla aynı koşullar: pencere Application.Run içinde çalışır, sayfalar zamanlayıcıyla gezilir.
        Exception uiError = null;
        Application.ThreadException += (_, e) => uiError = e.Exception;
        MainForm form = null;
        try
        {
            Settings.S.AutoUpdate = false;
            form = new MainForm { StartPosition = FormStartPosition.Manual, Location = new Point(0, 0), WindowState = FormWindowState.Normal, ShowInTaskbar = false };
            form.Size = new Size(P(1260), P(840));
            var f = form;
            f.Shown += async (_, _) =>
            {
                try
                {
                    await Wait(f, 1500, 60000);   // açılış: donanım okuma + tarama
                    for (int i = 0; i < 10; i++)
                    {
                        uiError = null;
                        string name = $"Sayfa {i + 1:00}";
                        try
                        {
                            f.Show(i);
                            // Tek Tık sayfası ayar durumlarını arka planda okur; Temizlik sayfası boyut hesaplar.
                            await Wait(f, i == 1 ? 8000 : 1500, i == 3 ? 30000 : 15000);
                            if (uiError != null) throw uiError;
                            using var bmp = new Bitmap(f.Width, f.Height);
                            f.DrawToBitmap(bmp, new Rectangle(Point.Empty, f.Size));
                            bmp.Save(Path.Combine(outDir, $"sayfa-{i + 1:00}.png"), System.Drawing.Imaging.ImageFormat.Png);
                            Pass(name, $"sayfa-{i + 1:00}.png");
                        }
                        catch (Exception ex) { Fail(name, ex.GetType().Name + ": " + ex.Message); }
                    }
                    await TestTrayAndDialogs(f, outDir);
                }
                finally { f.Close(); }
            };
            Application.Run(form);
        }
        catch (Exception ex) { Fail("Ana pencere", ex.GetType().Name + ": " + ex.Message); }
        finally { try { form?.Dispose(); } catch { } }
    }

    static void Snap(Control c, string file)
    {
        using var bmp = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height));
        c.DrawToBitmap(bmp, new Rectangle(Point.Empty, c.Size));
        bmp.Save(file, System.Drawing.Imaging.ImageFormat.Png);
    }

    static async Task TestTrayAndDialogs(MainForm f, string outDir)
    {
        var t = f.TrayIcon;
        if (t == null) { Fail("Tepsi simgesi", "oluşturulmadı"); return; }
        Pass("Tepsi simgesi oluşturuldu");
        try
        {
            Settings.S.TrayOnMinimize = true;
            f.WindowState = FormWindowState.Minimized;
            await Task.Delay(600);
            if (f.Visible) Fail("Tepsiye gizleme", "küçültünce pencere görünür kaldı");
            else
            {
                t.ShowWindow();
                await Task.Delay(600);
                if (!f.Visible || f.WindowState != FormWindowState.Normal) Fail("Tepsiden geri açma", "pencere geri gelmedi");
                else Pass("Tepsiye gizleme ve geri açma");
            }
        }
        catch (Exception ex) { Fail("Tepsiye gizleme", ex.Message); }
        try
        {
            t.Menu.Show(f, new Point(P(300), P(200)));
            await Task.Delay(400);
            Snap(t.Menu, Path.Combine(outDir, "tepsi-menu.png"));
            t.Menu.Close();
            Pass("Tepsi menüsü", "tepsi-menu.png");
        }
        catch (Exception ex) { Fail("Tepsi menüsü", ex.Message); }
        try
        {
            using var d = new HudDialog("Bilgisayar şimdi yeniden başlatılsın mı? (Açık işlerinizi kaydedin.)\n\nDaha sonra kendiniz de yeniden başlatabilirsiniz.",
                "UPO · Onay", MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2)
            { StartPosition = FormStartPosition.Manual, Location = new Point(P(200), P(150)) };
            d.Show(f);
            await Task.Delay(400);
            Snap(d, Path.Combine(outDir, "mesaj-penceresi.png"));
            d.Close();
            using var tc = new TypeConfirm("Bellek Bütünlüğü", "Bellek Bütünlüğü kapatılacak. Bu, bazı saldırılara karşı korumayı azaltır.")
            { StartPosition = FormStartPosition.Manual, Location = new Point(P(200), P(150)) };
            tc.Show(f);
            await Task.Delay(400);
            Snap(tc, Path.Combine(outDir, "evet-onayi.png"));
            tc.Close();
            Pass("Temalı pencereler", "mesaj-penceresi.png, evet-onayi.png");
        }
        catch (Exception ex) { Fail("Temalı pencereler", ex.Message); }
    }

    /// <summary>En az <paramref name="minMs"/>, en fazla <paramref name="maxMs"/> bekler; uygulama meşgulse beklemeye devam eder.</summary>
    static async Task Wait(MainForm f, int minMs, int maxMs)
    {
        var sw = Stopwatch.StartNew();
        await Task.Delay(minMs);
        while (f.Busy && sw.ElapsedMilliseconds < maxMs) await Task.Delay(100);
    }
}
