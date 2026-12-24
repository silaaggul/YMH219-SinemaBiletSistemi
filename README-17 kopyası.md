# CineSeat

**Sinema Bilet Satış ve Koltuk Takip Sistemi** — C# / .NET 10, Windows Forms ve DevExpress ile geliştirilmiş, katmanlı mimarili bir masaüstü uygulaması.

Fırat Üniversitesi · Teknoloji Fakültesi · Yazılım Mühendisliği · YMH219 Nesne Tabanlı Programlama dersi projesi  
Geliştiren: **Sıla Ağgül** (250541020)

![Ana sayfa](docs/screenshots/ana-sayfa.png)

## Proje Hakkında

CineSeat ile kullanıcı vizyondaki filmleri inceler, seans seçer, salon haritasından boş **Standart** veya **VIP** koltukları ayırtır ve **Tam** ya da **Öğrenci (%25 indirimli)** tarifesiyle bilet alır. Satın alma sonunda `CS-XXXXXX` biçiminde bir PNR kodu üretilir; biletler e-posta adresi veya PNR koduyla sorgulanabilir ve iptal edilebilir. Yerel ağdaki bir Ollama sunucusuyla çalışan yapay zekâ sohbeti, katalogdaki filmlerden öneri üretir.

## Özellikler

- **Film ve seans keşfi:** dönen film vitrini, film detayı, uygulama içinde fragman (WebView2), gün ve salon formatına göre seans listesi.
- **Koltuk haritası:** 6×10 düzen; A–D sıraları Standart, E–F sıraları VIP; dolu koltuklar ayrı gösterilir.
- **Güvenli satın alma:** çoklu koltuk tek transaction içinde alınır, hata olursa tamamı geri alınır. Aynı seans ve koltuğun çifte satışı hem iş kuralıyla hem veritabanındaki filtreli benzersiz indeksle engellenir.
- **Fiyatlandırma:** taban fiyat × salon çarpanı; Öğrenci tarifesinde %25 indirim. Parasal hesaplar `decimal` ile yapılır.
- **Biletlerim:** e-posta veya PNR ile sorgulama, durum rozetleri, bilet iptali (koltuk yeniden satışa açılır).
- **Üyelik:** kayıt ve giriş; parolalar PBKDF2-SHA256 (100.000 yineleme, rastgele tuz) ile saklanır.
- **AI film önerileri:** katalogla sınırlı sohbet; Ollama (varsayılan `qwen2.5:3b`), isteğe bağlı Gemini.
- **Özel arayüz çizimi:** GDI+ ile `RotatingCarouselControl`, yuvarlatılmış kırpma ve odak efektleri, canlı önizlemeli ödeme kartı.

> Ödeme adımı simülasyondur: kart alanları yalnızca biçim açısından doğrulanır, servis katmanına iletilmez ve saklanmaz.

## Mimari

Sorumluluklar dört katmana ve bir test projesine ayrılmıştır. Bağımlılıklar yalnızca içe doğrudur; `Domain` hiçbir dış kütüphaneye bağlı değildir.

```mermaid
flowchart LR
    UI["CineSeat.WinForms<br/>(net10.0-windows)"] --> APP["CineSeat.Application"]
    UI --> INF["CineSeat.Infrastructure"]
    INF --> APP
    APP --> DOM["CineSeat.Domain"]
    INF --> DOM
    TEST["CineSeat.Tests"] -.-> DOM
    TEST -.-> APP
    TEST -.-> INF
```

| Proje | Sorumluluk |
|---|---|
| `CineSeat.Domain` | Varlıklar (`Film`, `Hall`, `Seat`, `Customer`, `Screening`, `Ticket`), enum'lar, `PricingRules`, alan istisnaları |
| `CineSeat.Application` | Servis ve repository arayüzleri, DTO'lar, `BookingService`, `FilmService`, `ScreeningService` |
| `CineSeat.Infrastructure` | EF Core + SQLite bağlamı, repository'ler, `UnitOfWork`, `DatabaseSeeder`, Ollama/Gemini öneri servisleri |
| `CineSeat.WinForms` | DevExpress tabanlı arayüz, tema, özel kontroller, oturum servisi |
| `CineSeat.Tests` | xUnit birim ve entegrasyon testleri |

Uygulama ilk çalıştırmada `%LocalAppData%\CineSeat\cineseat.db` dosyasını oluşturur ve 5 salon, 14 film ile 41 örnek seans yükler.

## Kurulum ve Çalıştırma

### Gereksinimler

- Windows 11 (x64 veya ARM64)
- .NET 10 SDK
- Visual Studio 2026 (isteğe bağlı)
- DevExpress WinForms **26.1.7** — lisanslı bileşen olduğundan DevExpress NuGet kaynağının tanımlı olması gerekir
- AI önerileri için erişilebilir bir Ollama sunucusu (isteğe bağlı)

### Derleme, test ve çalıştırma

```powershell
dotnet restore CineSeat.sln
dotnet build CineSeat.sln
dotnet test CineSeat.sln
dotnet run --project src/CineSeat.WinForms
```

### Yapay zekâ önerileri (Ollama)

```powershell
# Ollama kurulu makinede
ollama pull qwen2.5:3b

# Uygulamayı çalıştıracak makinede (adresi kendi sunucunuza göre değiştirin)
$env:OLLAMA_BASE_URL = "http://10.211.55.2:11434"
$env:OLLAMA_MODEL    = "qwen2.5:3b"
dotnet run --project src/CineSeat.WinForms
```

| Değişken | Açıklama | Varsayılan |
|---|---|---|
| `OLLAMA_BASE_URL` | Ollama sunucu adresi | Kaynak kodda sabit bir yerel ağ adresi; kendi ortamınızda mutlaka tanımlayın |
| `OLLAMA_MODEL` | Kullanılacak model | `qwen2.5:3b` |
| `GEMINI_API_KEY` | Tanımlıysa önce Gemini kullanılır (ayrıca `%LocalAppData%\CineSeat\gemini.key` dosyası da okunur) | — |
| `GEMINI_MODEL` | Gemini modeli | `gemini-2.5-flash` |

Sağlayıcı sırası: Gemini anahtarı varsa Gemini, yoksa ya da hata/kota durumunda Ollama. İkisi de erişilemezse uygulama uydurma öneri üretmez, hata bildirir. Ollama başka bir makineden erişilecekse sunucunun ağa açık dinlemesi gerekir (`OLLAMA_HOST=0.0.0.0`).

## Proje Dizin Yapısı

```text
YMH219-SinemaBiletSistemi/
├── CineSeat.sln
├── docs/
│   └── screenshots/            # README görselleri
└── src/
    ├── CineSeat.Domain/
    │   ├── Common/             # BaseEntity, PricingRules
    │   ├── Entities/           # Film, Hall, Seat, Customer, Screening, Ticket
    │   ├── Enums/              # SeatCategory, TicketType, TicketStatus
    │   └── Exceptions/
    ├── CineSeat.Application/
    │   ├── DTOs/
    │   ├── Interfaces/
    │   └── Services/           # BookingService, FilmService, ScreeningService
    ├── CineSeat.Infrastructure/
    │   ├── Persistence/        # CineSeatDbContext, DatabaseSeeder
    │   ├── Repositories/       # Repository'ler, UnitOfWork
    │   └── Services/           # Ollama / Gemini öneri servisleri
    ├── CineSeat.WinForms/
    │   ├── Assets/Posters/     # Film afişleri
    │   ├── Controls/           # Görünümler ve özel kontroller
    │   ├── Forms/              # MainForm, CheckoutForm, BookingConfirmationForm, TrailerModalForm
    │   ├── Services/           # UserSessionService, ScopedServiceRunner
    │   └── Theme/              # CineSeatTheme, FilmArtworkGenerator
    └── CineSeat.Tests/
```

## Veritabanı

```mermaid
erDiagram
    FILMS ||--o{ SCREENINGS : "gösterilir"
    HALLS ||--o{ SCREENINGS : "ev sahipliği"
    HALLS ||--|{ SEATS : "içerir (60)"
    SCREENINGS ||--o{ TICKETS : "satılır"
    SEATS ||--o{ TICKETS : "ayrılır"
    CUSTOMERS ||--o{ TICKETS : "satın alır"
```

Önemli kısıtlar: `Tickets(ScreeningId, SeatId)` benzersiz ve yalnızca iptal edilmemiş biletler için geçerlidir (`Status <> Cancelled`); `PnrCode`, `Customers.Email` ve `Halls.Name` benzersizdir. Üyelik kayıtları aynı SQLite dosyasındaki `UserAccounts` tablosunda tutulur.

## Testler

`dotnet test CineSeat.sln` ile 20 test çalışır: alan kuralları (koltuk düzeni, fiyat ve indirim, PNR biçimi), uygulama servisleri (satın alma, geri alma, iptal) ve gerçek SQLite üzerinde çifte satış engeli.

## Ekran Görüntüleri

| | |
|---|---|
| ![Ana sayfa](docs/screenshots/ana-sayfa.png)<br>**Ana sayfa** | ![Koltuk seçimi](docs/screenshots/koltuk-secimi.png)<br>**Koltuk seçimi** |
| ![Ödeme ekranı](docs/screenshots/odeme-ekrani.png)<br>**Ödeme ekranı** | ![AI öneriler](docs/screenshots/ai-oneriler.png)<br>**AI öneriler** |

## Bilinen Sınırlamalar

- Ödeme simüle edilir; gerçek bir ödeme sağlayıcısı entegre değildir.
- Film, salon ve seans yönetimi için arayüz yoktur; veri `DatabaseSeeder` ile gelir.
- Şema `EnsureCreated` ile oluşturulur (EF migration kullanılmaz).
- PDF bilet çıktısı ve kurulum paketi (setup) henüz bulunmamaktadır.

## Lisans

Bu proje ders çalışması olarak hazırlanmıştır. Film afişleri ve fragman bağlantıları ilgili hak sahiplerine aittir.
