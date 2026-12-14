using Service;
using Service.Accrual;

namespace API.BackgroundServices;

public class AccrualHostedService(IServiceScopeFactory scopeFactory, ILogger<AccrualHostedService> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromHours(6);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);

        do
        {
            try
            {
                using var scope = scopeFactory.CreateScope();
                var service = scope.ServiceProvider.GetRequiredService<AccrualService>();

                var results = await service.RunCatchUpAsync();
                var credited = results.Sum(r => r.Credited);
                var failed = results.Sum(r => r.Failed);

                logger.LogInformation("Accrual run finished: {Credited} credited, {Failed} failed", credited, failed);

                foreach (var line in results.SelectMany(r => r.Lines).Where(l => l.Status == AccrualStatuses.Failed))
                {
                    logger.LogWarning(
                        "Accrual failed for employee {EmployeeId} ({HolidayType}): {Message}",
                        line.EmployeeId, line.HolidayType, line.Message);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Accrual run failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}