using System.ComponentModel;
using System.Globalization;
using ModelContextProtocol;
using ModelContextProtocol.Server;
using VetKlinik.Dtos;
using VetKlinik.Services;

namespace VetKlinik.Mcp;

// MCP sunucusunun araçları (Claude gibi bir yapay zekâ istemcisi bunları çağırır).
//
// - Her araç MVC ve REST API'nin kullandığı AYNI servisleri çağırır; iş kuralı burada YAZILMAZ.
// - Kimlik: /mcp ucu API anahtarıyla korunur. Anahtarın sahibi IstekSahibi olur, servisler
//   de sadece onun görebildiği veriyi döndürür (başkasının hayvanı -> "bulunamadı").
// - Açıklamalar (Description) yapay zekânın aracı ne zaman ve nasıl kullanacağını anlaması içindir.
// - Hata durumunda McpException fırlatılır; istemci bunu "araç hata verdi" olarak görür.
[McpServerToolType]
public class VetKlinikAraclari
{
    private readonly IHttpContextAccessor _httpContextAccessor;
    private readonly IstekSahibiService _istekSahibiService;
    private readonly HayvanService _hayvanService;
    private readonly MusaitlikService _musaitlikService;
    private readonly AsiTakipService _asiTakipService;
    private readonly RandevuAlmaService _randevuAlmaService;

    public VetKlinikAraclari(
        IHttpContextAccessor httpContextAccessor,
        IstekSahibiService istekSahibiService,
        HayvanService hayvanService,
        MusaitlikService musaitlikService,
        AsiTakipService asiTakipService,
        RandevuAlmaService randevuAlmaService)
    {
        _httpContextAccessor = httpContextAccessor;
        _istekSahibiService = istekSahibiService;
        _hayvanService = hayvanService;
        _musaitlikService = musaitlikService;
        _asiTakipService = asiTakipService;
        _randevuAlmaService = randevuAlmaService;
    }

    // İsteği yapan (API anahtarının sahibi)
    private Task<IstekSahibi> IstekSahibiAsync() =>
        _istekSahibiService.OlusturAsync(_httpContextAccessor.HttpContext!.User);

    // ---------------- OKUMA ----------------

    [McpServerTool(Name = "hayvanlarim", ReadOnly = true)]
    [Description("Kullanıcının görebildiği hayvanları (Id, ad, tür, kilo) listeler. Diğer araçlar için hayvanId buradan alınır.")]
    public async Task<List<HayvanDto>> Hayvanlarim()
    {
        var hayvanlar = await _hayvanService.ListeleAsync(await IstekSahibiAsync());
        return hayvanlar.Select(HayvanDto.Olustur).ToList();
    }

    [McpServerTool(Name = "hizmetler", ReadOnly = true)]
    [Description("Randevu alınabilen klinik hizmetlerini (klinikHizmetId, klinik, hizmet, süre, ücret) ve her hizmeti verebilen hekimleri (veterinerId) listeler.")]
    public async Task<List<object>> Hizmetler()
    {
        var sonuc = new List<object>();
        foreach (var kh in await _musaitlikService.RandevuyaAcikHizmetlerAsync())
        {
            var hekimler = await _musaitlikService.UygunHekimlerAsync(kh.Id);
            sonuc.Add(new
            {
                klinikHizmetId = kh.Id,
                klinik = kh.Klinik.Ad,
                hizmet = kh.Hizmet.Ad,
                sureDakika = kh.SureDakika,
                ucret = kh.Ucret,
                hekimler = hekimler.Select(v => new HekimDto(v.Id, $"Dr. {v.Kullanici.Ad} {v.Kullanici.Soyad}"))
            });
        }
        return sonuc;
    }

    [McpServerTool(Name = "uygun_saatler", ReadOnly = true)]
    [Description("Seçilen hizmet için o gün BOŞ olan hekimleri ve her hekimin boş başlangıç saatlerini (HH:mm) listeler. " +
                 "Hizmet süresi hesaba katılır. Randevu en fazla 30 gün sonrası için alınabilir.")]
    public async Task<List<HekiminBosSaatleri>> UygunSaatler(
        [Description("hizmetler aracından gelen klinikHizmetId")] int klinikHizmetId,
        [Description("Gün, yyyy-MM-dd biçiminde (örn. 2026-12-28)")] string tarih,
        [Description("Sadece bu hekim için (boş bırakılırsa uygun tüm hekimler)")] int? veterinerId = null)
    {
        var sonuc = await _musaitlikService.TumHekimlerinBosSaatleriAsync(klinikHizmetId, TarihCoz(tarih));
        if (!sonuc.BasariliMi)
        {
            throw new McpException(sonuc.HataMesaji!);
        }
        return sonuc.Veri!.Where(h => veterinerId == null || h.VeterinerId == veterinerId).ToList();
    }

    [McpServerTool(Name = "asi_takvimi", ReadOnly = true)]
    [Description("Evcil hayvanın GEÇMİŞ aşılarını ve YAKLAŞAN dozlarını döner (ör. \"Pamuk'un bir sonraki aşısı ne zaman?\"). " +
                 "Yaklaşan doz durumu: gecikti, yaklasiyor (30 gün içinde) veya planli.")]
    public async Task<List<object>> AsiTakvimi(
        [Description("Hayvanın adı, örn. Pamuk (boş bırakılırsa tüm hayvanlar)")] string? hayvanAdi = null)
    {
        var istekSahibi = await IstekSahibiAsync();
        var hayvanlar = await _hayvanService.ListeleAsync(istekSahibi);

        if (!string.IsNullOrWhiteSpace(hayvanAdi))
        {
            hayvanlar = hayvanlar
                .Where(h => string.Equals(h.Ad, hayvanAdi.Trim(), StringComparison.CurrentCultureIgnoreCase))
                .ToList();
            if (hayvanlar.Count == 0)
            {
                throw new McpException($"\"{hayvanAdi}\" adında bir hayvanınız bulunamadı.");
            }
        }

        var sonuc = new List<object>();
        foreach (var h in hayvanlar)
        {
            var gecmis = await _asiTakipService.HayvaninKayitlariAsync(h.Id, istekSahibi);
            sonuc.Add(new
            {
                hayvanId = h.Id,
                hayvan = h.Ad,
                gecmis = (gecmis.Veri ?? new()).Select(AsiKaydiDto.Olustur),
                yaklasan = await _asiTakipService.AsiTakvimiAsync(istekSahibi, h.Id)
            });
        }
        return sonuc;
    }

    [McpServerTool(Name = "randevularim", ReadOnly = true)]
    [Description("Kullanıcının randevularını listeler. İsteğe bağlı durum filtresi: Bekliyor, Onaylandi, Reddedildi, IptalEdildi, Tamamlandi.")]
    public async Task<List<RandevuDto>> Randevularim(
        [Description("Durum filtresi (boş = hepsi)")] string? durum = null)
    {
        Models.RandevuDurumu? filtre = null;
        if (!string.IsNullOrWhiteSpace(durum))
        {
            if (!Enum.TryParse<Models.RandevuDurumu>(durum, ignoreCase: true, out var d))
            {
                throw new McpException("Geçersiz durum. Bekliyor, Onaylandi, Reddedildi, IptalEdildi veya Tamamlandi olmalı.");
            }
            filtre = d;
        }
        var randevular = await _randevuAlmaService.AraAsync(await IstekSahibiAsync(), filtre);
        return randevular.Select(RandevuDto.Olustur).ToList();
    }

    // ---------------- YAZMA ----------------

    [McpServerTool(Name = "randevu_olustur", Destructive = false)]
    [Description("Hayvan sahibi adına randevu talebi oluşturur. Randevu 'Bekliyor' durumunda başlar, hekim onaylar. " +
                 "Saat, uygun_saatler aracının döndürdüğü saatlerden biri olmalıdır. Uygun değilse nedenini hata olarak döner.")]
    public async Task<RandevuDto> RandevuOlustur(
        [Description("hayvanlarim aracından gelen hayvanId")] int hayvanId,
        [Description("hizmetler aracından gelen klinikHizmetId")] int klinikHizmetId,
        [Description("hizmetler aracından gelen veterinerId")] int veterinerId,
        [Description("Gün, yyyy-MM-dd")] string gun,
        [Description("Saat, HH:mm (örn. 10:15)")] string saat)
    {
        if (!TimeOnly.TryParseExact(saat, "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var s))
        {
            throw new McpException("Saat HH:mm biçiminde olmalı (örn. 10:15).");
        }

        var istekSahibi = await IstekSahibiAsync();
        var sonuc = await _randevuAlmaService.OlusturAsync(
            hayvanId, klinikHizmetId, veterinerId, TarihCoz(gun).ToDateTime(s), istekSahibi);
        if (!sonuc.BasariliMi)
        {
            throw new McpException(sonuc.HataMesaji!);
        }

        var randevu = (await _randevuAlmaService.AraAsync(istekSahibi, randevuId: sonuc.Veri!.Id)).First();
        return RandevuDto.Olustur(randevu);
    }

    private static DateOnly TarihCoz(string gun)
    {
        if (!DateOnly.TryParseExact(gun, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var tarih))
        {
            throw new McpException("Gün yyyy-MM-dd biçiminde olmalı (örn. 2026-12-28).");
        }
        return tarih;
    }
}
