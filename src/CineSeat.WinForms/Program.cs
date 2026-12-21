using CineSeat.Infrastructure;
using CineSeat.Infrastructure.Persistence;
using CineSeat.WinForms.Forms;
using CineSeat.WinForms.Services;
using CineSeat.WinForms.Theme;
using DevExpress.XtraEditors;
using Microsoft.Extensions.DependencyInjection;

namespace CineSeat.WinForms;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        ApplicationConfiguration.Initialize();
        CineSeatTheme.ApplyGlobalLookAndFeel();

        string dbPath = ResolveDatabasePath();
        string connectionString = $"Data Source={dbPath}";

        var services = new ServiceCollection();
        services.AddCineSeatInfrastructure(connectionString);
        services.AddSingleton<ScopedServiceRunner>();
        services.AddSingleton(_ => new UserSessionService(connectionString));
        services.AddScoped<MainForm>();

        using ServiceProvider serviceProvider = services.BuildServiceProvider();

        try
        {
            InitializeDatabase(serviceProvider);

            using IServiceScope mainScope = serviceProvider.CreateScope();
            MainForm mainForm = mainScope.ServiceProvider.GetRequiredService<MainForm>();
            System.Windows.Forms.Application.Run(mainForm);
        }
        catch (Exception ex)
        {
            XtraMessageBox.Show(
                $"Uygulama başlatılırken beklenmeyen bir hata oluştu:\n{ex.Message}",
                "CineSeat – Başlatma Hatası",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error);
        }
    }

    private static void InitializeDatabase(IServiceProvider serviceProvider)
    {
        using IServiceScope initScope = serviceProvider.CreateScope();
        CineSeatDbContext dbContext = initScope.ServiceProvider.GetRequiredService<CineSeatDbContext>();
        dbContext.Database.EnsureCreatedAsync().GetAwaiter().GetResult();
        DatabaseSeeder.SeedAsync(dbContext).GetAwaiter().GetResult();
        DatabaseSeeder.SeedSampleBookingsAsync(dbContext).GetAwaiter().GetResult();
    }

    private static string ResolveDatabasePath()
    {
        string appDataDirectory = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "CineSeat");

        Directory.CreateDirectory(appDataDirectory);
        return Path.Combine(appDataDirectory, "cineseat.db");
    }
}
