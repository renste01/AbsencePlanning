using Infra.Database;
using Infra.Entities;
using LinqToDB;
using LinqToDB.Async;
using Npgsql;

namespace Infra.Repositories;

public class VacationObstacleRepository(DatabaseConnection db)
{
    public async Task<VacationRequest?> GetVacationRequestAsync(int id)
    {
        return await db.VacationRequests.FirstOrDefaultAsync(r => r.VacationRequestId == id);
    }

    public async Task<List<VacationRequestDay>> GetVacationDaysAsync(int requestId)
    {
        return await db.VacationRequestDays
            .Where(d => d.VacationRequestId == requestId)
            .ToListAsync();
    }

    public async Task<List<VacationObstacle>> GetObstaclesAsync(int requestId)
    {
        return await db.VacationObstacles
            .Where(o => o.VacationRequestId == requestId)
            .ToListAsync();
    }

    public async Task<bool> SaveAsync(IReadOnlyList<VacationObstacle> obstacles)
    {
        using var transaction = await db.BeginTransactionAsync();

        try
        {
            foreach (var obstacle in obstacles)
            {
                if (obstacle.VacationObstacleId == 0)
                {
                    obstacle.VacationObstacleId =
                        await db.InsertWithInt32IdentityAsync(obstacle);
                    continue;
                }

                await db.VacationObstacles
                    .Where(o => o.VacationObstacleId == obstacle.VacationObstacleId)
                    .UpdateAsync(o => new VacationObstacle
                    {
                        IsIllness = obstacle.IsIllness,
                        IsParentalLeave = obstacle.IsParentalLeave,
                        IsStrike = obstacle.IsStrike,
                        IsOther = obstacle.IsOther,
                        OtherReason = obstacle.OtherReason,
                        DocumentationShown = obstacle.DocumentationShown,
                        WeekSixSpecialCase = obstacle.WeekSixSpecialCase,
                        DoctorNoteRequested = obstacle.DoctorNoteRequested,
                        HoursReturned = obstacle.HoursReturned,
                        RegisteredAt = obstacle.RegisteredAt
                    });
            }

            await transaction.CommitAsync();
            return true;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation)
        {
            return false;
        }
    }
}
