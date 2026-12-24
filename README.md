<div align="center">

# 🎬 CineSeat
### Sinema Bilet Satış, İnteraktif Koltuk Takip ve Yapay Zekâ Film Öneri Sistemi

[![.NET 10](https://img.shields.io/badge/.NET-10.0-512BD4?style=for-the-badge&logo=dotnet&logoColor=white)](https://dotnet.microsoft.com/)
[![C#](https://img.shields.io/badge/C%23-Modern%20OOP-239120?style=for-the-badge&logo=csharp&logoColor=white)](https://learn.microsoft.com/dotnet/csharp/)
[![DevExpress WinForms](https://img.shields.io/badge/DevExpress_WinForms-26.1.7-FF7200?style=for-the-badge)](https://www.devexpress.com/)
[![EF Core & SQLite](https://img.shields.io/badge/EF_Core-SQLite-003B57?style=for-the-badge&logo=sqlite&logoColor=white)](https://learn.microsoft.com/ef/core/)
[![AI Powered](https://img.shields.io/badge/AI_Asistan-Ollama_%26_Gemini-FACC15?style=for-the-badge&logoColor=black)](#yapay-zekâ-film-asistanı-yapılandırması)
[![xUnit Tests](https://img.shields.io/badge/Testler-xUnit-2ea44f?style=for-the-badge)](#kurulum-ve-çalıştırma)

<p align="center">
  <b>YMH219 – Nesne Tabanlı Programlama</b> dersi kapsamında Clean Architecture ve SOLID prensipleriyle geliştirilmiş;<br/>
  koyu sinema temalı, transaction korumalı ve yerel/bulut yapay zekâ destekli modern masaüstü sinema otomasyonu.
</p>

<img src="docs/screenshots/02-ters-yuz-2-detay.jpg" alt="CineSeat - Ters Yüz 2 Film Detay ve Seans Seçimi" width="96%" />

</div>

---

## ✨ Öne Çıkan Özellikler

- 🎞️ **Sinematik Koyu Tema & 3D Dönen Afiş Karuseli:** Özel GDI+ çizimli yuvarlatılmış kartlar, altın gradyan butonlar, özel sinema tipografisi ve ana sayfada etkileşimli 3D vizyon karuseli (`RotatingCarouselControl`).
- 💺 **Gerçek Zamanlı 60 Koltuklu Salon Haritası:** Her salonda **A–D Standart (40 koltuk)** ve **E–F VIP (20 koltuk)** düzeni; dolu, boş ve seçili koltukların renk kodlarıyla anlık takibi.
- 🛡️ **Çifte Satışa Karşı Çift Katmanlı Koruma:** Hem uygulama katmanında **Unit of Work (`BeginTransactionAsync` / `Commit` / `Rollback`)** hem de SQLite veritabanı seviyesinde **Filtered Unique Index (`ScreeningId + SeatId WHERE Status <> Cancelled`)** ile aynı koltuğun iki kez satılmasının kesin olarak engellenmesi.
- 🎟️ **Dinamik Salon Çarpanı & Öğrenci İndirimi:** Salon teknolojisine göre (`IMAX Laser`, `Dolby Atmos`, `Gold Class VIP`, `3D IMAX`, `Klasik & Aile`) otomatik çarpan hesabı ve **Öğrenci Biletlerinde %25 indirim** uygulaması.
- 🔐 **Kriptografik PNR & Güvenli Oturum Yönetimi:** `RandomNumberGenerator` tabanlı benzersiz `CS-XXXXXX` PNR üretimi, PNR/e-posta ile bilet sorgulama-iptal etme ve **PBKDF2-SHA256 (100.000 iterasyon + rastgele salt)** ile korunan kullanıcı hesapları.
- 🤖 **Hibrit Yapay Zekâ Film Asistanı (Gemini + Ollama):** İzleyicinin ruh haline, süre ve tür tercihine göre yalnızca veritabanındaki gerçek vizyon filmlerinden (halüsinasyon korumalı) öneri sunan **Google Gemini 2.5 Flash** ve yerel **Ollama (`qwen2.5:3b`)** entegrasyonu.
- ▶️ **Uygulama İçi 16:9 Fragman Oynatıcı:** `Microsoft.Web.WebView2` sanal HTTPS sunucusu üzerinden uygulama dışına çıkmadan YouTube fragman gösterimi ve çevrimdışı durumlar için Ken Burns sinematik afiş modu.

---

## 📸 Uygulama Ekran Görüntüleri

### 1. Ana Sayfa & 3D Vizyon Karuseli
> Gösterimdeki filmlerin 3D dönen karusel üzerinde sunulduğu ve öne çıkan yapımlara hızlı bilet geçişi sağlayan karşılama ekranı.

<p align="center">
  <img src="docs/screenshots/01-ana-sayfa.jpg" alt="CineSeat Ana Sayfa" width="95%" />
</p>

### 2. Film Detay, Fragman ve Seans Seçimi (*Ters Yüz 2 / Inside Out 2*)
> Filmin yönetmen, oyuncu kadrosu, tür, süre, IMDb puanı, salon bazlı Standart/VIP bilet fiyatları ve seans doluluklarının tek ekranda sunulduğu detay görünümü.

<p align="center">
  <img src="docs/screenshots/02-ters-yuz-2-detay.jpg" alt="Ters Yüz 2 Film Detay ve Seanslar" width="95%" />
</p>

### 3. İnteraktif Koltuk Seçimi & Ödeme Adımı
> Seans seçildiğinde yüklenen 6×10 salon haritası, sağ panelde anlık güncellenen Tam/Öğrenci tarife özeti ve interaktif **CinemaPay** kart önizlemeli ödeme ekranı.

<table>
  <tr>
    <td width="50%" align="center">
      <img src="docs/screenshots/03-ters-yuz-2-koltuk-secimi.jpg" alt="Ters Yüz 2 Koltuk Seçimi" width="100%" />
      <br /><sub><b>Salon 5 – Klasik & Aile İnteraktif Koltuk Haritası</b></sub>
    </td>
    <td width="50%" align="center">
      <img src="docs/screenshots/04-odeme-ekrani.jpg" alt="Ödeme ve Rezervasyon Tamamlama" width="100%" />
      <br /><sub><b>CinemaPay Kart Önizlemeli Güvenli Ödeme Formu</b></sub>
    </td>
  </tr>
</table>

### 4. Yapay Zekâ Film Asistanı (*Ollama `qwen2.5:3b` / Gemini*)
> Doğal Türkçe sohbet üzerinden kullanıcının isteğini analiz ederek (*"Arkadaşlarla gülmek istiyoruz, 2 saati geçmesin"*) vizyondaki en uygun filmleri uyum yüzdesiyle öneren ve doğrudan koltuk seçimine yönlendiren akıllı asistan.

<p align="center">
  <img src="docs/screenshots/05-ai-film-asistani.jpg" alt="CineSeat AI Film Asistanı" width="95%" />
</p>

---

## 🏗️ Mimari Yapı (Clean Architecture)

Proje, sorumlulukların ayrılması (**Separation of Concerns**) ve **SOLID** ilkeleri doğrultusunda **4 ana katman ve 1 birim/entegrasyon test projesi** olarak yapılandırılmıştır:

```mermaid
flowchart TD
    UI["🖥️ CineSeat.WinForms<br/>(DevExpress UI, Custom Controls, WebView2, Auth)"]
    APP["⚙️ CineSeat.Application<br/>(Services, DTOs, Repository & UnitOfWork Interfaces)"]
    INFRA["🗄️ CineSeat.Infrastructure<br/>(EF Core SQLite, Repositories, DatabaseSeeder, Gemini/Ollama AI)"]
    DOM["💎 CineSeat.Domain<br/>(Entities, Value Rules, Enums, Domain Exceptions)"]
    TEST["🧪 CineSeat.Tests<br/>(xUnit Domain, Application & SQLite Persistence Tests)"]

    UI --> APP
    UI --> INFRA
    INFRA --> APP
    APP --> DOM
    INFRA --> DOM
    TEST --> DOM
    TEST --> APP
    TEST --> INFRA
```

### Çözüm Klasör Yapısı

```text
CineSeat/
├── CineSeat.sln
├── docs/
│   └── screenshots/                  # Uygulama ekran görüntüleri
└── src/
    ├── CineSeat.Domain/              # Çekirdek varlıklar (dış kütüphane bağımlılığı yoktur)
    │   ├── Common/                   # BaseEntity, PricingRules
    │   ├── Entities/                 # Film, Hall, Seat, Screening, Customer, Ticket
    │   ├── Enums/                    # SeatCategory, TicketType, TicketStatus
    │   └── Exceptions/               # SeatAlreadyBookedException, InvalidBookingException vb.
    ├── CineSeat.Application/         # İş kuralları orkestrasyonu ve sözleşmeler
    │   ├── DTOs/                     # Veri transfer nesneleri (Record tabanlı)
    │   ├── Interfaces/               # Servis, Repository ve IUnitOfWork arayüzleri
    │   └── Services/                 # FilmService, ScreeningService, BookingService
    ├── CineSeat.Infrastructure/      # Veri erişimi ve dış servis adaptörleri
    │   ├── Persistence/              # CineSeatDbContext, DatabaseSeeder
    │   ├── Repositories/             # Generic & özel EF Core Repository'ler, UnitOfWork
    │   └── Services/                 # GeminiFilmRecommendationService, OllamaFilmRecommendationService
    ├── CineSeat.WinForms/            # Masaüstü kullanıcı arayüzü (.NET 10 Windows)
    │   ├── Assets/Posters/           # Film afiş görselleri
    │   ├── Controls/                 # Modüler ekran bileşenleri (Home, Movies, SeatSelection, AI vb.)
    │   ├── Forms/                    # MainForm, CheckoutForm, BookingConfirmationForm, TrailerModalForm
    │   ├── Services/                 # ScopedServiceRunner, UserSessionService (PBKDF2)
    │   └── Theme/                    # CineSeatTheme, FilmArtworkGenerator
    └── CineSeat.Tests/               # xUnit birim ve veritabanı kısıt testleri
```

---

## 🧩 Nesne Tabanlı Programlama (OOP) İlkeleri

| OOP / Tasarım İlkesi | Projedeki Karşılığı |
| :--- | :--- |
| **Kapsülleme (Encapsulation)** | Tüm domain varlıklarında (`Film`, `Hall`, `Screening`, `Ticket`, `Customer`) özellikler `private set` ile korunur; nesne üretimi ve durum geçişleri (`Ticket.MarkAsPaid()`, `Ticket.Cancel()`, `Screening.BookSeat()`) yalnızca doğrulamalı fabrika ve davranış metotlarıyla yapılır. |
| **Kalıtım (Inheritance)** | Varlıklar ortak kimlik ve zaman damgası davranışlarını `BaseEntity` soyut sınıfından, özel iş kuralı hataları ise (`SeatAlreadyBookedException`, `DomainValidationException`, `EntityNotFoundException`) `CineSeatException` taban sınıfından miras alır. |
| **Soyutlama (Abstraction)** | Veri erişimi ve yapay zekâ servisleri `IRepository<T>`, `IFilmRepository`, `IScreeningRepository`, `ITicketRepository`, `IUnitOfWork` ve `IFilmRecommendationService` arayüzleri arkasına soyutlanmıştır. |
| **Çok Biçimlilik (Polymorphism)** | Generic `Repository<T>` temel sınıfı üzerinden özelleşen repository implementasyonları, `Screening.BookSeat` aşırı yüklemeleri (overloading) ve `TicketType` / `SeatCategory` kombinasyonlarına göre dinamik fiyat hesaplama kuralları (`PricingRules`). |

---

## 💰 Salon Formatları ve Fiyatlandırma Modeli

Her salon oluşturulduğunda sistem otomatik olarak **6 sıra × 10 koltuk = 60 koltuk** (`A–D` Standart, `E–F` VIP) üretir. Nihai bilet fiyatı aşağıdaki kuralla hesaplanır:

$$\text{Brüt Fiyat} = \text{Koltuk Taban Fiyatı} \times \text{Salon Çarpanı}$$

$$\text{Nihai Fiyat} = \begin{cases} \text{Brüt Fiyat} & \text{(Tam Bilet)} \\ \text{Brüt Fiyat} \times 0.75 & \text{(Öğrenci Bileti – \%25 İndirim)} \end{cases}$$

| Salon Adı | Format | Fiyat Çarpanı | Kapasite |
| :--- | :--- | :---: | :---: |
| **Salon 1** | IMAX Laser | `1.35x` | 60 Koltuk (40 Standart + 20 VIP) |
| **Salon 2** | Dolby Atmos | `1.20x` | 60 Koltuk (40 Standart + 20 VIP) |
| **Salon 3** | Gold Class VIP | `1.40x` | 60 Koltuk (40 Standart + 20 VIP) |
| **Salon 4** | 3D IMAX | `1.30x` | 60 Koltuk (40 Standart + 20 VIP) |
| **Salon 5** | Klasik & Aile | `1.00x` | 60 Koltuk (40 Standart + 20 VIP) |

---

## 🚀 Kurulum ve Çalıştırma

### Gereksinimler
- **İşletim Sistemi:** Windows 10 / 11 (x64 veya ARM64)
- **SDK / Runtime:** [.NET 10 SDK](https://dotnet.microsoft.com/)
- **IDE:** Visual Studio 2026 (veya .NET 10 destekli IDE)
- **UI Kütüphanesi:** DevExpress WinForms `26.1.7` NuGet paketi

### Derleme, Test ve Başlatma

```powershell
# 1. Bağımlılıkları yükle
dotnet restore CineSeat.sln

# 2. Çözümü derle
dotnet build CineSeat.sln -c Release

# 3. Birim ve SQLite kısıt testlerini çalıştır
dotnet test CineSeat.sln

# 4. Masaüstü uygulamasını başlat
dotnet run --project src/CineSeat.WinForms/CineSeat.WinForms.csproj
```

> **Not:** Uygulama ilk kez çalıştırıldığında `%LocalAppData%\CineSeat\cineseat.db` konumunda SQLite veritabanını otomatik oluşturur; **5 salon (300 koltuk)**, **14 popüler film** ve gerçekçi seans doluluk verilerini (`DatabaseSeeder`) kendiliğinden yükler.

### Yapay Zekâ Film Asistanı Yapılandırması (İsteğe Bağlı)

AI Film Asistanı öncelikli olarak **Google Gemini API**, anahtar tanımlı değilse veya kota doluysa yerel **Ollama** sunucusunu kullanır:

```powershell
# Seçenek A: Yerel Ollama (Varsayılan model: qwen2.5:3b)
$env:OLLAMA_BASE_URL = "http://localhost:11434"
$env:OLLAMA_MODEL = "qwen2.5:3b"

# Seçenek B: Google Gemini REST API (gemini-2.5-flash)
$env:GEMINI_API_KEY = "YOUR_GEMINI_API_KEY"
```

---

## 🎓 Akademik Bilgiler

- **Üniversite / Fakülte:** Fırat Üniversitesi – Teknoloji Fakültesi, Yazılım Mühendisliği Bölümü
- **Ders:** YMH219 – Nesne Tabanlı Programlama
- **Geliştirici:** 250541020 Sıla AĞGÜL ([`@silaaggul`](https://github.com/silaaggul))
