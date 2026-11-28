namespace FpsAtolyesi.Core;

/// <summary>
/// UPO'nun uyguladığı ayarlardan sonradan sıfırlananları bulur. Büyük Windows güncellemeleri bazı ayarları
/// varsayılana döndürebilir; UPO açılışta bunu fark edip tekrar uygulamayı önerir.
/// "Sıfırlanmış" = son kontrolde uygulanmış görünüyordu, yedekte kaydı hâlâ var, ama şimdi uygulanmamış.
/// (Yalnızca "yedekte var ama uygulanmamış" yeterli değil: UPO sürümü bir ayarın tanımını genişletince
/// o ayar sıfırlanmamış olduğu hâlde eksik görünürdü.)
/// </summary>
public static class ResetCheck
{
    /// <summary>Windows derleme numarası, ör. "19044.5011" (CurrentBuild.UBR).</summary>
    public static string WindowsBuild()
    {
        const string cv = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
        var b = Reg.Get("HKLM", cv, "CurrentBuild") as string ?? "?";
        var ubr = Reg.Get("HKLM", cv, "UBR");
        return ubr != null ? $"{b}.{Convert.ToInt32(ubr)}" : b;
    }

    /// <summary>Şu an uygulanmış görünen ve yedekte kaydı olan ayarların kimlikleri.</summary>
    public static List<string> AppliedNow(IEnumerable<Tweak> all, IEnumerable<string> backupGroups)
    {
        var groups = new HashSet<string>(backupGroups);
        return all.Where(t => groups.Contains(t.Id) && t.Supported && t.IsApplied()).Select(t => t.Id).ToList();
    }

    /// <summary>Önceden uygulanmış, yedekte hâlâ kaydı olan, "dokunulmaz" olmayan ve artık uygulanmamış ayarlar.</summary>
    public static List<Tweak> Find(IEnumerable<Tweak> all, IEnumerable<string> backupGroups, ICollection<string> neverTouch, ICollection<string> previouslyApplied)
    {
        if (previouslyApplied == null) return new();
        var groups = new HashSet<string>(backupGroups);
        return all.Where(t => previouslyApplied.Contains(t.Id) && groups.Contains(t.Id) && !neverTouch.Contains(t.Id)
                              && t.Supported && !t.IsApplied()).ToList();
    }

    static IEnumerable<string> Groups() => Backup.Groups().Select(g => g.Key);

    public static List<Tweak> Find() => Find(Tweaks.All, Groups(), Settings.S.NeverTouch, State.Data.AppliedTweaks);

    /// <summary>Uygulanmış ayarların listesini günceller (açılış kontrolünden ve Tek Tık uygulamasından sonra).</summary>
    public static void Remember(IEnumerable<string> alsoKeep = null)
    {
        State.Data.AppliedTweaks = AppliedNow(Tweaks.All, Groups()).Union(alsoKeep ?? Enumerable.Empty<string>()).ToList();
        State.Save();
    }

    /// <summary>Aynı liste aynı Windows sürümünde daha önce reddedildiyse tekrar sorulmaz.</summary>
    public static string Signature(IEnumerable<Tweak> list, string build) => build + "|" + string.Join(",", list.Select(t => t.Id).OrderBy(x => x));

    /// <summary>Tekrar uygularken kullanılacak profil: ayarlar en son hangi profille uygulandıysa o.</summary>
    public static Profile ProfileFor() => State.Data.LastProfile ?? Settings.S.DefaultProfile;
}
