using FSH.Framework.Jobs.Services;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Services.Codal.Interfaces;
using FSH.Modules.MarketIntelligence.Services.Companies;
using FSH.Modules.MarketIntelligence.Services.Jobs;
using FSH.Framework.Shared.Dates;
using Microsoft.Extensions.Configuration;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using Microsoft.Data.SqlClient;

namespace FSH.Modules.MarketIntelligence.Services.Codal.Jobs;

public sealed class CodalBackgroundJob(
    ICodalCollectorService collectorService,
    CompanyIdBackfillService companyIdBackfillService,
    BackgroundJobStatusService jobStatusService,
    MarketIntelligenceDbContext dbContext,
    IJobService jobService,
    IConfiguration configuration)
{
    private async Task<CodalIncrementalScheduleSetting> GetScheduleSettingAsync(
    CancellationToken cancellationToken)
    {
        CodalIncrementalScheduleSetting? setting =
            await dbContext.CodalIncrementalScheduleSettings
                .SingleOrDefaultAsync(cancellationToken);

        if (setting is not null)
        {
            return setting;
        }

        setting = new CodalIncrementalScheduleSetting();

        dbContext.CodalIncrementalScheduleSettings.Add(setting);

        await dbContext.SaveChangesAsync(cancellationToken);

        return setting;
    }

    public Task RunIncrementalAsync(
    CancellationToken cancellationToken)
    {
        return RunIncrementalExclusiveAsync(
            scheduled: false,
            cancellationToken: cancellationToken);
    }

    public Task RunScheduledIncrementalAsync(
        CancellationToken cancellationToken)
    {
        return RunIncrementalExclusiveAsync(
            scheduled: true,
            cancellationToken: cancellationToken);
    }

    private async Task RunIncrementalExclusiveAsync(
        bool scheduled,
        CancellationToken cancellationToken)
    {
        string connectionString =
            dbContext.Database.GetConnectionString()
            ?? throw new InvalidOperationException(
                "Database connection string is missing.");

        var connectionOptions =
            new SqlConnectionStringBuilder(connectionString)
            {
                Pooling = false
            };

        await using var lockConnection =
            new SqlConnection(connectionOptions.ConnectionString);

        await lockConnection.OpenAsync(cancellationToken)
            .ConfigureAwait(false);

        await using var command =
            lockConnection.CreateCommand();

        command.CommandText =
            """
        DECLARE @result int;

        EXEC @result = sys.sp_getapplock
            @Resource = N'MI:Codal:Incremental',
            @LockMode = 'Exclusive',
            @LockOwner = 'Session',
            @LockTimeout = 0,
            @DbPrincipal = 'public';

        SELECT @result;
        """;

        object? result =
            await command.ExecuteScalarAsync(cancellationToken)
                .ConfigureAwait(false);

        if (result is int lockStatus && lockStatus == -1)
        {
            return;
        }

        if (result is not int status || status < 0)
        {
            cancellationToken.ThrowIfCancellationRequested();

            throw new InvalidOperationException(
                $"Failed to acquire Codal Incremental lock. Result={result}");
        }

        if (scheduled)
        {
            CodalIncrementalScheduleSetting setting =
                await GetScheduleSettingAsync(cancellationToken)
                    .ConfigureAwait(false);

            if (!ShouldRunIncremental(setting))
            {
                return;
            }
        }

        await jobStatusService.ExecuteAsync(
            "codal-incremental",
            "Codal Incremental",
            async () =>
            {
                await companyIdBackfillService
                    .RunAsync(cancellationToken)
                    .ConfigureAwait(false);

                await collectorService
                    .CollectIncrementalAsync(cancellationToken)
                    .ConfigureAwait(false);
            },
            cancellationToken)
            .ConfigureAwait(false);
    }
    [AutomaticRetry(Attempts = 0)]
    public Task RunReprocessDisclosuresAsync(
    long[] tracingNos,
    CancellationToken cancellationToken)
    {
        return collectorService.ReprocessDisclosuresAsync(
            tracingNos,
            cancellationToken);
    }
    [AutomaticRetry(Attempts = 0)]
    public Task RunSymbolBackfillAsync(string symbol, string fromDate, string toDate)
    {
        return collectorService
            .CollectSymbolBackfillAsync(symbol, fromDate, toDate, CancellationToken.None);
    }
    [AutomaticRetry(Attempts = 0)]
    public Task RunInsightSymbolBackfillAsync(
        string symbol,
        string fromDate,
        string toDate)
    {
        return collectorService
            .CollectInsightSymbolBackfillAsync(
                symbol,
                fromDate,
                toDate,
                CancellationToken.None);
    }
    [AutomaticRetry(Attempts = 0)]
    public Task RunDisclosuresOnlyAsync(string fromDate, string toDate)
    {
        return collectorService.CollectDisclosuresOnlyAsync(
            fromDate,
            toDate,
            CancellationToken.None);
    }
    [AutomaticRetry(Attempts = 0)]
    public Task RunHistoricalRebuildAsync()
    {
        const string fromDate = "1400/08/08";

        string frozenToDate =
            PersianDateHelper
                .ToPersian(DateTime.Now.AddDays(-3))[..10];

        return collectorService
            .CollectHistoricalRebuildAsync(
                fromDate,
                frozenToDate,
                true, CancellationToken.None);
    }
    [AutomaticRetry(Attempts = 0)]   
    public async Task RunParsePendingAsync(
    CancellationToken cancellationToken)
    {
        bool shouldContinue = await collectorService
            .ParsePendingDisclosuresAsync(cancellationToken);

        if (!shouldContinue)
        {
            return;
        }

        if (!configuration.GetValue<bool>(
            "HangfireOptions:ParsePendingAutoContinue", true))
        {
            return;
        }

        bool hasPending = await dbContext.Disclosures
            .AnyAsync(
                x => x.SalesParseStatus == DisclosureParseStatus.Pending &&
                     x.Let == 58,
                cancellationToken);

        if (!hasPending)
        {
            return;
        }

        string queue =
            configuration["HangfireOptions:ParsePendingQueue"]
            ?? "default";

        jobService.Enqueue<CodalBackgroundJob>(
            queue,
            job => job.RunParsePendingAsync(CancellationToken.None));
    }
    private static bool ShouldRunIncremental(
    CodalIncrementalScheduleSetting setting)
    {
        TimeZoneInfo tehranTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById(
                "Iran Standard Time");

        DateTime now =
            TimeZoneInfo.ConvertTimeFromUtc(
                DateTime.UtcNow,
                tehranTimeZone);

        var persianCalendar =
            new PersianCalendar();

        int persianDay = persianCalendar.GetDayOfMonth(now);

        bool isBusyPeriod = persianDay <= setting.BusyPeriodEndDay;

        bool isMorning = now.Hour < setting.MorningEndHour;

        int intervalMinutes;

        if (now.DayOfWeek == DayOfWeek.Friday)
        {
            intervalMinutes = setting.FridayMinutes;
        }
        else if (now.DayOfWeek == DayOfWeek.Thursday)
        {
            if (isBusyPeriod)
            {
                intervalMinutes = isMorning
                    ? setting.ThursdayBusyMorningMinutes
                    : setting.ThursdayBusyAfternoonMinutes;
            }
            else
            {
                intervalMinutes = isMorning
                    ? setting.ThursdayNormalMorningMinutes
                    : setting.ThursdayNormalAfternoonMinutes;
            }
        }
        else
        {
            if (isBusyPeriod)
            {
                intervalMinutes = isMorning
                    ? setting.BusyMorningMinutes
                    : setting.BusyAfternoonMinutes;
            }
            else
            {
                intervalMinutes = isMorning
                    ? setting.NormalMorningMinutes
                    : setting.NormalAfternoonMinutes;
            }
        }

        return now.Minute % intervalMinutes == 0;
    }

    [AutomaticRetry(Attempts = 0)]
    public async Task RunBackfillChunkAsync(
    int startPage,
    int endPage,
    CancellationToken cancellationToken)
    {
        await collectorService.CollectBackfillChunkAsync(
            startPage,
            endPage,
            cancellationToken);

        if (endPage <= 1)
        {
            return;
        }

        int nextStartPage = endPage - 1;
        int nextEndPage = Math.Max(1, nextStartPage - 199);

        jobService.Enqueue<CodalBackgroundJob>(
            job => job.RunBackfillChunkAsync(
                nextStartPage,
                nextEndPage,
                CancellationToken.None));
    }
    public async Task RunCapitalIncreaseBackfillChunkAsync(
    int startPage,
    int endPage,
    CancellationToken cancellationToken)
    {
        await collectorService.CollectCapitalIncreaseBackfillChunkAsync(
            startPage,
            endPage,
            cancellationToken);
    }


}