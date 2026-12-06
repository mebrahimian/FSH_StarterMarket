using System.Data.Common;
using FSH.Modules.MarketIntelligence.Data;
using Microsoft.EntityFrameworkCore;

namespace FSH.Modules.MarketIntelligence.Services.Calculations;

public sealed record CalculationWorkClaim(
    int Id,
    int CompanyId,
    string TaskType,
    long ClaimedVersion,
    Guid LeaseToken);

public sealed class CalculationWorkClaimService(
    MarketIntelligenceDbContext dbContext)
{
    public async Task<CalculationWorkClaim?> TryClaimNextAsync(
        CancellationToken cancellationToken = default)
    {
        Guid leaseToken = Guid.NewGuid();

        await dbContext.Database.OpenConnectionAsync(
            cancellationToken);

        try
        {
            await using DbCommand command =
                dbContext.Database.GetDbConnection().CreateCommand();

            command.CommandText =
                """
                ;WITH Candidate AS
                (
                    SELECT TOP (1) *
                    FROM marketintelligence.CalculationWorkItems
                        WITH (UPDLOCK, READPAST, ROWLOCK)
                    WHERE ChangeVersion > CompletedVersion
                      AND (
                          LeaseUntilUtc IS NULL
                          OR LeaseUntilUtc <= SYSUTCDATETIME()
                      )
                      AND (
                          RetryAfterUtc IS NULL
                          OR RetryAfterUtc <= SYSUTCDATETIME()
                      )
                    ORDER BY
                CASE
                WHEN UpdatedAtUtc <= DATEADD(MINUTE, -10, SYSUTCDATETIME())
                THEN 0
                ELSE 1
                END,
                CASE
                WHEN UpdatedAtUtc <= DATEADD(MINUTE, -10, SYSUTCDATETIME())
                THEN UpdatedAtUtc
                ELSE NULL
                END,
                CASE
                WHEN TaskType = N'PortfolioValuation'
                THEN
                (
                SELECT MIN(w.UpdatedAtUtc)
                FROM marketintelligence.CalculationWorkItems w
                WHERE w.TaskType = N'PortfolioValuation'
                AND w.ChangeVersion > w.CompletedVersion
                AND (
                  w.LeaseUntilUtc IS NULL
                  OR w.LeaseUntilUtc <= SYSUTCDATETIME()
                )
                AND (
                  w.RetryAfterUtc IS NULL
                  OR w.RetryAfterUtc <= SYSUTCDATETIME()
                )
                )
                ELSE UpdatedAtUtc
                END,
                CASE
                WHEN TaskType = N'PortfolioValuation'
                THEN COALESCE(
                (
                SELECT TOP (1)
                    s.CurrentPriceToPortfolioValuePercent
                FROM marketintelligence.PortfolioValuationSnapshots s
                WHERE s.CompanyId = CalculationWorkItems.CompanyId
                  AND s.FrozenAt IS NULL
                ORDER BY s.PeriodEndDate DESC
                ),
                999999999999.0
                )
                ELSE NULL
                END,
                CASE
                WHEN TaskType = N'PortfolioValuation'
                THEN CompanyId
                ELSE NULL
                END,
                UpdatedAtUtc,
                Id
                )
                UPDATE Candidate
                SET ClaimedVersion = ChangeVersion,
                    LeaseToken = @leaseToken,
                    LeaseUntilUtc = DATEADD(
                        MINUTE, 30, SYSUTCDATETIME()),
                    UpdatedAtUtc = SYSUTCDATETIME()
                OUTPUT
                    INSERTED.Id,
                    INSERTED.CompanyId,
                    INSERTED.TaskType,
                    INSERTED.ClaimedVersion,
                    INSERTED.LeaseToken;
                """;

            DbParameter parameter = command.CreateParameter();
            parameter.ParameterName = "@leaseToken";
            parameter.Value = leaseToken;
            command.Parameters.Add(parameter);

            await using DbDataReader reader =
                await command.ExecuteReaderAsync(cancellationToken);

            if (!await reader.ReadAsync(cancellationToken))
            {
                return null;
            }

            return new CalculationWorkClaim(
                reader.GetInt32(0),
                reader.GetInt32(1),
                reader.GetString(2),
                reader.GetInt64(3),
                reader.GetGuid(4));
        }
        finally
        {
            await dbContext.Database.CloseConnectionAsync();
        }
    }
}