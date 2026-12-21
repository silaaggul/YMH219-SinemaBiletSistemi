using System.Security.Cryptography;
using Microsoft.Data.Sqlite;

namespace CineSeat.WinForms.Services;

public sealed record UserSessionInfo(int Id, string FullName, string Email);

public sealed record AuthResult(bool Succeeded, string? ErrorMessage, UserSessionInfo? User = null);

/// <summary>
/// WinForms katmanında mevcut SQLite veritabanı üzerinde güvenli (PBKDF2-SHA256)
/// kullanıcı kayıt, giriş ve aktif oturum yönetimini sağlar.
/// </summary>
public sealed class UserSessionService
{
    private readonly string _connectionString;
    private bool _schemaEnsured;

    public static UserSessionService? Instance { get; private set; }

    public UserSessionInfo? CurrentUser { get; private set; }

    public event EventHandler? SessionChanged;

    public UserSessionService(string connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new ArgumentException("Veritabanı bağlantı dizesi boş olamaz.", nameof(connectionString));
        }

        _connectionString = connectionString;
        Instance = this;
    }

    public async Task<AuthResult> RegisterAsync(
        string fullName,
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        string normalizedName = (fullName ?? string.Empty).Trim();
        string normalizedEmail = (email ?? string.Empty).Trim().ToLowerInvariant();

        if (normalizedName.Length < 2)
        {
            return new AuthResult(false, "Lütfen geçerli bir ad soyad girin (en az 2 karakter).");
        }

        if (!IsValidEmail(normalizedEmail))
        {
            return new AuthResult(false, "Lütfen geçerli bir e-posta adresi girin.");
        }

        if (string.IsNullOrEmpty(password) || password.Length < 6)
        {
            return new AuthResult(false, "Şifreniz en az 6 karakter olmalıdır.");
        }

        await EnsureSchemaAsync(cancellationToken);

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using (var existsCmd = connection.CreateCommand())
        {
            existsCmd.CommandText = "SELECT COUNT(1) FROM UserAccounts WHERE LOWER(Email) = $email;";
            existsCmd.Parameters.AddWithValue("$email", normalizedEmail);
            long count = (long)(await existsCmd.ExecuteScalarAsync(cancellationToken) ?? 0L);
            if (count > 0)
            {
                return new AuthResult(false, "Bu e-posta adresi ile kayıtlı bir hesap zaten var.");
            }
        }

        (string hash, string salt) = HashPassword(password);

        long insertedId;
        await using (var insertCmd = connection.CreateCommand())
        {
            insertCmd.CommandText = """
                INSERT INTO UserAccounts (FullName, Email, PasswordHash, PasswordSalt, CreatedAt)
                VALUES ($fullName, $email, $hash, $salt, $createdAt);
                SELECT last_insert_rowid();
                """;
            insertCmd.Parameters.AddWithValue("$fullName", normalizedName);
            insertCmd.Parameters.AddWithValue("$email", normalizedEmail);
            insertCmd.Parameters.AddWithValue("$hash", hash);
            insertCmd.Parameters.AddWithValue("$salt", salt);
            insertCmd.Parameters.AddWithValue("$createdAt", DateTime.UtcNow.ToString("O"));

            insertedId = (long)(await insertCmd.ExecuteScalarAsync(cancellationToken) ?? 0L);
        }

        CurrentUser = new UserSessionInfo((int)insertedId, normalizedName, normalizedEmail);
        SessionChanged?.Invoke(this, EventArgs.Empty);
        return new AuthResult(true, null, CurrentUser);
    }

    public async Task<AuthResult> LoginAsync(
        string email,
        string password,
        CancellationToken cancellationToken = default)
    {
        string normalizedEmail = (email ?? string.Empty).Trim().ToLowerInvariant();
        if (!IsValidEmail(normalizedEmail))
        {
            return new AuthResult(false, "Lütfen geçerli bir e-posta adresi girin.");
        }

        if (string.IsNullOrEmpty(password))
        {
            return new AuthResult(false, "Lütfen şifrenizi girin.");
        }

        await EnsureSchemaAsync(cancellationToken);

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            SELECT Id, FullName, Email, PasswordHash, PasswordSalt
            FROM UserAccounts
            WHERE LOWER(Email) = $email
            LIMIT 1;
            """;
        cmd.Parameters.AddWithValue("$email", normalizedEmail);

        await using SqliteDataReader reader = await cmd.ExecuteReaderAsync(cancellationToken);
        if (!await reader.ReadAsync(cancellationToken))
        {
            return new AuthResult(false, "E-posta adresi veya şifre hatalı.");
        }

        int id = reader.GetInt32(0);
        string fullName = reader.GetString(1);
        string storedEmail = reader.GetString(2);
        string storedHash = reader.GetString(3);
        string storedSalt = reader.GetString(4);

        if (!VerifyPassword(password, storedHash, storedSalt))
        {
            return new AuthResult(false, "E-posta adresi veya şifre hatalı.");
        }

        CurrentUser = new UserSessionInfo(id, fullName, storedEmail);
        SessionChanged?.Invoke(this, EventArgs.Empty);
        return new AuthResult(true, null, CurrentUser);
    }

    public void Logout()
    {
        if (CurrentUser is null)
        {
            return;
        }

        CurrentUser = null;
        SessionChanged?.Invoke(this, EventArgs.Empty);
    }

    private async Task EnsureSchemaAsync(CancellationToken cancellationToken)
    {
        if (_schemaEnsured)
        {
            return;
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);

        await using var cmd = connection.CreateCommand();
        cmd.CommandText = """
            CREATE TABLE IF NOT EXISTS UserAccounts (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FullName TEXT NOT NULL,
                Email TEXT NOT NULL UNIQUE COLLATE NOCASE,
                PasswordHash TEXT NOT NULL,
                PasswordSalt TEXT NOT NULL,
                CreatedAt TEXT NOT NULL
            );
            """;
        await cmd.ExecuteNonQueryAsync(cancellationToken);
        _schemaEnsured = true;
    }

    private static bool IsValidEmail(string email)
    {
        int atIndex = email.IndexOf('@');
        if (atIndex <= 0 || atIndex != email.LastIndexOf('@'))
        {
            return false;
        }

        int dotIndex = email.IndexOf('.', atIndex + 2);
        return dotIndex > atIndex + 1 && dotIndex < email.Length - 1;
    }

    private static (string Hash, string Salt) HashPassword(string password)
    {
        byte[] saltBytes = RandomNumberGenerator.GetBytes(16);
        byte[] hashBytes = Rfc2898DeriveBytes.Pbkdf2(
            password,
            saltBytes,
            iterations: 100_000,
            hashAlgorithm: HashAlgorithmName.SHA256,
            outputLength: 32);

        return (Convert.ToBase64String(hashBytes), Convert.ToBase64String(saltBytes));
    }

    private static bool VerifyPassword(string password, string storedHashBase64, string storedSaltBase64)
    {
        try
        {
            byte[] saltBytes = Convert.FromBase64String(storedSaltBase64);
            byte[] expectedHash = Convert.FromBase64String(storedHashBase64);
            byte[] actualHash = Rfc2898DeriveBytes.Pbkdf2(
                password,
                saltBytes,
                iterations: 100_000,
                hashAlgorithm: HashAlgorithmName.SHA256,
                outputLength: expectedHash.Length);

            return CryptographicOperations.FixedTimeEquals(actualHash, expectedHash);
        }
        catch
        {
            return false;
        }
    }
}
