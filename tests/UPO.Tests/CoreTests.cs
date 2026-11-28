using System.Security.Cryptography;
using System.Text.RegularExpressions;
using FpsAtolyesi.Core;
using Microsoft.Win32;
using Xunit;

namespace UPO.Tests;

/// <summary>Testler yedek/durum dosyalarını geçici bir klasöre yazar ve kayıt defterinde yalnızca HKCU\Software\UPO-Test anahtarını kullanır.</summary>
public sealed class TestData : IDisposable
{
    public const string Key = @"Software\UPO-Test";
    public readonly string Dir = Path.Combine(Path.GetTempPath(), "upo-test-" + Guid.NewGuid().ToString("N"));

    public TestData()
    {
        Paths.Override = Dir;
        Backup.Load();
    }

    public void Dispose()
    {
        using (var b = Reg.Base("HKCU")) b.DeleteSubKeyTree(Key, false);
        try { Directory.Delete(Dir, true); } catch { }
    }
}

[CollectionDefinition("registry", DisableParallelization = true)]
public class RegistryCollection { }

[Collection("registry")]
public class BackupTests : IDisposable
{
    readonly TestData data = new();
    public void Dispose() => data.Dispose();

    static object Raw(string name)
    {
        using var b = Reg.Base("HKCU");
        using var k = b.OpenSubKey(TestData.Key);
        return k?.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
    }

    [Theory]
    [InlineData(RegistryValueKind.DWord)]
    [InlineData(RegistryValueKind.QWord)]
    [InlineData(RegistryValueKind.String)]
    [InlineData(RegistryValueKind.ExpandString)]
    [InlineData(RegistryValueKind.Binary)]
    [InlineData(RegistryValueKind.MultiString)]
    public void Var_olan_deger_geri_alininca_aynen_doner(RegistryValueKind kind)
    {
        object orig = kind switch
        {
            RegistryValueKind.DWord => 7,
            RegistryValueKind.QWord => 1L << 40,
            RegistryValueKind.String => "eski",
            RegistryValueKind.ExpandString => "%SystemRoot%\\x",
            RegistryValueKind.Binary => new byte[] { 1, 2, 3 },
            _ => new[] { "a", "b" },
        };
        Reg.RawSet("HKCU", TestData.Key, "V", orig, kind);
        Reg.Set("t", "HKCU", TestData.Key, "V", 99, RegistryValueKind.DWord);
        Assert.Equal(99, Raw("V"));

        var (ok, fail) = Backup.Restore(e => e.Group == "t");
        Assert.Equal((1, 0), (ok, fail));
        Assert.Equal(orig, Raw("V"));
        Assert.Empty(Backup.Entries);
    }

    [Fact]
    public void Olmayan_deger_geri_alininca_silinir()
    {
        Reg.Set("t", "HKCU", TestData.Key, "Yeni", 1, RegistryValueKind.DWord);
        Assert.NotNull(Raw("Yeni"));
        Backup.Restore(e => e.Group == "t");
        Assert.Null(Raw("Yeni"));
    }

    [Fact]
    public void Ayni_deger_iki_kez_yazilinca_ilk_orijinal_korunur()
    {
        Reg.RawSet("HKCU", TestData.Key, "V", 1, RegistryValueKind.DWord);
        Reg.Set("t", "HKCU", TestData.Key, "V", 2, RegistryValueKind.DWord);
        Reg.Set("t", "HKCU", TestData.Key, "V", 3, RegistryValueKind.DWord);
        Assert.Single(Backup.Entries);
        Backup.Restore(e => e.Group == "t");
        Assert.Equal(1, Raw("V"));
    }

    [Fact]
    public void Yedek_dosyasi_yeniden_yuklenince_kayitlar_korunur()
    {
        Reg.Set("t", "HKCU", TestData.Key, "V", 5, RegistryValueKind.DWord);
        Backup.Load();
        Assert.Single(Backup.Entries);
        Backup.Restore(e => e.Group == "t");
        Assert.Null(Raw("V"));
    }

    [Fact]
    public void Disa_ve_ice_aktarma_kayitlari_tasir()
    {
        Reg.Set("t", "HKCU", TestData.Key, "A", 1, RegistryValueKind.DWord);
        Reg.Set("t", "HKCU", TestData.Key, "B", 2, RegistryValueKind.DWord);
        var f = Path.Combine(data.Dir, "x.upobackup");
        Assert.Equal(2, Backup.Export(f));
        var (add, skip, _) = Backup.Import(f);
        Assert.Equal((0, 2), (add, skip));   // zaten var olanlar atlanır
        Backup.Restore(_ => true);
        Assert.Equal((2, 0), (Backup.Import(f).added, 0));
        Backup.Restore(_ => true);
    }

    [Fact]
    public void UPO_disi_dosya_ice_aktarilmaz()
    {
        var f = Path.Combine(data.Dir, "yabanci.upobackup");
        File.WriteAllText(f, "{\"App\":\"Baska\",\"Entries\":[]}");
        Assert.ThrowsAny<Exception>(() => Backup.Import(f));
    }

    [Fact]
    public void Komutla_geri_alma_calisir_ve_hata_sayilir()
    {
        Backup.RecordCommand("c", "iyi", "cmd.exe", "/c exit 0");
        Backup.RecordCommand("c", "iyi", "cmd.exe", "/c exit 5");   // aynı anahtar: ilk kayıt korunur
        Backup.RecordCommand("c", "kotu", "cmd.exe", "/c exit 1");
        Assert.Equal(2, Backup.Entries.Count);
        var (ok, fail) = Backup.Restore(e => e.Group == "c");
        Assert.Equal((1, 1), (ok, fail));
        Assert.Single(Backup.Entries);   // başarısız olan yedekte kalır
    }

    [Fact]
    public void RegOp_IsSet_tur_karsilastirmasi()
    {
        Reg.RawSet("HKCU", TestData.Key, "D", 0x26, RegistryValueKind.DWord);
        Reg.RawSet("HKCU", TestData.Key, "S", "High", RegistryValueKind.String);
        Reg.RawSet("HKCU", TestData.Key, "B", new byte[] { 0x90, 0x12 }, RegistryValueKind.Binary);
        Reg.RawSet("HKCU", TestData.Key, "F", unchecked((int)0xFFFFFFFF), RegistryValueKind.DWord);
        Assert.True(new RegOp("HKCU", TestData.Key, "D", 0x26).IsSet());
        Assert.False(new RegOp("HKCU", TestData.Key, "D", 0x24).IsSet());
        Assert.True(new RegOp("HKCU", TestData.Key, "S", "high", RegistryValueKind.String).IsSet());
        Assert.True(new RegOp("HKCU", TestData.Key, "B", new byte[] { 0x90, 0x12 }, RegistryValueKind.Binary).IsSet());
        Assert.False(new RegOp("HKCU", TestData.Key, "B", new byte[] { 0x90, 0x13 }, RegistryValueKind.Binary).IsSet());
        Assert.True(new RegOp("HKCU", TestData.Key, "F", unchecked((int)0xFFFFFFFF)).IsSet());
        Assert.False(new RegOp("HKCU", TestData.Key, "Yok", 1).IsSet());
        Assert.True(new RegOp("HKCU", TestData.Key, "Yok", 1, missingOk: true).IsSet());
    }
}

[Collection("registry")]
public class ResetCheckTests : IDisposable
{
    readonly TestData data = new();
    public void Dispose() => data.Dispose();

    static Tweak T(string id, string name) => new() { Id = id, Title = id, Desc = id, Cat = "x", Ops = { new RegOp("HKCU", TestData.Key, name, 1) } };

    [Fact]
    public void Onceden_uygulanmis_ve_simdi_degismis_ayar_bulunur()
    {
        var a = T("a", "A"); var b = T("b", "B");
        Reg.RawSet("HKCU", TestData.Key, "A", 1, RegistryValueKind.DWord);
        Reg.RawSet("HKCU", TestData.Key, "B", 1, RegistryValueKind.DWord);
        var applied = ResetCheck.AppliedNow(new[] { a, b }, new[] { "a", "b" });
        Assert.Equal(new[] { "a", "b" }, applied);

        Reg.RawSet("HKCU", TestData.Key, "A", 0, RegistryValueKind.DWord);   // "Windows güncellemesi" A'yı sıfırladı
        var found = ResetCheck.Find(new[] { a, b }, new[] { "a", "b" }, new List<string>(), applied);
        Assert.Equal(new[] { "a" }, found.Select(t => t.Id));
    }

    [Fact]
    public void Ilk_kontrolde_hicbir_sey_sorulmaz() =>
        Assert.Empty(ResetCheck.Find(new[] { T("a", "A") }, new[] { "a" }, new List<string>(), null));

    [Fact]
    public void Daha_once_uygulanmamis_gorunen_ayar_sifirlanmis_sayilmaz()
    {
        // Ör. yeni sürüm ayarın tanımını genişletti: yedekte var ama hiç "uygulanmış" görünmedi.
        var found = ResetCheck.Find(new[] { T("a", "A") }, new[] { "a" }, new List<string>(), new List<string>());
        Assert.Empty(found);
    }

    [Fact]
    public void Geri_alinmis_veya_dokunulmaz_ayar_sorulmaz()
    {
        var a = T("a", "A");
        Assert.Empty(ResetCheck.Find(new[] { a }, Array.Empty<string>(), new List<string>(), new List<string> { "a" }));   // yedekte yok (geri alındı)
        Assert.Empty(ResetCheck.Find(new[] { a }, new[] { "a" }, new List<string> { "a" }, new List<string> { "a" }));     // dokunulmaz listesinde
    }

    [Fact]
    public void Imza_siradan_bagimsiz_ve_surume_bagli()
    {
        Assert.Equal(ResetCheck.Signature(new[] { T("b", "B"), T("a", "A") }, "1.1"), ResetCheck.Signature(new[] { T("a", "A"), T("b", "B") }, "1.1"));
        Assert.NotEqual(ResetCheck.Signature(new[] { T("a", "A") }, "1.1"), ResetCheck.Signature(new[] { T("a", "A") }, "1.2"));
    }

    [Fact]
    public void Windows_derlemesi_okunur() => Assert.Matches(@"^\d+\.\d+$", ResetCheck.WindowsBuild());
}

public class UpdateManifestTests
{
    static UpdateManifest Sample() => new()
    {
        Version = "1.6.0", Setup = "UPO-Setup-1.6.0.exe", Sha256 = new string('a', 64), Size = 1234, Published = "2026-11-28",
        NotesTr = "• not", NotesEn = "• note",
    };

    [Theory]
    [InlineData("1.6.0", "1.5.1", true)]
    [InlineData("1.5.10", "1.5.9", true)]
    [InlineData("1.5.1", "1.5.1", false)]
    [InlineData("1.5.0", "1.5.1", false)]
    [InlineData("abc", "1.5.1", false)]
    public void IsNewer(string cand, string cur, bool expected) => Assert.Equal(expected, UpdateManifest.IsNewer(cand, cur));

    [Theory]
    [InlineData("UPO-Setup-1.6.0.exe", true)]
    [InlineData("..\\evil.exe", false)]
    [InlineData("UPO-Setup-1.6.0.exe\\..\\x.exe", false)]
    [InlineData("baska.exe", false)]
    public void Dosya_adi_dogrulamasi(string setup, bool ok)
    {
        var m = Sample(); m.Setup = setup;
        Assert.Equal(ok, m.IsWellFormed());
    }

    [Fact]
    public void Imza_dogrulanir_ve_degisiklik_yakalanir()
    {
        using var ec = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var pub = Convert.ToBase64String(ec.ExportSubjectPublicKeyInfo());
        var m = Sample();
        m.SignWith(ec.ExportPkcs8PrivateKeyPem());
        Assert.True(UpdateManifest.Parse(m.ToJson()).Verify(new[] { pub }));

        var tampered = UpdateManifest.Parse(m.ToJson()); tampered.Size++;
        Assert.False(tampered.Verify(new[] { pub }));
        var notes = UpdateManifest.Parse(m.ToJson()); notes.NotesTr = "kötü not";
        Assert.False(notes.Verify(new[] { pub }));

        using var other = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        Assert.False(m.Verify(new[] { Convert.ToBase64String(other.ExportSubjectPublicKeyInfo()) }));
    }

    [Fact]
    public void Gercek_v151_bildirimi_gomulu_anahtarla_dogrulanir()
    {
        // GitHub'da yayınlanan upo-update.json (v1.5.1)
        var json = "{\"Version\":\"1.5.1\",\"Setup\":\"UPO-Setup-1.5.1.exe\",\"Sha256\":\"6fa8404216918928d6873afff715c6cf69fbba990bb044c9442729c7651ef389\",\"Published\":\"2026-11-04\"," +
                   "\"NotesTr\":\"\\u2022 \\u00DCst \\u00E7ubukta tam s\\u00FCr\\u00FCm numaras\\u0131 g\\u00F6steriliyor (\\u00F6r. v1.5.1)\\n\\u2022 G\\u00FCncellemeden sonraki ilk a\\u00E7\\u0131l\\u0131\\u015Fta \\u0022UPO g\\u00FCncellendi\\u0022 bilgisi veriliyor\\n\\u2022 K\\u00FC\\u00E7\\u00FCk d\\u00FCzeltmeler\"," +
                   "\"NotesEn\":\"\\u2022 The top bar shows the full version number (e.g. v1.5.1)\\n\\u2022 UPO tells you it was updated on the first launch after an update\\n\\u2022 Minor fixes\"," +
                   "\"Sig\":\"5/k87KvFaFQBiGTldFOglAeoe2vCmF\\u002B79IS2KrYN33G3QFjnf3SBHw0sg8VCwxJI1S09mTsVIAmxhRCQTJfMCw==\",\"Size\":60388281}";
        var key = "MFkwEwYHKoZIzj0CAQYIKoZIzj0DAQcDQgAECCkWEk8imw73HVlfDWFxY48WKpA4j4H+OUuLB1HFrQ2hR8tiTWdcwngN0hSQEssmwwOdQfjP1Stnv/qY4W6FAQ==";
        var m = UpdateManifest.Parse(json);
        Assert.True(m.IsWellFormed());
        Assert.True(m.Verify(new[] { key }));
    }
}

public class CatalogTests
{
    [Fact]
    public void Ayar_kimlikleri_benzersiz() =>
        Assert.Equal(Tweaks.All.Count, Tweaks.All.Select(t => t.Id).Distinct().Count());

    [Fact]
    public void Deneysel_ayarlar_profillerde_yok_ve_skora_katilmaz()
    {
        foreach (var t in Tweaks.All.Where(t => t.Experimental))
        {
            Assert.False(t.Balanced, t.Id);
            Assert.False(t.Competitive, t.Id);
            Assert.False(t.Scored, t.Id);
        }
    }

    [Fact]
    public void Her_ayarin_baslik_aciklama_ve_kategorisi_var()
    {
        foreach (var t in Tweaks.All)
        {
            Assert.False(string.IsNullOrWhiteSpace(t.Title), t.Id);
            Assert.False(string.IsNullOrWhiteSpace(t.Desc), t.Id);
            Assert.False(string.IsNullOrWhiteSpace(t.Cat), t.Id);
            Assert.True(t.CheckFn != null || t.Ops.Count > 0 || t.OpsFn != null, t.Id + ": kontrol yöntemi yok");
            Assert.True(t.ApplyFn != null || t.Ops.Count > 0 || t.OpsFn != null, t.Id + ": uygulama yöntemi yok");
        }
    }

    [Fact]
    public void Ayni_kayit_degeri_iki_ayarda_kullanilmaz()
    {
        // Aynı değeri iki ayar yazarsa yedek yalnızca ilkine kaydedilir; ikincisini geri almak hiçbir şey yapmaz.
        var seen = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var t in Tweaks.All)
            foreach (var o in t.Ops)
            {
                var k = $"{o.Hive}\\{o.Path}\\{o.Name}";
                Assert.False(seen.TryGetValue(k, out var other), $"{k}: {other} ve {t.Id}");
                seen[k] = t.Id;
            }
    }
}

public class TranslationTests
{
    static string SourceRoot()
    {
        var d = new DirectoryInfo(AppContext.BaseDirectory);
        while (d != null && !File.Exists(Path.Combine(d.FullName, "FpsAtolyesi.csproj"))) d = d.Parent;
        return d?.FullName ?? throw new Exception("kaynak klasörü bulunamadı");
    }

    [Fact]
    public void Arayuz_metinlerinin_hepsinin_Ingilizcesi_var()
    {
        var root = SourceRoot();
        var files = new[] { "Core", "Pages", "UI" }.SelectMany(d => Directory.GetFiles(Path.Combine(root, d), "*.cs"))
            .Append(Path.Combine(root, "Program.cs")).Where(f => !f.EndsWith("Lang.En.cs") && !f.EndsWith("SelfTest.cs"));
        // L.T("...") ve L.F("...", ...) içindeki C# metin değişmezleri (normal ve @"..." biçimi)
        var rx = new Regex(@"L\.[TF]\(\s*(?:@""((?:[^""]|"""")*)""|""((?:[^""\\]|\\.)*)"")");
        var missing = new List<string>();
        var dictField = typeof(L).GetField("Dict", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
        var dict = (Dictionary<string, string>)dictField.GetValue(null);
        foreach (var f in files)
            foreach (Match m in rx.Matches(File.ReadAllText(f)))
            {
                var s = m.Groups[1].Success ? m.Groups[1].Value.Replace("\"\"", "\"") : Regex.Unescape(m.Groups[2].Value);
                if (!dict.ContainsKey(s)) missing.Add($"{Path.GetFileName(f)}: {s}");
            }
        Assert.True(missing.Count == 0, "İngilizcesi eksik metinler:\n" + string.Join("\n", missing.Distinct()));
    }
}

public class DeviceTests
{
    [Fact]
    public void TCP_genel_ayarlari_okunabilir()
    {
        var d = Devices.ReadTcpGlobals();
        Assert.Equal(Devices.TcpSettings.Length, d.Count);
        Assert.All(d.Values, v => Assert.Matches("^[a-z]+$", v));
    }

    [Fact]
    public void Aktif_TCP_arayuzu_bulunur() => Assert.NotEmpty(Devices.ActiveTcpInterfaces());
}
