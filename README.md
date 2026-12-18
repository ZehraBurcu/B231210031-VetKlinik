# 🐾 VetKlinik – Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | |
|---|---|
| **Ders** | Web Programlama |
| **Öğrenci No** | b231210031 |
| **Ad Soyad** | Zehra BURCU |
| **Grup / Şube** | 1.B |
| **GitHub** | _https://github.com/ZehraBurcu/B231210031-VetKlinik_ |

Birden fazla kliniğin hizmet, hekim ve çalışma saatlerini yöneten; hayvan sahiplerinin boş saatlerden
randevu aldığı, hekimlerin randevuları onaylayıp muayene ve aşı kaydı girdiği bir ASP.NET Core MVC uygulaması.
Aynı iş kuralları **web sitesi (MVC)**, **REST API** ve **MCP sunucusu** üzerinden ortak bir servis katmanıyla sunulur.

---

## İçindekiler

1. [Kullanılan teknolojiler](#1-kullanılan-teknolojiler)
2. [Kurulum ve çalıştırma](#2-kurulum-ve-çalıştırma)
3. [Roller ve neler yapabildikleri](#3-roller-ve-neler-yapabildikleri)
4. [Mimari](#4-mimari)
5. [ER diyagramı](#5-er-diyagramı)
6. [İş kuralları ve tasarım kararları](#6-iş-kuralları-ve-tasarım-kararları)
7. [Güvenlik](#7-güvenlik)
8. [REST API](#8-rest-api)
9. [MCP sunucusu](#9-mcp-sunucusu)
10. [Ekran görüntüleri](#10-ekran-görüntüleri)
11. [Proje yapısı](#11-proje-yapısı)

---

## 1. Kullanılan teknolojiler

| Alan | Teknoloji |
|---|---|
| Çatı | ASP.NET Core MVC (.NET 10) |
| Veritabanı | SQL Server LocalDB, **Entity Framework Core 10 (Code First + Migrations)** |
| Sorgular | LINQ (filtreleme, `GroupBy`/`Sum` ile rapor; sorgular SQL'e çevrilir) |
| Kimlik | ASP.NET Core Identity (roller: Admin, Veteriner, Uye) + kendi yazdığımız **API anahtarı** doğrulayıcısı |
| Arayüz | Razor View, **Bootstrap 5**, **jQuery** (AJAX ile boş saat getirme, aşı tarihi hesaplama), istemci + sunucu doğrulaması |
| API | ASP.NET Core Web API (`[ApiController]`, DTO, doğru HTTP durum kodları) |
| MCP | `ModelContextProtocol.AspNetCore` (HTTP üzerinden, API anahtarıyla korunan araçlar) |

---

## 2. Kurulum ve çalıştırma

**Gerekenler:** .NET 10 SDK 10.0.405 veya üstü, SQL Server LocalDB (Visual Studio ile gelir).

```powershell
git clone https://github.com/ZehraBurcu/B231210031-VetKlinik
cd B231210031-VetKlinik
dotnet run
```

- İlk çalıştırmada uygulama **migration'ları kendisi uygular** (`Database.MigrateAsync`), rolleri ve admin hesabını oluşturur (`Data/BaslangicVerisi.cs`).
- Adres: <http://localhost:5195>
- Elle migration uygulamak isterseniz: `dotnet tool restore` ve `dotnet ef database update`

**Bağlantı dizesi ve gizli bilgiler:** Veritabanına Windows kimlik doğrulamasıyla (`Trusted_Connection=True`)
bağlanılır; depoda **hiçbir veritabanı parolası veya API anahtarı yoktur.** API anahtarları kullanıcılar tarafından
uygulama içinden üretilir ve veritabanında yalnızca SHA-256 özetleri saklanır (bkz. [Güvenlik](#7-güvenlik)).

### Hazır hesap

| Rol | E-posta | Şifre |
|---|---|---|
| Admin | `b231210031@sakarya.edu.tr` | `sau` |

Veteriner hesaplarını admin panelinden admin açar; üyeler **Üye Ol** sayfasından kendileri kaydolur.

---

## 3. Roller ve neler yapabildikleri

| Rol | Yapabildikleri |
|---|---|
| **Ziyaretçi** | Ana sayfada klinikleri, hizmetleri, süre ve fiyatları görür; üye olur. |
| **Üye** (hayvan sahibi) | Hayvan ekler/düzenler/kaldırır ve **fotoğrafını yükler**, aşı geçmişini, muayene notlarını ve **Aşı Takvimi** sayfasında tüm hayvanlarının sıradaki dozlarını görür, klinik → hizmet → hekim → gün → boş saat seçerek randevu alır, onay bekleyen randevusunun **saatini değiştirir**, randevusunu iptal eder, ret nedenini görür, API anahtarı oluşturur. |
| **Veteriner** | Kendi takvimini görür, randevuları onaylar/reddeder (ret nedeni zorunlu), hasta kaydı açar, kendi takvimine doğrudan onaylı randevu verir, aşı kaydı girer, muayene notu yazar. |
| **Admin** | Klinik, hizmet kataloğu, kliniğe özel süre/ücret, veteriner (hesabıyla birlikte), uzmanlık, çalışma saati, kapalı gün, hayvan türü ve aşı kataloğu yönetimi; tüm randevuları onaylama/reddetme; özet sayıları ve **ciro raporu**. |

---

## 4. Mimari

Üç "kapı" (MVC, REST API, MCP) **aynı servis katmanını** çağırır. İş kuralları ve "kim neyi görebilir"
kontrolü yalnızca serviste yazılıdır; controller'lar ve MCP araçları sadece girdiyi alır, servisi çağırır ve
sonucu kendi biçiminde (HTML / JSON / MCP cevabı) döndürür.

```mermaid
flowchart LR
    T[Tarayıcı<br/>çerez ile giriş] --> MVC[MVC Controller'lar<br/>+ Razor View]
    P[Postman / curl<br/>X-Api-Anahtari] --> API[REST API<br/>/api/...]
    C[Claude vb. MCP istemcisi<br/>X-Api-Anahtari] --> MCP[MCP sunucusu<br/>/mcp]

    MVC --> IS[IstekSahibiService<br/>kim, hangi rol?]
    API --> IS
    MCP --> IS

    IS --> S[Servis katmanı<br/>HayvanService, RandevuAlmaService,<br/>MusaitlikService, AsiTakipService,<br/>RandevuOnayService, MuayeneService, RaporService ...]
    S --> DB[(SQL Server<br/>EF Core)]
```

**Önemli parçalar**

- **`IstekSahibi`**: İsteği yapan kişinin kullanıcı Id'si, rolü ve (hekimse) veteriner Id'si. Her servis metodu bunu alır ve sahiplik kontrolünü kendisi yapar.
- **`IslemSonucu` / `IslemSonucu<T>`**: Servisler hata için istisna fırlatmak yerine `BasariliMi`, `HataMesaji`, `BulunamadiMi` içeren bir sonuç döndürür. MVC bunu ekranda mesaja, API `400/404`'e, MCP araç hatasına çevirir.
- **Areas/Admin**: Admin sayfaları ayrı bir alanda, ortak `[Authorize(Roles = "Admin")]` temel controller'ıyla.

---

## 5. ER diyagramı

```mermaid
erDiagram
    Kullanici ||--o{ Hayvan : "sahibi"
    Kullanici ||--o| Veteriner : "hekim hesabı"
    Kullanici ||--o{ ApiAnahtari : "sahibi"

    Klinik ||--o{ Veteriner : "çalışır"
    Klinik ||--o{ KlinikHizmet : "verir"
    Hizmet ||--o{ KlinikHizmet : "kliniklerde"
    Uzmanlik |o--o{ Hizmet : "gerektirir"
    Veteriner }o--o{ Uzmanlik : "sahiptir"

    Klinik ||--o{ CalismaSaati : "açık saatler"
    Veteriner ||--o{ CalismaSaati : "mesai"
    Klinik ||--o{ KapaliGun : "tatil"
    Veteriner ||--o{ KapaliGun : "izin"

    Tur ||--o{ Hayvan : "türü"
    Asi }o--o{ Tur : "uygulanır"
    Hayvan ||--o{ AsiKaydi : "aşıları"
    Asi ||--o{ AsiKaydi : "kayıtları"
    Veteriner |o--o{ AsiKaydi : "uyguladı"

    Hayvan ||--o{ Randevu : "randevuları"
    Veteriner ||--o{ Randevu : "takvimi"
    KlinikHizmet ||--o{ Randevu : "hizmeti"
    Randevu ||--o{ RandevuDurumGecmisi : "geçmiş"
    Randevu ||--o| MuayeneNotu : "sonuç"

    Kullanici {
        string Id PK
        string Ad
        string Soyad
        string Email
    }
    Klinik {
        int Id PK
        string Ad
        string Adres
        string Telefon
        bool AktifMi
    }
    Hizmet {
        int Id PK
        string Ad
        string Aciklama
        int GerekenUzmanlikId FK
        bool AktifMi
    }
    KlinikHizmet {
        int Id PK
        int KlinikId FK
        int HizmetId FK
        int SureDakika
        decimal Ucret
        bool AktifMi
    }
    Uzmanlik {
        int Id PK
        string Ad
        bool AktifMi
    }
    Veteriner {
        int Id PK
        string KullaniciId FK
        int KlinikId FK
        bool AktifMi
    }
    CalismaSaati {
        int Id PK
        int KlinikId FK
        int VeterinerId FK
        int Gun
        time Baslangic
        time Bitis
    }
    KapaliGun {
        int Id PK
        int KlinikId FK
        int VeterinerId FK
        date BaslangicTarihi
        date BitisTarihi
        string Aciklama
    }
    Tur {
        int Id PK
        string Ad
        bool AktifMi
    }
    Hayvan {
        int Id PK
        string SahipId FK
        int TurId FK
        string Ad
        string Irk
        date DogumTarihi
        decimal Kilo
        bool AktifMi
    }
    Asi {
        int Id PK
        string Ad
        int TekrarAraligiGun
        bool AktifMi
    }
    AsiKaydi {
        int Id PK
        int HayvanId FK
        int AsiId FK
        int VeterinerId FK
        date YapildigiTarih
        date SonrakiDozTarihi
    }
    Randevu {
        int Id PK
        int HayvanId FK
        int VeterinerId FK
        int KlinikHizmetId FK
        datetime Baslangic
        datetime Bitis
        decimal Ucret
        string Durum
    }
    RandevuDurumGecmisi {
        int Id PK
        int RandevuId FK
        string EskiDurum
        string YeniDurum
        string DegistirenKullaniciId FK
        datetime Tarih
        string Aciklama
    }
    MuayeneNotu {
        int Id PK
        int RandevuId FK
        string Bulgular
        string Teshis
        string Tedavi
        decimal OlculenKilo
    }
    ApiAnahtari {
        int Id PK
        string KullaniciId FK
        string Ad
        string Ozet
        string Onek
        bool IptalEdildiMi
    }
```

**Notlar**

- `CalismaSaati` ve `KapaliGun` tek tablodur: satır ya bir kliniğe (`KlinikId`) ya da bir hekime (`VeterinerId`) aittir (ikisinden biri dolu olmak zorunda, model doğrulamasıyla kontrol edilir).
- `Hizmet` ortak katalogdur ("Aşı", "Muayene"); kliniğe göre değişen **süre ve ücret** `KlinikHizmet` tablosundadır.
- Silme davranışı `Restrict`'tir (zincirleme silme yok); kayıtlar **pasif yapılır** (`AktifMi = false`).
- Enum'lar (randevu durumu) veritabanında metin olarak saklanır.

---

## 6. İş kuralları ve tasarım kararları

### Müsaitlik (boş saat hesabı) – `MusaitlikService`

1. Seçilen gün için **klinik açık saatleri ∩ hekimin mesai saatleri** kesişimi alınır.
   _Örnek: Klinik Pzt 09:00–12:00 / 13:00–18:00, hekim Pzt 10:00–17:00 → 10:00–12:00 ve 13:00–17:00._
2. Kesişim aralıklarında **15 dakikada bir** aday saat üretilir; `başlangıç + hizmet süresi` aralığa sığmalıdır.
3. Klinik ya da hekim o gün **kapalıysa** (tatil/izin) liste boştur.
4. Geçmiş saatler ve **Bekliyor/Onaylandı** randevularla çakışan saatler çıkarılır. Çakışma formülü:
   `yeniBaşlangıç < mevcutBitiş && yeniBitiş > mevcutBaşlangıç` (hizmet süresi hesaba katılır).
5. Randevu en fazla **30 gün** sonrası için alınabilir. Hizmet bir uzmanlık gerektiriyorsa sadece o uzmanlığa sahip hekimler listelenir.

**Hekim çalışma saati kuralı:** Hekimin girilen aralığı, kliniğin o günkü **açılış–kapanış** sınırı içinde olmalıdır (ör. klinik 09:00–12:00 / 13:00–18:00 ise hekim 09:00–18:00 girebilir). Öğle arası gibi boşluklar ayrıca girilmez: 1. adımdaki kesişim sayesinde 12:00–13:00 arasına zaten randevu verilmez. Klinik o gün hiç açık değilse hekim saati eklenemez.

### Randevu oluşturma – `RandevuAlmaService`

- Hayvan sahipliği, saatin hâlâ boş olması ve aynı hayvanın o saatte başka randevusu olmaması kontrol edilir.
- Kontrol + kayıt **Serializable transaction** içindedir: aynı saate aynı anda gelen iki istekten yalnızca biri başarılı olur (test edildi).
- **Ücret ve bitiş saati randevuya kopyalanır.** Klinik fiyatı sonradan değişse bile eski randevular ve ciro raporu değişmez.
- Üyenin randevusu **Bekliyor** başlar; hekimin kendi takvimine verdiği randevu doğrudan **Onaylandı** başlar.

### Randevu saatini değiştirme (CRUD'daki güncelleme) – `RandevuAlmaService.GuncelleAsync`

- Sadece randevunun **sahibi**, sadece **Bekliyor** durumdaki **ileri tarihli** randevunun gün/saatini değiştirebilir. Hayvan, hizmet ve hekim aynı kalır.
- Onaylanmış randevu değiştirilemez (hekimin onayı anlamsızlaşırdı); sahibi iptal edip yeni randevu alır.
- Oluşturmadaki kontrollerin **aynısı** kullanılır (boş saat, aynı hayvanın çakışan randevusu, Serializable transaction). Tek fark: randevunun **kendi eski yeri dolu sayılmaz** (`haricRandevuId`), böylece 11:15'teki 20 dakikalık randevu 11:30'a kaydırılabilir.
- Değişiklik durum geçmişine yazılır: _"Saat değiştirildi: 21.12.2026 11:15 → 21.12.2026 11:30"_. Hekim bunu takviminde görür.

### Randevu durumları – `RandevuOnayService`

```mermaid
stateDiagram-v2
    [*] --> Bekliyor : üye randevu alır
    [*] --> Onaylandi : hekim randevu verir
    Bekliyor --> Onaylandi : hekim / admin onaylar
    Bekliyor --> Reddedildi : ret nedeni zorunlu
    Bekliyor --> IptalEdildi
    Onaylandi --> Tamamlandi : muayene notu yazılınca
    Onaylandi --> IptalEdildi
    Reddedildi --> [*]
    IptalEdildi --> [*]
    Tamamlandi --> [*]
```

- İzin verilmeyen geçişler tek bir tabloda (`IzinliGecisler`) tanımlıdır; her geçiş **kim, ne zaman, neden** bilgisiyle `RandevuDurumGecmisi` tablosuna yazılır. Üye, ret/iptal nedenini kendi randevu listesinde görür.
- Randevuyu **o randevunun hekimi** (veya admin) onaylar/reddeder.

### Kaldırma (pasif yapma) ve otomatik iptal

Klinik, hekim, hizmet ya da hayvan kaldırıldığında veya kliniğe/hekime kapalı gün eklendiğinde:

1. İşlemi yapan (admin ya da hayvanın sahibi) önce **"X ileri tarihli randevu iptal edilecek"** onay ekranını görür.
2. Kayıt silinmez, **pasif yapılır**; geçmiş randevular ve raporlar korunur.
3. Etkilenen ileri tarihli randevular **İptal edildi** olur, neden geçmişe yazılır (ör. _"Diş Taşı Temizliği" hizmeti artık verilmiyor._).
4. Hepsi tek `SaveChanges` (tek veritabanı işlemi) ile kaydedilir: ya hepsi olur ya hiçbiri.

Kaldırılan hekimin hesabı ayrıca **kilitlenir** ve güvenlik damgası yenilenir; açık oturumları ve API anahtarları da çalışmaz.

### Hayvan, aşı ve muayene

- Hayvanı **üye** kendisi ya da **hekim** "hasta kaydı" ile ekler. Hekim sadece siteye **önceden üye olmuş** bir sahibin e-postasıyla kayıt açabilir; kayıttan sonra doğrudan "Randevu Ver" sayfasına yönlendirilir.
- Hekim, sadece kendi kliniğinde randevusu olan hayvanları görür.
- **Hayvan fotoğrafı:** Sadece sahibi, hayvanın detay sayfasından yükler/değiştirir. JPG, PNG veya WEBP, en fazla 2 MB. Dosya `wwwroot/uploads/hayvanlar/` altına **rastgele (Guid) adla** kaydedilir; kullanıcının verdiği dosya adı kullanılmaz. Yeni fotoğraf yüklenince eskisi diskten silinir. Yüklenen dosyalar `.gitignore` ile depoya alınmaz.
- **Aşı Takvimi sayfası** (`/AsiTakvimi`): Üyenin bütün hayvanlarının sıradaki dozları tarih sırasıyla, gecikti / yaklaşıyor / planlı olarak listelenir; geciken aşının yanında "Randevu al" düğmesi vardır. Sayfa, MCP'deki `asi_takvimi` aracıyla **aynı servis metodunu** (`AsiTakipService.AsiTakvimiAsync`) kullanır: site ve yapay zekâ asistanı aynı sonucu görür.
- **Aşı kaydını sadece hekim girer.** Aşı kataloğunda her aşının uygulandığı türler ve tekrar aralığı vardır; sonraki doz tarihi otomatik hesaplanır (jQuery ile formda da gösterilir). Türe uygun olmayan aşı, gelecekteki tarih ve "sonraki doz < yapılış" sunucuda reddedilir.
- Aşı uyarıları her aşının **en son** kaydına göre verilir (gecikti / 30 gün içinde yaklaşıyor); yenilenmiş eski doz "yenilendi" olarak gösterilir.
- **Muayene notu** onaylı randevuya, randevu gününden itibaren, sadece o randevunun hekimi tarafından yazılır. Kaydedilince randevu **Tamamlandı** olur ve ölçülen kilo hayvanın kilosuna işlenir (tek işlemde). Not sonradan değiştirilemez.

### Rapor – `RaporService`

Admin Özet sayfası: aktif klinik/hekim/üye sayısı, onay bekleyen ve bugünkü randevular, tarih aralığına göre
**klinik + hizmet bazında ciro**. Ciroya sadece **Tamamlandı** randevular ve randevuya **kopyalanmış** ücret girer;
hesap `GroupBy` + `Sum` ile tek SQL sorgusunda yapılır.

---

## 7. Güvenlik

| Konu | Uygulama |
|---|---|
| Başkasının verisi | Tüm sorgular `IstekSahibi`'ne göre filtrelenir. Adresteki/istekteki Id değiştirilse bile başkasının kaydı **404 "bulunamadı"** döner (403 değil: kaydın var olduğu bile belli edilmez). |
| Yetki | Sayfalar ve uç noktalar `[Authorize(Roles = ...)]` ile korunur; rol dışı istek **403** alır. |
| CSRF | Tüm formlar `[ValidateAntiForgeryToken]` kullanır. API ve MCP çerezi kabul etmez, sadece `X-Api-Anahtari` başlığını kabul eder. |
| API anahtarı | Kullanıcı "API Anahtarlarım" sayfasından üretir (`vk_` + 64 karakter rastgele). Anahtar **sadece bir kez** gösterilir; veritabanında yalnızca **SHA-256 özeti** tutulur. İptal edilebilir, son kullanım zamanı görünür, kişi başı en fazla 5 aktif anahtar. Kilitli hesabın anahtarı çalışmaz. |
| Dosya yükleme | Sadece resim uzantıları ve 2 MB sınırı; dosya rastgele adla kaydedilir (yol aşma / `../` hilesi mümkün değil); sadece hayvanın sahibi yükleyebilir. |
| Gizli bilgiler | Depoda veritabanı parolası veya API anahtarı yoktur (LocalDB Windows kimlik doğrulaması). |
| Doğrulama | Model doğrulama öznitelikleri + jQuery Validation (istemci) ve servis katmanındaki iş kuralı kontrolleri (sunucu). |

---

## 8. REST API

Tüm istekler `X-Api-Anahtari: <anahtar>` başlığı ister. Anahtar: siteye giriş yapın → **API Anahtarlarım** → **Anahtar oluştur**.
Cevaplar DTO'dur (entity doğrudan döndürülmez); hata gövdesi her zaman `{ "hata": "..." }` biçimindedir.

| Yöntem | Uç nokta | Açıklama | Rol |
|---|---|---|---|
| GET | `/api/hesap/ben` | Anahtarın sahibi (e-posta, rol) | Hepsi |
| GET | `/api/hayvanlar` | Görebildiği hayvanlar | Hepsi |
| GET | `/api/hayvanlar/{id}` | Tek hayvan | Hepsi |
| GET | `/api/hayvanlar/{id}/asilar` | Aşı geçmişi | Hepsi |
| GET | `/api/klinikler?hizmet=aşı` | Randevuya açık klinikler ve hizmetleri (hizmet adına göre filtre) | Hepsi |
| GET | `/api/klinikler/{id}` | Tek klinik | Hepsi |
| GET | `/api/klinik-hizmetler/{id}/hekimler` | Hizmeti verebilen hekimler | Hepsi |
| GET | `/api/musaitlik?klinikHizmetId=&gun=[&veterinerId=]` | O gün boş saati olan hekimler ve saatleri (hekim verilirse sadece o hekim) | Hepsi |
| GET | `/api/randevular?durum=&baslangic=&bitis=&hayvanId=` | Randevular (LINQ ile filtre; tüm parametreler isteğe bağlı) | Hepsi* |
| GET | `/api/randevular/{id}` | Tek randevu | Hepsi* |
| POST | `/api/randevular` | Randevu oluştur → **201** + `Location` | Üye |
| DELETE | `/api/randevular/{id}` | Randevuyu iptal et (silinmez, durumu değişir) | Üye |

\* Üye kendi hayvanlarının, hekim kendi takviminin, admin tüm randevuları görür.

**Durum kodları:** `200` başarılı · `201` oluşturuldu · `400` geçersiz istek / iş kuralı ihlali · `401` anahtar yok/geçersiz · `403` rol yetkisi yok · `404` bulunamadı (başkasının kaydı dahil)

### Örnek: boş saatleri sorup randevu almak

```powershell
$h = @{ "X-Api-Anahtari" = "vk_..." }

# 1) Boş saatler
Invoke-RestMethod "http://localhost:5195/api/musaitlik?klinikHizmetId=2&veterinerId=3&gun=2026-12-28" -Headers $h
```

```json
{ "gun": "2026-12-28", "klinikHizmetId": 2, "veterinerId": 3,
  "saatler": ["10:00", "10:15", "10:30", "10:45", "11:00", "..."] }
```

```bash
# 2) Randevu oluştur (curl)
curl -i -X POST http://localhost:5195/api/randevular \
  -H "X-Api-Anahtari: vk_..." -H "Content-Type: application/json" \
  -d '{"hayvanId":5,"klinikHizmetId":2,"veterinerId":3,"baslangic":"2026-12-28T10:00"}'
```

```http
HTTP/1.1 201 Created
Location: http://localhost:5195/api/randevular/15

{ "id": 15, "baslangic": "2026-12-28T10:00:00", "bitis": "2026-12-28T10:20:00",
  "durum": "Bekliyor", "ucret": 350.00, "hayvanId": 5, "hayvan": "Fıstık",
  "klinik": "Patiköy Veteriner Kliniği", "hizmet": "Aşı", "hekim": "Dr. Can Demir",
  "sonAciklama": "Randevu oluşturuldu." }
```

Hata örnekleri:

```json
// 400 - saat dolu
{ "hata": "Seçilen saat artık boş değil. Lütfen başka bir saat seçin." }
// 404 - başkasının hayvanı
{ "hata": "Hayvan bulunamadı." }
```

---

## 9. MCP sunucusu

Uygulama, yapay zekâ asistanlarının (ör. Claude) çağırabileceği bir **Model Context Protocol** sunucusu içerir.

- **Adres:** `http://localhost:5195/mcp` (Streamable HTTP, stateless)
- **Kimlik:** REST API ile aynı `X-Api-Anahtari` başlığı. Anahtarsız istek **401** alır.
- Araçlar MVC ve REST API ile **aynı servisleri** çağırır; anahtarın sahibi yalnızca **kendi verisini** görür.

| Araç | Tür | Açıklama | Kullandığı servis |
|---|---|---|---|
| `hayvanlarim` | okuma | Kullanıcının hayvanları (Id, ad, tür, kilo) | `HayvanService` |
| `hizmetler` | okuma | Klinik hizmetleri, süre, ücret ve hizmeti verebilen hekimler | `MusaitlikService` |
| `uygun_saatler(klinikHizmetId, tarih)` | okuma | O gün boş olan hekimler ve boş saatleri (hizmet süresi hesaba katılır) | `MusaitlikService` |
| `asi_takvimi(hayvanAdi)` | okuma | Hayvanın geçmiş aşıları ve yaklaşan dozları (gecikti / yaklaşıyor / planlı) | `AsiTakipService` |
| `randevularim` | okuma | Randevular (durum filtresiyle) | `RandevuAlmaService` |
| `randevu_olustur(...)` | **yazma** | Randevu talebi oluşturur (**Bekliyor**, hekim onaylar); uygun değilse nedenini söyler | `RandevuAlmaService` |

Örnek konuşmalar:

- _"Pamuk'un bir sonraki aşısı ne zaman?"_ → `asi_takvimi(hayvanAdi: "Pamuk")`
- _"Fıstık'a 28 Aralık sabahı aşı randevusu al"_ → `hayvanlarim` → `hizmetler` → `uygun_saatler` → `randevu_olustur`

Test için [MCP Inspector](https://github.com/modelcontextprotocol/inspector) da kullanılabilir: `npx @modelcontextprotocol/inspector` → Transport: Streamable HTTP, URL: `http://localhost:5195/mcp`, Header: `X-Api-Anahtari`.

### Bağlantı

**Claude Code:**

```powershell
claude mcp add --transport http vetklinik http://localhost:5195/mcp --header "X-Api-Anahtari: vk_..."
```

**Claude Desktop** (`claude_desktop_config.json`, [mcp-remote](https://www.npmjs.com/package/mcp-remote) köprüsüyle):

```json
{
  "mcpServers": {
    "vetklinik": {
      "command": "npx",
      "args": ["mcp-remote", "http://localhost:5195/mcp", "--header", "X-Api-Anahtari:${VK_ANAHTAR}"],
      "env": { "VK_ANAHTAR": "vk_..." }
    }
  }
}
```

**MCP Inspector ile bağlantı ve araçlar:**
![MCP Inspector](docs/ekran-goruntuleri/mcp.png)

---

## 10. Ekran görüntüleri


| Sayfa | Görsel |
|---|---|
| Ana sayfa | ![Ana sayfa](docs/ekran-goruntuleri/ana-sayfa.png) |
| Randevu al (AJAX ile boş saatler) | ![Randevu al](docs/ekran-goruntuleri/randevu-al.png) |
| Hekim takvimi (onay / ret) | ![Takvim](docs/ekran-goruntuleri/takvim.png) |
| Admin özet ve ciro raporu | ![Admin özet](docs/ekran-goruntuleri/admin-ozet.png) |
| MCP Inspector ile bağlantı ve araç çağrısı | ![MCP](docs/ekran-goruntuleri/mcp.png) |
---

## 11. Proje yapısı

```text
VetKlinik/
├── Api/                  REST API controller'ları (ApiTemelController, Hayvanlar, Klinikler, Randevular, Hesap)
├── Areas/Admin/          Admin paneli (controller + view)
├── Controllers/          Site controller'ları (Hesap, Hayvan, Randevu, Takvim, AsiKaydi, ApiAnahtari, Home)
├── Data/                 DbContext, Migrations, roller, başlangıç verisi
├── Dtos/                 API ve MCP'nin döndürdüğü DTO'lar
├── Mcp/                  MCP araçları (VetKlinikAraclari)
├── Models/               Entity sınıfları
├── Services/             İş kuralları (servis katmanı) + API anahtarı doğrulayıcısı
├── ViewModels/           Form ve sayfa modelleri
├── Views/                Razor görünümleri
└── wwwroot/              CSS, JS, Bootstrap, jQuery
```
