using Microsoft.Extensions.DependencyInjection;

namespace CineSeat.WinForms.Services;

/// <summary>
/// Her arayüz işlemi için yeni bir DI scope (ve dolayısıyla yeni bir DbContext) açar.
/// Böylece bir işlemde oluşan hata sonraki işlemleri etkilemez.
/// </summary>
public sealed class ScopedServiceRunner
{
    private readonly IServiceScopeFactory _scopeFactory;

    public ScopedServiceRunner(IServiceScopeFactory scopeFactory)
    {
        _scopeFactory = scopeFactory ?? throw new ArgumentNullException(nameof(scopeFactory));
    }

    public async Task<TResult> RunAsync<TService, TResult>(Func<TService, Task<TResult>> action)
        where TService : notnull
    {
        ArgumentNullException.ThrowIfNull(action);

        using IServiceScope scope = _scopeFactory.CreateScope();
        TService service = scope.ServiceProvider.GetRequiredService<TService>();
        return await action(service);
    }

    public async Task RunAsync<TService>(Func<TService, Task> action)
        where TService : notnull
    {
        ArgumentNullException.ThrowIfNull(action);

        using IServiceScope scope = _scopeFactory.CreateScope();
        TService service = scope.ServiceProvider.GetRequiredService<TService>();
        await action(service);
    }
}
