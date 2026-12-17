# CineSeat – Sinema Bilet Satış ve Koltuk Takip Sistemi

**Ders:** Nesne Tabanlı Programlama (YMH219)  
**Geliştirici:** `silaaggul`  
**Teknolojiler:** C#, .NET 10, Windows Forms, DevExpress WinForms (26.1.7), SQLite, Entity Framework Core

---

## Proje Hakkında

**CineSeat**, sinema izleyicilerinin vizyondaki filmleri inceleyebileceği, seans saatlerini seçebileceği, salon koltuk haritası üzerinden boş **Standart** veya **VIP** koltukları ayırtabileceği, **Tam** / **Öğrenci (%25 indirimli)** tarife seçenekleriyle güvenli (transaction korumalı) biçimde bilet satın alabileceği ve satın aldığı biletleri görüntüleyebileceği modern bir Windows Forms masaüstü uygulamasıdır.

---

## Mimari Yapı

Proje, sorumlulukların ayrılması (Separation of Concerns) ve SOLID prensipleri doğrultusunda **4 katman + 1 test projesi** olarak tasarlanmıştır:

- **`CineSeat.Domain`** (`net10.0`): Çekirdek varlıklar (`Film`, `Hall`, `Seat`, `Customer`, `Screening`, `Ticket`), enum'lar ve özel domain istisnaları. Dış kütüphane bağımlılığı yoktur.
- **`CineSeat.Application`** (`net10.0`): Repository ve servis arayüzleri, polimorfik bilet fiyatlandırma stratejileri (`Tam` / `Öğrenci`), DTO'lar ve iş mantığı servisleri.
- **`CineSeat.Infrastructure`** (`net10.0`): SQLite + Entity Framework Core veritabanı bağlamı, benzersiz kısıtlar (`ScreeningId + SeatId`), `UnitOfWork` (transaction yönetimi), repository implementasyonları ve örnek veri yükleyici (`DatabaseSeeder`).
- **`CineSeat.WinForms`** (`net10.0-windows`): DevExpress WinForms tabanlı koyu sinema temalı masaüstü arayüzü.
- **`CineSeat.Tests`** (`net10.0`): xUnit birim testleri ve aynı koltuğun çifte satışını engelleyen veritabanı kısıt testleri.

---

## Kurulum ve Çalıştırma

### Gereksinimler
- Windows 11 (ARM64 veya x64)
- .NET 10 Runtime / .NET 10+ SDK
- Visual Studio Community 2026
- DevExpress WinForms 26.1.7 (yerel NuGet kaynağı aktif)

### Derleme ve Test
```powershell
dotnet restore CineSeat.sln
dotnet build CineSeat.sln
dotnet test CineSeat.sln
```

---

## Ekran Görüntüleri

Uygulama arayüzü tamamlandıkça ekran görüntüleri `docs/screenshots/` klasörüne eklenecek ve bu bölümde paylaşılacaktır.
