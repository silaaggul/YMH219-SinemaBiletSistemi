using CineSeat.Domain.Entities;
using CineSeat.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace CineSeat.Infrastructure.Persistence;

public static class DatabaseSeeder
{
    private const string DemoCustomerEmail = "demo.doluluk@cineseat.local";
    private const string FallbackTrailerUrl = "https://www.youtube.com/watch?v=Way9Dexny3w";

    private static readonly Dictionary<string, string> DefaultTrailerUrlsByTitle = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Dune"] = "https://www.youtube.com/watch?v=Way9Dexny3w",
        ["The Dark Knight"] = "https://www.youtube.com/watch?v=EXeTwQWrcwY",
        ["Inception"] = "https://www.youtube.com/watch?v=YoHD9XEInc0",
        ["Interstellar"] = "https://www.youtube.com/watch?v=zSWdZVtXT7E",
        ["Oppenheimer"] = "https://www.youtube.com/watch?v=uYPbbksJxIg",
        ["Avatar"] = "https://www.youtube.com/watch?v=d9MyW72ELq0",
        ["Ters Yüz 2"] = "https://www.youtube.com/watch?v=LEjhY15eCx0",
        ["The Batman"] = "https://www.youtube.com/watch?v=mqqft2x_Aa4",
        ["Ayla"] = "https://www.youtube.com/watch?v=1gC-22y6V0M",
        ["G.O.R.A."] = "https://www.youtube.com/watch?v=TvR5f1f6e3E",
        ["Kış Uykusu"] = "https://www.youtube.com/watch?v=0Q0oX4uX7uM",
        ["Örümcek-Adam"] = "https://www.youtube.com/watch?v=cqGjhVJWtEg",
        ["La La Land"] = "https://www.youtube.com/watch?v=0pdqf4P9MB8",
        ["1 Erkeği 10 Günde Nasıl Kaybedersin"] = "https://www.youtube.com/watch?v=2ZMGk_YlCDg"
    };

    public static async Task SeedAsync(
        CineSeatDbContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (await context.Halls.AnyAsync(cancellationToken) || await context.Films.AnyAsync(cancellationToken))
        {
            await EnsureFilmTrailersAsync(context, cancellationToken);
            return;
        }

        // 1. Salonlar (Her biri otomatik olarak 60 koltuklu: A-D Standard, E-F VIP)
        Hall hall1Imax = Hall.Create(
            name: "Salon 1 - IMAX Laser",
            format: "IMAX Laser",
            priceMultiplier: 1.35m,
            description: "Çift lazer projeksiyon ve dev perdeyle üst düzey IMAX sinema deneyimi.");

        Hall hall2Dolby = Hall.Create(
            name: "Salon 2 - Dolby Atmos",
            format: "Dolby Atmos",
            priceMultiplier: 1.20m,
            description: "360 derece çevresel Dolby Atmos ses sistemi ile kristal netliğinde akustik.");

        Hall hall3GoldVip = Hall.Create(
            name: "Salon 3 - Gold Class VIP",
            format: "Gold Class VIP",
            priceMultiplier: 1.40m,
            description: "Geniş deri koltuklar ve özel salon konforuyla ayrıcalıklı gösterim.");

        Hall hall4Imax3D = Hall.Create(
            name: "Salon 4 - 3D IMAX",
            format: "3D IMAX",
            priceMultiplier: 1.30m,
            description: "Yüksek parlaklıklı 3D IMAX görüntü teknolojisi.");

        Hall hall5Classic = Hall.Create(
            name: "Salon 5 - Klasik & Aile",
            format: "Klasik & Aile",
            priceMultiplier: 1.00m,
            description: "Aile ve klasik gösterimler için sıcak ve konforlu salon.");

        await context.Halls.AddRangeAsync(
            new[] { hall1Imax, hall2Dolby, hall3GoldVip, hall4Imax3D, hall5Classic },
            cancellationToken);

        // 2. Ekran görüntülerindeki popüler filmler
        Film dune = Film.Create(
            title: "Dune",
            subtitle: "Part Two",
            description: "Paul Atreides, ailesini yok edenlere karşı intikam yolculuğunda Chani ve Fremenlerle birleşir.",
            genres: "Bilim Kurgu / Epik",
            director: "Denis Villeneuve",
            cast: "Timothée Chalamet, Zendaya, Rebecca Ferguson, Javier Bardem",
            releaseYear: 2024,
            durationMinutes: 166,
            imdbRating: 8.5m,
            posterPath: "Assets/Posters/dune-part-two.jpg",
            trailerUrl: "https://www.youtube.com/watch?v=Way9Dexny3w",
            isFeatured: true);

        Film darkKnight = Film.Create(
            title: "The Dark Knight",
            description: "Batman, Gotham şehrini kaosa sürükleyen Joker'e karşı en zorlu sınavını verir.",
            genres: "Aksiyon / Suç / Dram",
            director: "Christopher Nolan",
            cast: "Christian Bale, Heath Ledger, Aaron Eckhart, Gary Oldman",
            releaseYear: 2008,
            durationMinutes: 152,
            imdbRating: 9.0m,
            posterPath: "Assets/Posters/the-dark-knight.jpg",
            trailerUrl: "https://www.youtube.com/watch?v=EXeTwQWrcwY",
            isFeatured: true);

        Film inception = Film.Create(
            title: "Inception",
            description: "Rüyaların derinliklerinden sır çalan bir hırsız, bu kez bir fikri zihne yerleştirmek zorundadır.",
            genres: "Bilim Kurgu / Gerilim",
            director: "Christopher Nolan",
            cast: "Leonardo DiCaprio, Joseph Gordon-Levitt, Elliot Page, Tom Hardy",
            releaseYear: 2010,
            durationMinutes: 148,
            imdbRating: 8.8m,
            posterPath: "Assets/Posters/inception.jpg",
            trailerUrl: "https://www.youtube.com/watch?v=YoHD9XEInc0",
            isFeatured: true);

        Film interstellar = Film.Create(
            title: "Interstellar",
            description: "İnsanlığın Dünya'daki yaşamının sonuna yaklaşılırken bir grup kâşif, solucan deliğinden geçerek yıldızlararası yeni bir yuva aramaya çıkar.",
            genres: "Bilim Kurgu / Dram",
            director: "Christopher Nolan",
            cast: "Matthew McConaughey, Anne Hathaway, Jessica Chastain, Michael Caine",
            releaseYear: 2014,
            durationMinutes: 169,
            imdbRating: 8.7m,
            posterPath: "Assets/Posters/interstellar.jpg",
            trailerUrl: "https://www.youtube.com/watch?v=zSWdZVtXT7E",
            isFeatured: true);

        Film oppenheimer = Film.Create(
            title: "Oppenheimer",
            description: "Amerikalı teorik fizikçi J. Robert Oppenheimer'ın dünyayı değiştiren Manhattan Projesi'ndeki rolü.",
            genres: "Biyografi / Tarih / Dram",
            director: "Christopher Nolan",
            cast: "Cillian Murphy, Emily Blunt, Matt Damon, Robert Downey Jr.",
            releaseYear: 2023,
            durationMinutes: 180,
            imdbRating: 8.3m,
            posterPath: "Assets/Posters/oppenheimer.jpg",
            trailerUrl: "https://www.youtube.com/watch?v=uYPbbksJxIg",
            isFeatured: true);

        Film avatar = Film.Create(
            title: "Avatar",
            subtitle: "The Way of Water",
            description: "Jake Sully ve Neytiri, Pandora'nın okyanus kabileleriyle birlikte ailelerini korumak için mücadele eder.",
            genres: "Bilim Kurgu / Macera",
            director: "James Cameron",
            cast: "Sam Worthington, Zoe Saldaña, Sigourney Weaver, Stephen Lang",
            releaseYear: 2022,
            durationMinutes: 192,
            imdbRating: 7.6m,
            posterPath: "Assets/Posters/avatar-way-of-water.jpg",
            trailerUrl: "https://www.youtube.com/watch?v=d9MyW72ELq0",
            isFeatured: true);

        Film insideOut2 = Film.Create(
            title: "Ters Yüz 2",
            subtitle: "Inside Out 2",
            description: "Ergenlik çağına giren Riley'nin zihnindeki kontrol merkezine Kaygı, Gıpta, Bıkkınlık ve Utanç gibi yeni duygular katılır.",
            genres: "Animasyon / Aile / Komedi",
            director: "Kelsey Mann",
            cast: "Amy Poehler, Maya Hawke, Kensington Tallman, Phyllis Smith",
            releaseYear: 2024,
            durationMinutes: 96,
            imdbRating: 7.6m,
            posterPath: "Assets/Posters/inside-out-2.jpg",
            trailerUrl: "https://www.youtube.com/watch?v=LEjhY15eCx0",
            isFeatured: false);

        Film theBatman = Film.Create(
            title: "The Batman",
            description: "Gotham'daki yozlaşmayı araştıran Batman, Riddler'ın bıraktığı ipuçlarının peşine düşer.",
            genres: "Suç / Gizem / Aksiyon",
            director: "Matt Reeves",
            cast: "Robert Pattinson, Zoë Kravitz, Jeffrey Wright, Colin Farrell",
            releaseYear: 2022,
            durationMinutes: 176,
            imdbRating: 7.8m,
            posterPath: "Assets/Posters/the-batman.jpg",
            trailerUrl: "https://www.youtube.com/watch?v=mqqft2x_Aa4",
            isFeatured: false);

        Film ayla = Film.Create(
            title: "Ayla",
            description: "Kore Savaşı sırasında bulduğu küçük kız çocuğuna sahip çıkan Astsubay Süleyman Dilbirliği'nin gerçek hikâyesi.",
            genres: "Türk Filmi / Dram / Tarih",
            director: "Can Ulkay",
            cast: "Çetin Tekindor, İsmail Hacıoğlu, Kim Seol, Lee Kyung-jin",
            releaseYear: 2017,
            durationMinutes: 125,
            imdbRating: 8.3m,
            posterPath: "Assets/Posters/ayla.jpg",
            trailerUrl: DefaultTrailerUrlsByTitle["Ayla"],
            isFeatured: false);

        Film gora = Film.Create(
            title: "G.O.R.A.",
            description: "Uzaylılar tarafından kaçırılan halı satıcısı Arif, G.O.R.A. gezegeninden kurtulmak için akıl almaz bir maceraya atılır.",
            genres: "Türk Filmi / Komedi / Bilim Kurgu",
            director: "Ömer Faruk Sorak",
            cast: "Cem Yılmaz, Rasim Öztekin, Özkan Uğur, Ozan Güven",
            releaseYear: 2004,
            durationMinutes: 127,
            imdbRating: 8.0m,
            posterPath: "Assets/Posters/gora.jpg",
            trailerUrl: DefaultTrailerUrlsByTitle["G.O.R.A."],
            isFeatured: false);

        Film kisUykusu = Film.Create(
            title: "Kış Uykusu",
            description: "Kapadokya'da küçük bir otel işleten eski oyuncu Aydın'ın eşi ve kız kardeşiyle derin yüzleşmeleri.",
            genres: "Türk Filmi / Dram",
            director: "Nuri Bilge Ceylan",
            cast: "Haluk Bilginer, Melisa Sözen, Demet Akbağ, Nejat İşler",
            releaseYear: 2014,
            durationMinutes: 196,
            imdbRating: 8.0m,
            posterPath: "Assets/Posters/kis-uykusu.jpg",
            trailerUrl: DefaultTrailerUrlsByTitle["Kış Uykusu"],
            isFeatured: false);

        Film spiderMan = Film.Create(
            title: "Örümcek-Adam",
            subtitle: "Örümcek Evrenine Geçiş",
            description: "Miles Morales, çoklu evrenin dört bir yanından Örümcek İnsanlarla güçlerini birleştirir.",
            genres: "Animasyon / Aksiyon / Macera",
            director: "Joaquim Dos Santos",
            cast: "Shameik Moore, Hailee Steinfeld, Oscar Isaac, Jake Johnson",
            releaseYear: 2023,
            durationMinutes: 140,
            imdbRating: 8.6m,
            posterPath: "Assets/Posters/spider-man-across-spider-verse.jpg",
            trailerUrl: DefaultTrailerUrlsByTitle["Örümcek-Adam"],
            isFeatured: false);

        Film laLaLand = Film.Create(
            title: "La La Land",
            description: "Los Angeles'ta hayallerinin peşinden koşan bir caz piyanisti ile genç bir oyuncunun müzik dolu aşk hikâyesi.",
            genres: "Müzikal / Romantik / Dram",
            director: "Damien Chazelle",
            cast: "Ryan Gosling, Emma Stone, John Legend, Rosemarie DeWitt",
            releaseYear: 2016,
            durationMinutes: 128,
            imdbRating: 8.0m,
            posterPath: "Assets/Posters/la-la-land.jpg",
            trailerUrl: DefaultTrailerUrlsByTitle["La La Land"],
            isFeatured: false);

        Film howToLose = Film.Create(
            title: "1 Erkeği 10 Günde Nasıl Kaybedersin",
            subtitle: "How to Lose a Guy in 10 Days",
            description: "Bir dergi yazarı ile bir reklamcı, birbirlerinden habersiz girdikleri iddialar yüzünden eğlenceli bir aşk oyununa başlar.",
            genres: "Romantik / Komedi",
            director: "Donald Petrie",
            cast: "Kate Hudson, Matthew McConaughey, Kathryn Hahn, Adam Goldberg",
            releaseYear: 2003,
            durationMinutes: 116,
            imdbRating: 6.5m,
            posterPath: "Assets/Posters/how-to-lose-a-guy.jpg",
            trailerUrl: DefaultTrailerUrlsByTitle["1 Erkeği 10 Günde Nasıl Kaybedersin"],
            isFeatured: true);

        Film[] films =
        {
            dune, darkKnight, inception, interstellar, oppenheimer, avatar,
            insideOut2, theBatman, ayla, gora, kisUykusu, spiderMan, laLaLand, howToLose
        };

        await context.Films.AddRangeAsync(films, cancellationToken);

        // 3. Her film için örnek seanslar (referans görsellerdeki saat ve fiyat yapısına uyumlu)
        DateTime baseDate = DateTime.Today.AddDays(1);
        var screenings = new List<Screening>();

        AddDailyScreenings(screenings, dune, hall1Imax, baseDate, 160m, 215m, (13, 0), (17, 15), (21, 0));
        AddDailyScreenings(screenings, darkKnight, hall2Dolby, baseDate, 150m, 210m, (14, 0), (18, 15), (21, 30));
        AddDailyScreenings(screenings, inception, hall3GoldVip, baseDate, 160m, 220m, (13, 30), (17, 0), (20, 45));
        AddDailyScreenings(screenings, interstellar, hall1Imax, baseDate, 163m, 215m, (14, 30), (18, 0), (21, 15));
        AddDailyScreenings(screenings, oppenheimer, hall2Dolby, baseDate, 150m, 210m, (12, 45), (16, 30), (20, 15));
        AddDailyScreenings(screenings, avatar, hall4Imax3D, baseDate, 155m, 210m, (13, 15), (17, 30), (21, 0));
        AddDailyScreenings(screenings, insideOut2, hall5Classic, baseDate, 130m, 200m, (12, 30), (15, 0), (17, 45));
        AddDailyScreenings(screenings, theBatman, hall3GoldVip, baseDate, 160m, 220m, (15, 30), (19, 0), (22, 0));
        AddDailyScreenings(screenings, ayla, hall5Classic, baseDate, 130m, 200m, (13, 0), (16, 15), (19, 30));
        AddDailyScreenings(screenings, gora, hall5Classic, baseDate, 130m, 200m, (14, 0), (17, 0), (20, 0));
        AddDailyScreenings(screenings, kisUykusu, hall3GoldVip, baseDate, 150m, 210m, (14, 15), (18, 30));
        AddDailyScreenings(screenings, spiderMan, hall4Imax3D, baseDate, 150m, 205m, (12, 15), (15, 45), (19, 15));
        AddDailyScreenings(screenings, laLaLand, hall3GoldVip, baseDate, 150m, 210m, (15, 0), (18, 45), (21, 30));
        AddDailyScreenings(screenings, howToLose, hall5Classic, baseDate, 130m, 200m, (13, 45), (16, 45), (19, 45));

        await context.Screenings.AddRangeAsync(screenings, cancellationToken);
        await context.SaveChangesAsync(cancellationToken);
    }

    private static void AddDailyScreenings(
        List<Screening> target,
        Film film,
        Hall hall,
        DateTime date,
        decimal baseStandardPrice,
        decimal baseVipPrice,
        params (int Hour, int Minute)[] times)
    {
        foreach ((int hour, int minute) in times)
        {
            DateTime startTime = date.AddHours(hour).AddMinutes(minute);
            target.Add(Screening.Create(film, hall, startTime, baseStandardPrice, baseVipPrice));
        }
    }

    /// <summary>
    /// Farklı seanslara deterministik ve gerçekçi yoğunlukta örnek dolu koltuk kayıtları ekler.
    /// Akşam ve IMAX/VIP seansları daha yoğun, sabah/erken seanslar daha boş olacak şekilde dağıtılır.
    /// İdempotenttir; demo müşteri zaten varsa tekrar kayıt üretmez.
    /// </summary>
    public static async Task SeedSampleBookingsAsync(
        CineSeatDbContext context,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(context);

        bool alreadySeeded = await context.Customers
            .AnyAsync(c => c.Email == DemoCustomerEmail, cancellationToken);
        if (alreadySeeded)
        {
            return;
        }

        List<Screening> screenings = await context.Screenings
            .AsSplitQuery()
            .Include(s => s.Film)
            .Include(s => s.Hall)
                .ThenInclude(h => h!.Seats)
            .Include(s => s.Tickets)
                .ThenInclude(t => t.Seat)
            .OrderBy(s => s.Id)
            .ToListAsync(cancellationToken);

        if (screenings.Count == 0)
        {
            return;
        }

        Customer demoCustomer = Customer.Create(
            fullName: "CineSeat Demo İzleyici",
            email: DemoCustomerEmail,
            phoneNumber: "05000000000",
            isStudent: false);

        await context.Customers.AddAsync(demoCustomer, cancellationToken);

        var seededTickets = new List<Ticket>();

        foreach (Screening screening in screenings)
        {
            if (screening.Hall is null || screening.Hall.Seats.Count == 0)
            {
                continue;
            }

            IReadOnlyList<string> seatCodes = SelectDeterministicBookedSeatCodes(screening);
            int seatIndex = 0;

            foreach (string seatCode in seatCodes)
            {
                Seat? seat = screening.Hall.Seats.FirstOrDefault(s =>
                    string.Equals(s.SeatCode, seatCode, StringComparison.OrdinalIgnoreCase));

                if (seat is null || screening.IsSeatBooked(seat))
                {
                    continue;
                }

                TicketType ticketType = (seatIndex % 4 == 0) ? TicketType.Student : TicketType.Standard;
                Ticket ticket = screening.BookSeat(demoCustomer, seat, ticketType);
                ticket.MarkAsPaid();
                seededTickets.Add(ticket);
                seatIndex++;
            }
        }

        if (seededTickets.Count > 0)
        {
            await context.Tickets.AddRangeAsync(seededTickets, cancellationToken);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    private static IReadOnlyList<string> SelectDeterministicBookedSeatCodes(Screening screening)
    {
        string filmTitle = screening.Film?.Title ?? string.Empty;
        string hallName = screening.Hall?.Name ?? string.Empty;
        int hour = screening.StartTime.Hour;
        int minute = screening.StartTime.Minute;

        // Referans ekran görüntüsündeki "Ters Yüz 2" 12:30 seansı (12 dolu -> 48 boş koltuk)
        if (string.Equals(filmTitle, "Ters Yüz 2", StringComparison.OrdinalIgnoreCase)
            && hour == 12
            && minute == 30)
        {
            return new[]
            {
                "A6", "A10",
                "B2", "B5",
                "C4", "C6", "C7", "C10",
                "D8",
                "E1", "E4", "E7"
            };
        }

        int seed = ComputeStableHash($"{filmTitle}|{hallName}|{hour:D2}:{minute:D2}");
        var random = new Random(seed);

        // Saat dilimine göre taban doluluk (sabah daha boş, akşam daha dolu)
        int baseCount = hour switch
        {
            < 15 => random.Next(9, 15),
            < 19 => random.Next(16, 24),
            _ => random.Next(25, 34)
        };

        // IMAX / Gold Class VIP ve Dolby Atmos salonları için ek yoğunluk
        int hallBonus = 0;
        if (screening.HallPriceMultiplier >= 1.30m
            || hallName.Contains("IMAX", StringComparison.OrdinalIgnoreCase)
            || hallName.Contains("VIP", StringComparison.OrdinalIgnoreCase))
        {
            hallBonus = random.Next(5, 9);
        }
        else if (screening.HallPriceMultiplier >= 1.20m)
        {
            hallBonus = random.Next(2, 5);
        }

        int targetCount = Math.Clamp(baseCount + hallBonus, 8, 44);

        // Orta sıralar ve orta sütunlar gerçek sinema alışkanlığına göre hafifçe daha yüksek ağırlıklı
        List<Seat> weightedPool = screening.Hall!.Seats
            .OrderBy(seat =>
            {
                int rowWeight = seat.RowLabel is "C" or "D" or "E" ? 0 : (seat.RowLabel is "B" or "F" ? 1 : 2);
                int colDistance = Math.Abs((seat.SeatNumber * 2) - 11);
                double score = (rowWeight * 0.22) + (colDistance * 0.04) + random.NextDouble();
                return score;
            })
            .ToList();

        return weightedPool
            .Take(targetCount)
            .Select(s => s.SeatCode)
            .ToList();
    }

    private static async Task EnsureFilmTrailersAsync(
        CineSeatDbContext context,
        CancellationToken cancellationToken)
    {
        List<Film> films = await context.Films.ToListAsync(cancellationToken);
        bool updated = false;

        foreach (Film film in films)
        {
            if (!string.IsNullOrWhiteSpace(film.TrailerUrl))
            {
                continue;
            }

            string trailerUrl = DefaultTrailerUrlsByTitle.TryGetValue(film.Title.Trim(), out string? mapped)
                ? mapped
                : FallbackTrailerUrl;

            film.UpdateDetails(
                title: film.Title,
                description: film.Description,
                genres: film.Genres,
                director: film.Director,
                cast: film.Cast,
                releaseYear: film.ReleaseYear,
                durationMinutes: film.DurationMinutes,
                imdbRating: film.ImdbRating,
                subtitle: film.Subtitle,
                posterPath: film.PosterPath,
                trailerUrl: trailerUrl,
                isFeatured: film.IsFeatured);

            updated = true;
        }

        if (updated)
        {
            await context.SaveChangesAsync(cancellationToken);
        }
    }

    private static int ComputeStableHash(string value)
    {
        unchecked
        {
            uint hash = 2166136261u;
            foreach (char c in value)
            {
                hash ^= c;
                hash *= 16777619u;
            }

            return (int)(hash & 0x7FFFFFFFu);
        }
    }
}
