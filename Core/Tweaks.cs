namespace FpsAtolyesi.Core;

public enum Profile { Balanced, Competitive, Custom }

public class RegOp
{
    public string Hive, Path, Name;
    public object Value;
    public RegistryValueKind Kind;
    public bool MissingOk;

    public RegOp(string hive, string path, string name, object value, RegistryValueKind kind = RegistryValueKind.DWord, bool missingOk = false)
    { Hive = hive; Path = path; Name = name; Value = value; Kind = kind; MissingOk = missingOk; }

    public bool IsSet()
    {
        var cur = Reg.Get(Hive, Path, Name);
        if (cur == null) return MissingOk;
        if (Kind == RegistryValueKind.DWord)
        {
            try { return Convert.ToInt32(cur) == (int)Value; } catch { return false; }
        }
        if (Kind == RegistryValueKind.Binary) return cur is byte[] a && Value is byte[] b && a.AsSpan().SequenceEqual(b);
        return string.Equals(cur.ToString(), Value.ToString(), StringComparison.OrdinalIgnoreCase);
    }
}

public class Tweak
{
    public string Id, Title, Desc, Cat;
    public bool Balanced, Competitive, NeedsRestart;
    /// <summary>Microsoft'un belgelemediği, etkisi kanıtlanmamış ayar: yalnızca Özel profilde, uyarıyla sunulur ve skora katılmaz.</summary>
    public bool Experimental;
    public int Weight = 4;
    public List<RegOp> Ops = new();
    /// <summary>Cihaza göre değişen kayıt defteri işlemleri (ör. her ağ kartı veya USB cihazı için ayrı anahtar).</summary>
    public Func<List<RegOp>> OpsFn;

    public List<RegOp> AllOps => OpsFn == null ? Ops : Ops.Concat(OpsFn()).ToList();
    /// <summary>Skora ve taramaya yalnızca bir profile dahil olan ayarlar katılır; Özel'e özgü ve deneysel ayarlar katılmaz.</summary>
    public bool Scored => (Balanced || Competitive) && !Experimental;
    public Func<bool> CheckFn, SupportedFn;
    public Action<Profile> ApplyFn;
    public Action AfterApply;

    public bool Supported { get { try { return SupportedFn?.Invoke() ?? (OpsFn == null || OpsFn().Count > 0); } catch (Exception ex) { Diag.Write("Tweak.Supported " + Id, ex); return false; } } }
    public bool InProfile(Profile p) => p == Profile.Balanced ? Balanced : p == Profile.Competitive ? Competitive : false;

    public bool IsApplied()
    {
        try { if (CheckFn != null) return CheckFn(); var ops = AllOps; return ops.Count > 0 && ops.All(o => o.IsSet()); }
        catch (Exception ex) { Diag.Write("Tweak.IsApplied " + Id, ex); return false; }
    }

    public void Apply(Profile p)
    {
        if (ApplyFn != null) ApplyFn(p);
        else foreach (var o in AllOps) Reg.Set(Id, o.Hive, o.Path, o.Name, o.Value, o.Kind);
        AfterApply?.Invoke();
    }
}

/// <summary>
/// Tüm optimizasyon ayarları. Her biri gerçek, belgelenmiş bir Windows ayarıdır ve yedeklenerek uygulanır.
/// </summary>
public static class Tweaks
{
    const string MMCSS = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
    const string CDM = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
    const string DX = @"Software\Microsoft\DirectX\UserGpuPreferences";
    const RegistryValueKind SZ = RegistryValueKind.String;

    public static int Build
    {
        get { int.TryParse(Reg.Get("HKLM", @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuild") as string, out var b); return b; }
    }

    public static readonly List<Tweak> All = new()
    {
        new Tweak
        {
            Id = "power", Cat = L.T("Güç"), Title = L.T("Yüksek / Nihai Performans güç planı"), Weight = 10, Balanced = true, Competitive = true,
            Desc = L.T("İşlemcinin frekans düşürmesini azaltır. Dengeli: Yüksek Performans · Rekabetçi: Nihai Performans."),
            SupportedFn = () => Power.Active().Guid != null,
            CheckFn = Power.IsPerformance,
            ApplyFn = p => Power.ApplyPerformance("power", p == Profile.Competitive),
        },
        new Tweak
        {
            Id = "usb", Cat = L.T("Güç"), Title = L.T("USB güç tasarrufu (seçici askıya alma) kapalı"), Weight = 3, Competitive = true,
            Desc = L.T("Fare/klavye gibi USB cihazların uykuya geçip gecikme yaratmasını önler (yalnızca prizdeyken)."),
            SupportedFn = () => Power.QueryAc(Power.UsbSub, Power.UsbSuspend) != null,
            CheckFn = () => Power.QueryAc(Power.UsbSub, Power.UsbSuspend) == 0,
            ApplyFn = _ => Power.SetAc("usb", Power.UsbSub, Power.UsbSuspend, 0),
        },
        new Tweak
        {
            Id = "pcie", Cat = L.T("Güç"), Title = L.T("PCIe güç tasarrufu kapalı"), Weight = 3, Competitive = true,
            Desc = L.T("Ekran kartı bağlantısının enerji tasarrufu moduna geçmesini engeller (yalnızca prizdeyken)."),
            SupportedFn = () => Power.QueryAc(Power.PciSub, Power.PciAspm) != null,
            CheckFn = () => Power.QueryAc(Power.PciSub, Power.PciAspm) == 0,
            ApplyFn = _ => Power.SetAc("pcie", Power.PciSub, Power.PciAspm, 0),
        },
        new Tweak
        {
            Id = "throttle", Cat = L.T("Güç"), Title = L.T("Güç kısıtlaması (Power Throttling) kapalı"), Weight = 4, Competitive = true,
            Desc = L.T("Windows'un arka plandaki işlemleri yavaşlatırken oyunu da etkilemesini önler."),
            Ops = { new RegOp("HKLM", @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1) },
        },
        new Tweak
        {
            Id = "gamemode", Cat = L.T("Oyun"), Title = L.T("Oyun Modu açık"), Weight = 6, Balanced = true, Competitive = true,
            Desc = L.T("Windows oyun sırasında kaynakları oyuna öncelikli verir, güncelleme kurulumlarını erteler."),
            Ops =
            {
                new RegOp("HKCU", @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, missingOk: true),
                new RegOp("HKCU", @"Software\Microsoft\GameBar", "AllowAutoGameMode", 1, missingOk: true),
            },
        },
        new Tweak
        {
            Id = "gamedvr", Cat = L.T("Oyun"), Title = L.T("Arka plan oyun kaydı (Game DVR) kapalı"), Weight = 8, Balanced = true, Competitive = true,
            Desc = L.T("Xbox Game Bar'ın arka planda sürekli video kaydı tutmasını kapatır (FPS ve kare süresi iyileşir)."),
            Ops =
            {
                new RegOp("HKCU", @"System\GameConfigStore", "GameDVR_Enabled", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0),
            },
        },
        new Tweak
        {
            Id = "hags", Cat = L.T("Oyun"), Title = L.T("Donanım hızlandırmalı GPU zamanlaması (HAGS) açık"), Weight = 5, Competitive = true, NeedsRestart = true,
            Desc = L.T("GPU kendi belleğini yönetir, gecikme azalır. Destekleyen ekran kartı/sürücü gerekir."),
            Ops = { new RegOp("HKLM", @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2) },
        },
        new Tweak
        {
            Id = "dxwindowed", Cat = L.T("Oyun"), Title = L.T("Pencereli oyun optimizasyonu + VRR (Windows 11)"), Weight = 5, Balanced = true, Competitive = true,
            Desc = L.T("Pencereli/kenarlıksız oyunlarda gecikmeyi azaltır ve değişken yenileme hızını (G-Sync/FreeSync) iyileştirir."),
            SupportedFn = () => Build >= 22000,
            CheckFn = () =>
            {
                var d = ParseDx(Reg.Get("HKCU", DX, "DirectXUserGlobalSettings") as string);
                return d.TryGetValue("SwapEffectUpgradeEnable", out var a) && a == "1" && d.TryGetValue("VRROptimizeEnable", out var b) && b == "1";
            },
            ApplyFn = _ =>
            {
                var d = ParseDx(Reg.Get("HKCU", DX, "DirectXUserGlobalSettings") as string);
                d["SwapEffectUpgradeEnable"] = "1";
                d["VRROptimizeEnable"] = "1";
                Reg.Set("dxwindowed", "HKCU", DX, "DirectXUserGlobalSettings", string.Concat(d.Select(kv => kv.Key + "=" + kv.Value + ";")), SZ);
            },
        },
        new Tweak
        {
            Id = "mmcss", Cat = L.T("Oyun"), Title = L.T("Oyun görevlerine yüksek öncelik (MMCSS)"), Weight = 5, Balanced = true, Competitive = true,
            Desc = L.T("Windows çoklu ortam zamanlayıcısında oyunlara daha yüksek CPU/GPU önceliği verir."),
            Ops =
            {
                new RegOp("HKLM", MMCSS + @"\Tasks\Games", "GPU Priority", 8),
                new RegOp("HKLM", MMCSS + @"\Tasks\Games", "Priority", 6),
                new RegOp("HKLM", MMCSS + @"\Tasks\Games", "Scheduling Category", "High", SZ),
                new RegOp("HKLM", MMCSS + @"\Tasks\Games", "SFIO Priority", "High", SZ),
            },
        },
        new Tweak
        {
            Id = "foreground", Cat = L.T("Oyun"), Title = L.T("Öndeki pencereye (oyuna) işlemci önceliği"), Weight = 4, Competitive = true,
            Desc = L.T("İşlemci zaman dilimlerini aktif pencere lehine ayarlar (Win32PrioritySeparation)."),
            Ops = { new RegOp("HKLM", @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 0x26) },
        },
        new Tweak
        {
            Id = "network", Cat = L.T("Oyun"), Title = L.T("Ağ kısıtlaması kapalı, sistem tepkiselliği oyuna"), Weight = 3, Competitive = true,
            Desc = L.T("Çoklu ortam oynatılırken uygulanan ağ kısıtlamasını kaldırır, arka plana ayrılan CPU payını düşürür."),
            Ops =
            {
                new RegOp("HKLM", MMCSS, "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF)),
                new RegOp("HKLM", MMCSS, "SystemResponsiveness", 10),
            },
        },
        new Tweak
        {
            Id = "mouse", Cat = L.T("Giriş"), Title = L.T("Fare ivmesi (İşaretçi hassasiyetini artır) kapalı"), Weight = 4, Competitive = true,
            Desc = L.T("Nişan alırken fare hareketi hıza göre değişmez, 1:1 olur. Kas hafızası için önemlidir."),
            Ops =
            {
                new RegOp("HKCU", @"Control Panel\Mouse", "MouseSpeed", "0", SZ),
                new RegOp("HKCU", @"Control Panel\Mouse", "MouseThreshold1", "0", SZ),
                new RegOp("HKCU", @"Control Panel\Mouse", "MouseThreshold2", "0", SZ),
            },
            AfterApply = Native.RefreshMouse,
        },
        new Tweak
        {
            Id = "stickykeys", Cat = L.T("Giriş"), Title = L.T("Yapışkan Tuşlar kısayolu kapalı"), Weight = 2, Balanced = true, Competitive = true,
            Desc = L.T("Oyunda Shift'e 5 kez basınca açılan pencere oyunu simge durumuna küçültmez."),
            Ops =
            {
                new RegOp("HKCU", @"Control Panel\Accessibility\StickyKeys", "Flags", "506", SZ),
                new RegOp("HKCU", @"Control Panel\Accessibility\ToggleKeys", "Flags", "58", SZ),
                new RegOp("HKCU", @"Control Panel\Accessibility\Keyboard Response", "Flags", "122", SZ),
            },
        },
        new Tweak
        {
            Id = "update", Cat = "Windows", Title = L.T("Windows Update oyun saatlerinde yeniden başlatmaz"), Weight = 4, Balanced = true, Competitive = true,
            Desc = L.T("Etkin saatleri 10:00 – 02:00 olarak ayarlar; Windows bu aralıkta kendiliğinden yeniden başlatmaz."),
            Ops =
            {
                new RegOp("HKLM", @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "SmartActiveHoursState", 0),
                new RegOp("HKLM", @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "ActiveHoursStart", 10),
                new RegOp("HKLM", @"SOFTWARE\Microsoft\WindowsUpdate\UX\Settings", "ActiveHoursEnd", 2),
            },
        },
        new Tweak
        {
            Id = "delivery", Cat = "Windows", Title = L.T("Teslim Optimizasyonu (eşler arası güncelleme) kapalı"), Weight = 3, Balanced = true, Competitive = true,
            Desc = L.T("Bilgisayarınızın internetteki diğer bilgisayarlara güncelleme yüklemesini durdurur (ping ve bant genişliği)."),
            Ops = { new RegOp("HKU", @"S-1-5-20\Software\Microsoft\Windows\CurrentVersion\DeliveryOptimization\Settings", "DownloadMode", 0) },
        },
        new Tweak
        {
            Id = "ads", Cat = "Windows", Title = L.T("Windows önerileri ve reklamları kapalı"), Weight = 3, Balanced = true, Competitive = true,
            Desc = L.T("Başlat menüsü önerileri, ipuçları ve sessizce yüklenen uygulamaları kapatır."),
            Ops =
            {
                new RegOp("HKCU", CDM, "SystemPaneSuggestionsEnabled", 0),
                new RegOp("HKCU", CDM, "SilentInstalledAppsEnabled", 0),
                new RegOp("HKCU", CDM, "SoftLandingEnabled", 0),
                new RegOp("HKCU", CDM, "SubscribedContent-338388Enabled", 0),
                new RegOp("HKCU", CDM, "SubscribedContent-338389Enabled", 0),
                new RegOp("HKCU", CDM, "SubscribedContent-353694Enabled", 0),
                new RegOp("HKCU", CDM, "SubscribedContent-353696Enabled", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\UserProfileEngagement", "ScoobeSystemSettingEnabled", 0),
                // v1.6: kilit ekranı ipuçları, güncelleme sonrası karşılama, Ayarlar önerileri, önceden yüklenen uygulamalar, Gezgin reklamları
                new RegOp("HKCU", CDM, "SubscribedContent-338387Enabled", 0),
                new RegOp("HKCU", CDM, "SubscribedContent-338393Enabled", 0),
                new RegOp("HKCU", CDM, "SubscribedContent-310093Enabled", 0),
                new RegOp("HKCU", CDM, "SubscribedContent-314563Enabled", 0),
                new RegOp("HKCU", CDM, "RotatingLockScreenOverlayEnabled", 0),
                new RegOp("HKCU", CDM, "OemPreInstalledAppsEnabled", 0),
                new RegOp("HKCU", CDM, "PreInstalledAppsEnabled", 0),
                new RegOp("HKCU", CDM, "PreInstalledAppsEverEnabled", 0),
                new RegOp("HKCU", CDM, "SubscribedContentEnabled", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ShowSyncProviderNotifications", 0),
            },
        },
        new Tweak
        {
            Id = "visual", Cat = "Windows", Title = L.T("Saydamlık ve animasyonlar kapalı"), Weight = 3, Competitive = true,
            Desc = L.T("Masaüstü saydamlık efektlerini ve pencere/görev çubuğu animasyonlarını kapatır."),
            Ops =
            {
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0),
                new RegOp("HKCU", @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", SZ),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "TaskbarAnimations", 0),
            },
        },
        new Tweak
        {
            Id = "bgapps", Cat = L.T("Arka plan"), Title = L.T("Arka plan uygulamaları kapalı"), Weight = 3, Competitive = true,
            Desc = L.T("Mağaza uygulamalarının siz kullanmazken arka planda çalışmasını engeller."),
            Ops =
            {
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 1),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", 0),
            },
        },
        new Tweak
        {
            Id = "startdelay", Cat = L.T("Arka plan"), Title = L.T("Açılış gecikmesi kapalı"), Weight = 2, Balanced = true, Competitive = true,
            Desc = L.T("Windows'un açılışta başlangıç uygulamalarını bilerek geciktirmesini kaldırır."),
            Ops = { new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0) },
        },
        new Tweak
        {
            Id = "telemetry", Cat = L.T("Arka plan"), Title = L.T("Windows telemetri hizmeti (DiagTrack) kapalı"), Weight = 3, Balanced = true, Competitive = true,
            Desc = L.T("Bağlı Kullanıcı Deneyimleri ve Telemetri hizmetini durdurur (disk/ağ kullanımı azalır)."),
            SupportedFn = () => Reg.KeyExists("HKLM", @"SYSTEM\CurrentControlSet\Services\DiagTrack"),
            Ops = { new RegOp("HKLM", @"SYSTEM\CurrentControlSet\Services\DiagTrack", "Start", 4) },
            AfterApply = () => ProcRunner.Capture("sc.exe", "stop DiagTrack", 15000),
        },

        // ───────────── v1.6: ek güç, giriş ve ağ ayarları ─────────────
        new Tweak
        {
            Id = "cpu", Cat = L.T("Güç"), Title = L.T("İşlemci çekirdek park etme kapalı, en düşük işlemci durumu %100"), Weight = 3, Competitive = true,
            Desc = L.T("Tüm çekirdekler uyanık kalır ve işlemci frekansı düşmez (yalnızca prizdeyken). Daha fazla ısı ve güç tüketimi; masaüstü için önerilir."),
            SupportedFn = () => Power.QueryAc(Power.CpuSub, Power.CpuMinCores) != null && Power.QueryAc(Power.CpuSub, Power.CpuMinState) != null,
            CheckFn = () => Power.QueryAc(Power.CpuSub, Power.CpuMinCores) == 100 && Power.QueryAc(Power.CpuSub, Power.CpuMinState) == 100,
            ApplyFn = _ => { Power.SetAc("cpu", Power.CpuSub, Power.CpuMinCores, 100); Power.SetAc("cpu", Power.CpuSub, Power.CpuMinState, 100); },
        },
        new Tweak
        {
            Id = "usbdev", Cat = L.T("Giriş"), Title = L.T("USB cihazlarının boşta uyku moduna geçmesi kapalı"), Weight = 2, Competitive = true, NeedsRestart = true,
            Desc = L.T("Fare, klavye ve kulaklık gibi bağlı USB cihazlarda cihaz düzeyindeki güç tasarrufunu kapatır (gecikme sıçramalarını önler)."),
            OpsFn = () => Devices.UsbDeviceParams().SelectMany(p => new[]
            {
                new RegOp("HKLM", p, "EnhancedPowerManagementEnabled", 0),
                new RegOp("HKLM", p, "AllowIdleIrpInD3", 0),
                new RegOp("HKLM", p, "SelectiveSuspendEnabled", 0),
            }).ToList(),
        },
        new Tweak
        {
            Id = "nicpower", Cat = L.T("Ağ"), Title = L.T("Ağ kartının güç tasarrufu kapalı"), Weight = 2, Competitive = true, NeedsRestart = true,
            Desc = L.T("Windows'un enerji tasarrufu için ağ kartını kapatmasını engeller (Aygıt Yöneticisi → Güç Yönetimi). Ping sıçramalarını azaltır."),
            OpsFn = () => Devices.PhysicalNics().Select(p => new RegOp("HKLM", p, "PnPCapabilities", 24)).ToList(),
        },
        new Tweak
        {
            Id = "nagle", Cat = L.T("Ağ"), Title = L.T("Nagle algoritması kapalı (TCP paketleri bekletilmez)"), Weight = 2, Competitive = true, NeedsRestart = true,
            Desc = L.T("Küçük TCP paketlerinin birleştirilmek için bekletilmesini kapatır. TCP kullanan oyunlarda tepki süresine yardımcı olabilir; UDP kullanan oyunları etkilemez."),
            OpsFn = () => Devices.ActiveTcpInterfaces().SelectMany(p => new[]
            {
                new RegOp("HKLM", p, "TcpAckFrequency", 1),
                new RegOp("HKLM", p, "TCPNoDelay", 1),
            }).ToList(),
        },
        new Tweak
        {
            Id = "tcpglobal", Cat = L.T("Ağ"), Title = L.T("TCP: RSC, ECN, zaman damgası ve sezgisel ölçekleme kapalı"), Weight = 2, Competitive = true,
            Desc = L.T("Paketleri gruplayan veya geciktirebilen TCP özelliklerini kapatır (netsh). Önceki değerler yedeklenir."),
            SupportedFn = () => Devices.ReadTcpGlobals().Count == Devices.TcpSettings.Length,
            CheckFn = Devices.TcpGlobalsDisabled,
            ApplyFn = _ => Devices.DisableTcpGlobals("tcpglobal"),
        },
        new Tweak
        {
            Id = "visualfx", Cat = "Windows", Title = L.T("Görsel efektler: en iyi performans"), Weight = 2, Competitive = true, NeedsRestart = true,
            Desc = L.T("Sürüklerken pencere içeriği, gölgeler, Peek ve saydam seçim kutusu gibi efektleri kapatır; yazı tipi yumuşatma açık kalır."),
            Ops =
            {
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3),
                new RegOp("HKCU", @"Control Panel\Desktop", "UserPreferencesMask", new byte[] { 0x90, 0x12, 0x03, 0x80, 0x10, 0x00, 0x00, 0x00 }, RegistryValueKind.Binary),
                new RegOp("HKCU", @"Control Panel\Desktop", "DragFullWindows", "0", SZ),
                new RegOp("HKCU", @"Control Panel\Desktop", "FontSmoothing", "2", SZ),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ListviewAlphaSelect", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced", "ListviewShadow", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\DWM", "EnableAeroPeek", 0),
            },
        },
        new Tweak
        {
            Id = "widgets", Cat = L.T("Arka plan"), Title = L.T("Haberler ve ilgi alanları / Pencere öğeleri kapalı"), Weight = 2, Competitive = true,
            Desc = L.T("Görev çubuğundaki haber ve hava durumu panelini (Windows 10) ve Pencere Öğeleri'ni (Windows 11) kapatır; arka planda çalışan işlemleri azaltır."),
            Ops =
            {
                new RegOp("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\Windows Feeds", "EnableFeeds", 0),
                new RegOp("HKLM", @"SOFTWARE\Policies\Microsoft\Dsh", "AllowNewsAndInterests", 0),
            },
        },
        new Tweak
        {
            Id = "maps", Cat = L.T("Arka plan"), Title = L.T("Çevrimdışı haritaların otomatik güncellenmesi kapalı"), Weight = 1, Balanced = true, Competitive = true,
            Desc = L.T("Windows'un arka planda harita verisi indirmesini durdurur."),
            Ops = { new RegOp("HKLM", @"SYSTEM\Maps", "AutoUpdateEnabled", 0) },
        },

        // ───────────── v1.6: gizlilik ─────────────
        new Tweak
        {
            Id = "privacy", Cat = L.T("Gizlilik"), Title = L.T("Reklam kimliği ve kişiselleştirilmiş öneriler kapalı"), Weight = 2, Balanced = true, Competitive = true,
            Desc = L.T("Uygulamaların reklam kimliğini kullanmasını, tanılama verisine göre öneri gösterilmesini ve web sitelerinin dil listesine erişmesini kapatır."),
            Ops =
            {
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\Privacy", "TailoredExperiencesWithDiagnosticDataEnabled", 0),
                new RegOp("HKCU", @"Control Panel\International\User Profile", "HttpAcceptLanguageOptOut", 1),
                new RegOp("HKCU", @"Software\Policies\Microsoft\Windows\CloudContent", "DisableTailoredExperiencesWithDiagnosticData", 1),
                new RegOp("HKCU", @"Software\Policies\Microsoft\Windows\CloudContent", "DisableThirdPartySuggestions", 1),
                new RegOp("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\CloudContent", "DisableWindowsConsumerFeatures", 1),
            },
        },
        new Tweak
        {
            Id = "telemetrypol", Cat = L.T("Gizlilik"), Title = L.T("Tanılama verisi en aza, etkinlik geçmişi ve geri bildirim istekleri kapalı"), Weight = 2, Balanced = true, Competitive = true,
            Desc = L.T("Telemetri ilkesini en düşük düzeye ayarlar, etkinlik geçmişini ve \"Geri bildirim verin\" pencerelerini kapatır. Ayarlar'da \"kuruluşunuz tarafından yönetiliyor\" yazısı görünebilir."),
            Ops =
            {
                new RegOp("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0),
                new RegOp("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowDeviceNameInTelemetry", 0),
                new RegOp("HKLM", @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\DataCollection", "AllowTelemetry", 0),
                new RegOp("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "PublishUserActivities", 0),
                new RegOp("HKLM", @"SOFTWARE\Policies\Microsoft\Windows\System", "UploadUserActivities", 0),
                new RegOp("HKCU", @"Software\Microsoft\Siuf\Rules", "NumberOfSIUFInPeriod", 0),
            },
        },
        new Tweak
        {
            Id = "typing", Cat = L.T("Gizlilik"), Title = L.T("Yazma, mürekkep ve çevrimiçi konuşma verisi toplama kapalı"), Weight = 1,
            Desc = L.T("Klavye ve el yazısı örneklerinin toplanmasını ve çevrimiçi konuşma tanımayı kapatır. Sesle yazma (Win+H) çalışmaz. Yalnızca Özel profilde."),
            Ops =
            {
                new RegOp("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitInkCollection", 1),
                new RegOp("HKCU", @"Software\Microsoft\InputPersonalization", "RestrictImplicitTextCollection", 1),
                new RegOp("HKCU", @"Software\Microsoft\InputPersonalization\TrainedDataStore", "HarvestContacts", 0),
                new RegOp("HKCU", @"Software\Microsoft\Personalization\Settings", "AcceptedPrivacyPolicy", 0),
                new RegOp("HKCU", @"Software\Microsoft\Speech_OneCore\Settings\OnlineSpeechPrivacy", "HasAccepted", 0),
            },
        },
        new Tweak
        {
            Id = "sync", Cat = L.T("Gizlilik"), Title = L.T("Windows ayar eşitlemesi kapalı"), Weight = 1,
            Desc = L.T("Tema, parola, tarayıcı ve erişilebilirlik ayarlarının Microsoft hesabıyla eşitlenmesini kapatır (Windows 10). Yalnızca Özel profilde."),
            SupportedFn = () => Build < 22000,
            Ops =
            {
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SettingSync", "SyncPolicy", 5),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SettingSync\Groups\Personalization", "Enabled", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SettingSync\Groups\BrowserSettings", "Enabled", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SettingSync\Groups\Credentials", "Enabled", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SettingSync\Groups\Accessibility", "Enabled", 0),
                new RegOp("HKCU", @"Software\Microsoft\Windows\CurrentVersion\SettingSync\Groups\Windows", "Enabled", 0),
            },
        },
        new Tweak
        {
            Id = "appperms", Cat = L.T("Gizlilik"), Title = L.T("Uygulama izinleri: konum, kişiler, takvim, e-posta, mesajlar kapalı"), Weight = 1,
            Desc = L.T("Mağaza uygulamalarının konum, hesap bilgisi, kişiler, takvim, arama geçmişi, e-posta, görevler, mesajlar, bildirimler ve tanılama bilgisine erişimini kapatır. Hava durumu ve harita gibi uygulamalar konumu kullanamaz. Yalnızca Özel profilde."),
            Ops =
            {
                new RegOp("HKCU", CAM + "location", "Value", "Deny", SZ),
                new RegOp("HKCU", CAM + "appDiagnostics", "Value", "Deny", SZ),
                new RegOp("HKCU", CAM + "userAccountInformation", "Value", "Deny", SZ),
                new RegOp("HKLM", CAM + "userNotificationListener", "Value", "Deny", SZ),
                new RegOp("HKLM", CAM + "contacts", "Value", "Deny", SZ),
                new RegOp("HKLM", CAM + "appointments", "Value", "Deny", SZ),
                new RegOp("HKLM", CAM + "phoneCall", "Value", "Deny", SZ),
                new RegOp("HKLM", CAM + "phoneCallHistory", "Value", "Deny", SZ),
                new RegOp("HKLM", CAM + "email", "Value", "Deny", SZ),
                new RegOp("HKLM", CAM + "userDataTasks", "Value", "Deny", SZ),
                new RegOp("HKLM", CAM + "chat", "Value", "Deny", SZ),
            },
        },

        // ───────────── v1.6: deneysel (belgelenmemiş) ─────────────
        new Tweak
        {
            Id = "exp_latency", Cat = L.T("Deneysel"), Experimental = true, Weight = 0, NeedsRestart = true,
            Title = L.T("DENEYSEL · Güç gecikme toleransları en düşük (DPC/ISR)"),
            Desc = L.T("Belgelenmemiş güç ve ekran kartı gecikme toleransı değerlerini 1'e ayarlar. Etkisi kanıtlanmamıştır; bazı sistemlerde ısınma veya kararsızlık yapabilir. Skora katılmaz."),
            Ops = LatencyOps(),
        },
        new Tweak
        {
            Id = "exp_kernel", Cat = L.T("Deneysel"), Experimental = true, Weight = 0, NeedsRestart = true,
            Title = L.T("DENEYSEL · Çekirdek zamanlayıcı değerleri (QuantumLength, TimeIncrement)"),
            Desc = L.T("Session Manager\\kernel altındaki belgelenmemiş zamanlayıcı değerlerini değiştirir. Windows bu değerlerin çoğunu yok sayabilir; sorun yaşarsanız Modül 08 ile geri alın. Skora katılmaz."),
            Ops =
            {
                new RegOp("HKLM", KERNEL, "PriorityControl", 0x32),
                new RegOp("HKLM", KERNEL, "DisableOverlappedExecution", 0),
                new RegOp("HKLM", KERNEL, "TimeIncrement", 0x0f),
                new RegOp("HKLM", KERNEL, "QuantumLength", 0x14),
            },
        },
        new Tweak
        {
            Id = "exp_threaddpc", Cat = L.T("Deneysel"), Experimental = true, Weight = 0, NeedsRestart = true,
            Title = L.T("DENEYSEL · İş parçacıklı DPC'ler kapalı (ThreadDpcEnable)"),
            Desc = L.T("Sürücü kesmelerinin iş parçacığı olarak çalıştırılmasını kapatır. Bazı ses ve ağ sürücüleriyle sorun çıkarabilir. Skora katılmaz."),
            Ops = { new RegOp("HKLM", KERNEL, "ThreadDpcEnable", 0) },
        },
    };

    const string CAM = @"Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore\";
    const string KERNEL = @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel";

    static List<RegOp> LatencyOps()
    {
        const string pw = @"SYSTEM\CurrentControlSet\Control\Power";
        const string gp = @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers\Power";
        var ops = new List<RegOp>();
        foreach (var n in new[] { "ExitLatency", "ExitLatencyCheckEnabled", "Latency", "LatencyToleranceDefault", "LatencyToleranceFSVP",
                                  "LatencyTolerancePerfOverride", "LatencyToleranceScreenOffIR", "RtlCapabilityCheckLatency" })
            ops.Add(new RegOp("HKLM", pw, n, 1));
        foreach (var n in new[] { "DefaultD3TransitionLatencyActivelyUsed", "DefaultD3TransitionLatencyIdleLongTime", "DefaultD3TransitionLatencyIdleMonitorOff",
                                  "DefaultD3TransitionLatencyIdleNoContext", "DefaultD3TransitionLatencyIdleShortTime", "DefaultD3TransitionLatencyIdleVeryLongTime",
                                  "DefaultLatencyToleranceIdle0", "DefaultLatencyToleranceIdle0MonitorOff", "DefaultLatencyToleranceIdle1",
                                  "DefaultLatencyToleranceIdle1MonitorOff", "DefaultLatencyToleranceMemory", "DefaultLatencyToleranceNoContext",
                                  "DefaultLatencyToleranceNoContextMonitorOff", "DefaultLatencyToleranceOther", "DefaultLatencyToleranceTimerPeriod",
                                  "DefaultMemoryRefreshLatencyToleranceActivelyUsed", "DefaultMemoryRefreshLatencyToleranceMonitorOff",
                                  "DefaultMemoryRefreshLatencyToleranceNoContext", "Latency", "MaxIAverageGraphicsLatencyInOneBucket",
                                  "MiracastPerfTrackGraphicsLatency", "MonitorLatencyTolerance", "MonitorRefreshLatencyTolerance", "TransitionLatency" })
            ops.Add(new RegOp("HKLM", gp, n, 1));
        return ops;
    }

    static Dictionary<string, string> ParseDx(string s)
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in (s ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var i = part.IndexOf('=');
            if (i > 0) d[part[..i].Trim()] = part[(i + 1)..].Trim();
        }
        return d;
    }

    public static string GroupTitle(string group) => group switch
    {
        "startup" => L.T("Başlangıç uygulamaları"),
        "vbs" => L.T("Bellek Bütünlüğü (VBS)"),
        _ => All.FirstOrDefault(t => t.Id == group)?.Title ?? group,
    };
}
