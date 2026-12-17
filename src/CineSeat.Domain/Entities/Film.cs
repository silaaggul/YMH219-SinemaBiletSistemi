using CineSeat.Domain.Common;
using CineSeat.Domain.Exceptions;

namespace CineSeat.Domain.Entities;

public class Film : BaseEntity
{
    private readonly List<Screening> _screenings = new();

    public string Title { get; private set; } = string.Empty;

    public string? Subtitle { get; private set; }

    public string Description { get; private set; } = string.Empty;

    public string Genres { get; private set; } = string.Empty;

    public string Director { get; private set; } = string.Empty;

    public string Cast { get; private set; } = string.Empty;

    public int ReleaseYear { get; private set; }

    public int DurationMinutes { get; private set; }

    public decimal ImdbRating { get; private set; }

    public string? PosterPath { get; private set; }

    public string? TrailerUrl { get; private set; }

    public bool IsFeatured { get; private set; }

    public IReadOnlyCollection<Screening> Screenings => _screenings.AsReadOnly();

    public string FormattedDuration
    {
        get
        {
            int hours = DurationMinutes / 60;
            int minutes = DurationMinutes % 60;
            return hours > 0 ? $"{hours} sa {minutes:00} dk" : $"{minutes} dk";
        }
    }

    protected Film()
    {
    }

    private Film(
        string title,
        string? subtitle,
        string description,
        string genres,
        string director,
        string cast,
        int releaseYear,
        int durationMinutes,
        decimal imdbRating,
        string? posterPath,
        string? trailerUrl,
        bool isFeatured)
    {
        ApplyDetails(
            title,
            subtitle,
            description,
            genres,
            director,
            cast,
            releaseYear,
            durationMinutes,
            imdbRating,
            posterPath,
            trailerUrl,
            isFeatured);
    }

    public static Film Create(
        string title,
        string description,
        string genres,
        string director,
        string cast,
        int releaseYear,
        int durationMinutes,
        decimal imdbRating,
        string? subtitle = null,
        string? posterPath = null,
        string? trailerUrl = null,
        bool isFeatured = false)
    {
        return new Film(
            title,
            subtitle,
            description,
            genres,
            director,
            cast,
            releaseYear,
            durationMinutes,
            imdbRating,
            posterPath,
            trailerUrl,
            isFeatured);
    }

    public void UpdateDetails(
        string title,
        string description,
        string genres,
        string director,
        string cast,
        int releaseYear,
        int durationMinutes,
        decimal imdbRating,
        string? subtitle = null,
        string? posterPath = null,
        string? trailerUrl = null,
        bool isFeatured = false)
    {
        ApplyDetails(
            title,
            subtitle,
            description,
            genres,
            director,
            cast,
            releaseYear,
            durationMinutes,
            imdbRating,
            posterPath,
            trailerUrl,
            isFeatured);

        MarkUpdated();
    }

    internal void AddScreening(Screening screening)
    {
        if (!_screenings.Contains(screening))
        {
            _screenings.Add(screening);
        }
    }

    private void ApplyDetails(
        string title,
        string? subtitle,
        string description,
        string genres,
        string director,
        string cast,
        int releaseYear,
        int durationMinutes,
        decimal imdbRating,
        string? posterPath,
        string? trailerUrl,
        bool isFeatured)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            throw new DomainValidationException("Film adı boş olamaz.");
        }

        if (string.IsNullOrWhiteSpace(description))
        {
            throw new DomainValidationException("Film açıklaması boş olamaz.");
        }

        if (string.IsNullOrWhiteSpace(genres))
        {
            throw new DomainValidationException("Film tür bilgisi boş olamaz.");
        }

        if (string.IsNullOrWhiteSpace(director))
        {
            throw new DomainValidationException("Yönetmen bilgisi boş olamaz.");
        }

        if (releaseYear < 1888 || releaseYear > 2100)
        {
            throw new DomainValidationException("Yapım yılı 1888 ile 2100 arasında olmalıdır.");
        }

        if (durationMinutes <= 0 || durationMinutes > 600)
        {
            throw new DomainValidationException("Film süresi 1 ile 600 dakika arasında olmalıdır.");
        }

        if (imdbRating < 0.0m || imdbRating > 10.0m)
        {
            throw new DomainValidationException("IMDb puanı 0.0 ile 10.0 arasında olmalıdır.");
        }

        Title = title.Trim();
        Subtitle = string.IsNullOrWhiteSpace(subtitle) ? null : subtitle.Trim();
        Description = description.Trim();
        Genres = genres.Trim();
        Director = director.Trim();
        Cast = string.IsNullOrWhiteSpace(cast) ? string.Empty : cast.Trim();
        ReleaseYear = releaseYear;
        DurationMinutes = durationMinutes;
        ImdbRating = Math.Round(imdbRating, 1, MidpointRounding.AwayFromZero);
        PosterPath = string.IsNullOrWhiteSpace(posterPath) ? null : posterPath.Trim();
        TrailerUrl = string.IsNullOrWhiteSpace(trailerUrl) ? null : trailerUrl.Trim();
        IsFeatured = isFeatured;
    }
}
