using System.Management;

namespace FpsAtolyesi.Core;

/// <summary>Cihaza göre değişen ayarlar için kayıt defteri yolları (ağ arayüzleri, ağ kartları, USB cihazları) ve TCP genel ayarları.</summary>
public static class Devices
{
    const string TcpIfaces = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
    const string NetClass = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e972-e325-11ce-bfc1-08002be10318}";

    /// <summary>IP adresi olan (kullanılan) TCP/IP arayüzlerinin kayıt defteri yolları.</summary>
    public static List<string> ActiveTcpInterfaces()
    {
        var res = new List<string>();
        try
        {
            using var b = Reg.Base("HKLM");
            using var root = b.OpenSubKey(TcpIfaces);
            if (root == null) return res;
            foreach (var name in root.GetSubKeyNames())
            {
                if (!Guid.TryParse(name, out _)) continue;
                using var k = root.OpenSubKey(name);
                if (k == null) continue;
                bool HasIp(object v) => v switch
                {
                    string s => !string.IsNullOrWhiteSpace(s) && s != "0.0.0.0",
                    string[] a => a.Any(x => !string.IsNullOrWhiteSpace(x) && x != "0.0.0.0"),
                    _ => false,
                };
                if (HasIp(k.GetValue("DhcpIPAddress")) || HasIp(k.GetValue("IPAddress"))) res.Add(TcpIfaces + "\\" + name);
            }
        }
        catch (Exception ex) { Diag.Write("Devices.ActiveTcpInterfaces", ex); }
        return res;
    }

    /// <summary>Fiziksel ağ kartlarının sürücü sınıfı anahtarları (sanal adaptörler hariç).</summary>
    public static List<string> PhysicalNics()
    {
        var res = new List<string>();
        try
        {
            using var b = Reg.Base("HKLM");
            using var root = b.OpenSubKey(NetClass);
            if (root == null) return res;
            foreach (var name in root.GetSubKeyNames())
            {
                if (!Regex.IsMatch(name, @"^\d{4}$")) continue;
                using var k = root.OpenSubKey(name);
                if (k?.GetValue("NetCfgInstanceId") == null) continue;
                // NCF_PHYSICAL (0x4): fiziksel cihaz. Ek olarak PCI/USB üzerinden bağlı olmalı.
                int ch = k.GetValue("Characteristics") is int c ? c : 0;
                var dev = k.GetValue("DeviceInstanceID") as string ?? "";
                if ((ch & 0x4) != 0 && (dev.StartsWith(@"PCI\", StringComparison.OrdinalIgnoreCase) || dev.StartsWith(@"USB\", StringComparison.OrdinalIgnoreCase)))
                    res.Add(NetClass + "\\" + name);
            }
        }
        catch (Exception ex) { Diag.Write("Devices.PhysicalNics", ex); }
        return res;
    }

    static List<string> usbCache;
    static DateTime usbCacheTime;

    /// <summary>Bağlı USB cihazlarının "Device Parameters" anahtarları. WMI yavaş olduğu için 30 sn önbelleklenir.</summary>
    public static List<string> UsbDeviceParams()
    {
        if (usbCache != null && (DateTime.Now - usbCacheTime).TotalSeconds < 30) return usbCache;
        var res = new List<string>();
        try
        {
            using var q = new ManagementObjectSearcher("SELECT DeviceID FROM Win32_USBHub");
            foreach (ManagementObject o in q.Get())
            {
                var id = o["DeviceID"]?.ToString();
                if (string.IsNullOrEmpty(id) || id.IndexOf("VID_", StringComparison.OrdinalIgnoreCase) < 0) continue;
                var path = @"SYSTEM\CurrentControlSet\Enum\" + id + @"\Device Parameters";
                if (Reg.KeyExists("HKLM", path)) res.Add(path);
            }
        }
        catch (Exception ex) { Diag.Write("Devices.UsbDeviceParams", ex); }
        usbCache = res; usbCacheTime = DateTime.Now;
        return res;
    }

    // ── TCP genel ayarları (netsh) ──
    // Değerler PowerShell'den okunur: çıktısı Windows dilinden bağımsızdır (netsh'in çıktısı Türkçe/İngilizce değişir).

    public record TcpSetting(string Key, string Title, string NetshFormat);

    /// <summary>NetshFormat içindeki {0} yerine enabled/disabled gibi değer yazılır.</summary>
    public static readonly TcpSetting[] TcpSettings =
    {
        new("rsc", "Receive Segment Coalescing (RSC)", "int tcp set global rsc={0}"),
        new("ecn", "ECN", "int tcp set global ecncapability={0}"),
        new("ts", "TCP timestamps", "int tcp set global timestamps={0}"),
        new("heur", "TCP scaling heuristics", "int tcp set heuristics {0}"),
    };

    /// <summary>TCP genel ayarlarının şu anki değerleri (küçük harf: enabled, disabled, default…). Okunamazsa boş sözlük.</summary>
    public static Dictionary<string, string> ReadTcpGlobals()
    {
        var d = new Dictionary<string, string>();
        var o = ProcRunner.Capture("powershell.exe",
            "-NoProfile -NonInteractive -Command \"$t = Get-NetTCPSetting -SettingName Internet; $o = Get-NetOffloadGlobalSetting; " +
            "'rsc=' + $o.ReceiveSegmentCoalescing; 'ecn=' + $t.EcnCapability; 'ts=' + $t.Timestamps; 'heur=' + $t.ScalingHeuristics\"", 30000);
        foreach (var line in o.Split('\n'))
        {
            var m = Regex.Match(line.Trim(), @"^(rsc|ecn|ts|heur)=([A-Za-z]+)$");
            if (m.Success) d[m.Groups[1].Value] = m.Groups[2].Value.ToLowerInvariant();
        }
        return d;
    }

    public static bool TcpGlobalsDisabled()
    {
        var d = ReadTcpGlobals();
        return TcpSettings.All(s => d.TryGetValue(s.Key, out var v) && v == "disabled");
    }

    public static void DisableTcpGlobals(string group)
    {
        var d = ReadTcpGlobals();
        if (d.Count < TcpSettings.Length) throw new Exception(L.T("TCP ayarları okunamadı."));
        foreach (var s in TcpSettings)
        {
            var cur = d[s.Key];
            if (cur == "disabled") continue;
            Backup.RecordCommand(group, "netsh " + s.Key, "netsh.exe", string.Format(s.NetshFormat, cur));
            var (code, outp) = ProcRunner.Exec("netsh.exe", string.Format(s.NetshFormat, "disabled"));
            if (code != 0) throw new Exception(s.Title + ": " + outp.Trim());
        }
    }
}
