using Asp.Versioning;
using FSH.Framework.Jobs.Services;
using FSH.Framework.Persistence;
using FSH.Framework.Shared.Constants;
using FSH.Framework.Shared.Identity.Authorization;
using FSH.Framework.Web.Modules;
using FSH.Modules.Files.Contracts;
using FSH.Modules.MarketIntelligence.Contracts.Authorization;
using FSH.Modules.MarketIntelligence.Contracts.Dtos;
using FSH.Modules.MarketIntelligence.Data;
using FSH.Modules.MarketIntelligence.Domain.Enums;
using FSH.Modules.MarketIntelligence.Features.v1.CodalIncrementalSchedule;
using FSH.Modules.MarketIntelligence.Features.v1.DataQualityIssues;
using FSH.Modules.MarketIntelligence.Features.v1.Disclosures.SearchDisclosures;
using FSH.Modules.MarketIntelligence.Features.v1.FiscalYearSales;
using FSH.Modules.MarketIntelligence.Features.v1.Performance;
using FSH.Modules.MarketIntelligence.Features.v1.PortfolioMatching;
using FSH.Modules.MarketIntelligence.Features.v1.PortfolioValuation;
using FSH.Modules.MarketIntelligence.Features.v1.PortfolioViewer;
using FSH.Modules.MarketIntelligence.Features.v1.RealMoneyFlow;
using FSH.Modules.MarketIntelligence.Features.v1.UserSubscriptions;
using FSH.Modules.MarketIntelligence.Services.Benchmark;
using FSH.Modules.MarketIntelligence.Services.Benchmark.Jobs;
using FSH.Modules.MarketIntelligence.Services.Calculations;
using FSH.Modules.MarketIntelligence.Services.Codal;
using FSH.Modules.MarketIntelligence.Services.Codal.Configuration;
using FSH.Modules.MarketIntelligence.Services.Codal.DataQuality;
using FSH.Modules.MarketIntelligence.Services.Codal.Funds;
using FSH.Modules.MarketIntelligence.Services.Codal.Interfaces;
using FSH.Modules.MarketIntelligence.Services.Codal.Jobs;
using FSH.Modules.MarketIntelligence.Services.Codal.Logging;
using FSH.Modules.MarketIntelligence.Services.Codal.Lookups;
using FSH.Modules.MarketIntelligence.Services.Codal.Portfolio;
using FSH.Modules.MarketIntelligence.Services.Codal.Processors;
using FSH.Modules.MarketIntelligence.Services.Companies;
using FSH.Modules.MarketIntelligence.Services.Insights;
using FSH.Modules.MarketIntelligence.Services.Insights.Jobs;
using FSH.Modules.MarketIntelligence.Services.Jobs;
using FSH.Modules.MarketIntelligence.Services.MarketData;
using FSH.Modules.MarketIntelligence.Services.Portfolio;
using FSH.Modules.MarketIntelligence.Services.PortfolioOwnership;
using FSH.Modules.MarketIntelligence.Services.Subscriptions;
using FSH.Modules.MarketIntelligence.Services.Tsetmc;
using FSH.Modules.MarketIntelligence.Services.Tsetmc.Jobs;
using Hangfire;
using Hangfire.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Hosting;
using Modules.MarketIntelligence.Authorization;
using Modules.MarketIntelligence.Services.Codal.Processors;
using static FSH.Framework.BuildingBlocks.Shared.Globalization.PersianTextNormalizer;
using static FSH.Modules.MarketIntelligence.Services.Codal.Portfolio.PortfolioHoldingHistoryRebuildService;
[assembly: FshModule(typeof(FSH.Modules.MarketIntelligence.MarketIntelligenceModule), 600)]

namespace FSH.Modules.MarketIntelligence
{
#pragma warning disable S2094 // Empty classes should not be used
    public sealed record CodalDisclosuresOnlyRequest(
    string FromDate,
    string ToDate);
    public class MarketIntelligenceModule : IModule
    {
        public void ConfigureServices(IHostApplicationBuilder builder)
        {
            ArgumentNullException.ThrowIfNull(builder);

            PermissionConstants.Register(MarketIntelligencePermissions.All);

            builder.Services.Configure<CodalOptions>(
            builder.Configuration.GetSection(CodalOptions.SectionName));
            builder.Services.AddHeroDbContext<MarketIntelligenceDbContext>();
            builder.Services.AddScoped<IDbInitializer, MarketIntelligenceDbInitializer>();
            builder.Services.AddSingleton<CodalRequestGate>();
            builder.Services.AddHttpClient<ICodalClient, CodalClient>(client =>
            {
                client.Timeout = TimeSpan.FromMinutes(5);
            });
            //    builder.Services.AddScoped<ICodalDisclosureProcessor, ManufacturingMonthlyActivityProcessor>();
            //    builder.Services.AddScoped<ICodalDisclosureProcessor, RealEstateMonthlyActivityProcessor>();
            builder.Services.AddScoped<PreviousYearSummaryLookup>();
            builder.Services.AddScoped<ICodalDisclosureProcessor, MonthlyActivityProcessor>();
            builder.Services.AddScoped<ICodalDisclosureProcessor, MonthlyActivityType2Processor>();
            builder.Services.AddScoped<ICodalDisclosureProcessor, MonthlyActivityType3Processor>();
            builder.Services.AddScoped<ICodalDisclosureProcessor, MonthlyActivityBankProcessor>();
            builder.Services.AddHttpClient<CodalReportHtmlDownloader>(
                    client => client.Timeout = TimeSpan.FromMinutes(5));
            builder.Services.AddScoped<InvestmentPortfolioReader>();
            builder.Services.AddHttpClient<FundPortfolioReader>(client => client.Timeout = TimeSpan.FromMinutes(5));
            builder.Services.AddScoped<FundPortfolioProcessor>();
            builder.Services.AddScoped<ICodalDisclosureProcessor>(
                sp => sp.GetRequiredService<FundPortfolioProcessor>());
            builder.Services.AddScoped<ICodalDisclosureProcessor, FundCapitalProcessor>();
            builder.Services.AddScoped<PortfolioHistoryRebuildService>();
            builder.Services.AddScoped<PortfolioHoldingHistoryRebuildService>();
            builder.Services.AddScoped<PortfolioHoldingHistoryBatchRebuildService>();
            builder.Services.AddScoped<PortfolioValuationReportCalculatorService>();
            builder.Services.AddScoped<PortfolioValuationBackfillService>();

            builder.Services.AddScoped<InvestmentPortfolioProcessor>();
            builder.Services.AddScoped<ICodalDisclosureProcessor>(
                sp => sp.GetRequiredService<InvestmentPortfolioProcessor>());

            builder.Services.AddScoped<ICodalDisclosureProcessor, CapitalIncreaseRegistrationProcessor>();

            builder.Services.AddScoped<CapitalIncreaseReconciliationService>();
            builder.Services.AddScoped<CodalDataQualityAuditService>();
            builder.Services.AddScoped<DailyPriceMarketPriceProvider>();
            builder.Services.AddScoped<PortfolioValuationEligibilityService>();
            builder.Services.AddScoped<PortfolioValuationSnapshotService>();
            builder.Services.AddScoped<PortfolioValuationIncrementalService>();
            builder.Services.AddScoped<PortfolioValuationBatchIncrementalService>();
            builder.Services.AddTransient<PortfolioValuationIncrementalBackgroundJob>();
            builder.Services.AddScoped<PortfolioValuationBackgroundJob>();
            builder.Services.AddScoped<IMarketPriceProvider>(sp => sp.GetRequiredService<DailyPriceMarketPriceProvider>());
            builder.Services.AddScoped<LatestDataAccessService>();
            builder.Services.AddScoped<ICompanyRegistry, BorsCompanyRegistry>();
            builder.Services.AddScoped<CompanyIdBackfillService>();
            builder.Services.AddScoped<SalesPerformanceAnalyzer>();
            builder.Services.AddScoped<SalesPerformanceSnapshotService>();
            builder.Services.AddScoped<SalesPerformanceSnapshotRebuildService>();
            builder.Services.AddScoped<DisclosureInsightPipeline>();          
            builder.Services.AddScoped<IDisclosureInsightProcessor, SalesPerformanceInsightProcessor>();
            builder.Services.AddScoped<PortfolioHoldingAssetBootstrapService>();
            builder.Services.AddOptions<TsetmcOptions>().BindConfiguration(TsetmcOptions.SectionName);
            builder.Services.AddScoped<CapitalIncreaseEventSyncService>();
            builder.Services.AddScoped<IPortfolioChildCompanyResolver, PortfolioChildCompanyResolver>();
            builder.Services.AddScoped<PortfolioHoldingAssetIdentityResolver>();
            builder.Services.AddOptions<TgjuOptions>().BindConfiguration(TgjuOptions.SectionName)
                   .Validate(options => !string.IsNullOrWhiteSpace(options.BaseUrl), "TGJU BaseUrl is required.").ValidateOnStart();
            builder.Services.AddHttpClient<TgjuBenchmarkReader>();    
            builder.Services.AddHttpClient<TsetmcBenchmarkReader>();
            builder.Services.AddScoped<CapitalIncreaseEventSyncService>();
            builder.Services.AddScoped<BenchmarkPriceCollectorService>();
            builder.Services.AddTransient<BenchmarkBackgroundJob>();
            builder.Services.AddScoped<BackgroundJobStatusService>();
            builder.Services.AddHealthChecks().AddDbContextCheck<MarketIntelligenceDbContext>(
                    name: "db:marketintellience",
                    failureStatus: HealthStatus.Unhealthy);
            builder.Services.AddScoped<ICodalCollectorService, CodalCollectorService>();
            builder.Services.AddScoped<CalculationChangeService>();
            builder.Services.AddScoped<CalculationWorkClaimService>();
            builder.Services.AddScoped<CalculationWorkCompletionService>();
            builder.Services.AddScoped<CalculationWorkLeaseService>();
            builder.Services.AddScoped<CalculationLeaseHeartbeat>();
            builder.Services.AddScoped<ICalculationTaskHandler, PortfolioValuationCalculationHandler>();
            builder.Services.AddScoped<PortfolioPerformanceAnalyzer>();
            builder.Services.AddScoped<PortfolioPerformanceSnapshotService>();
            builder.Services.AddScoped<ICalculationTaskHandler, PortfolioPerformanceCalculationHandler>();
            builder.Services.AddScoped<PortfolioOwnershipMonthlyRebuildService>();
            builder.Services.AddScoped<CalculationTaskExecutor>();
            builder.Services.AddScoped<CalculationWorkProcessor>();
            if (builder.Configuration.GetValue<bool>("MarketIntelligence:Calculations:EnableWorker"))
            {
                builder.Services.AddHostedService<CalculationWorker>();
            }
            builder.Services.AddScoped<SalesRecordBrokenDetector>();
            builder.Services.AddScoped<CodalProcessingLogService>();
            builder.Services.AddTransient<CodalBackgroundJob>();
            builder.Services.AddTransient<TsetmcBackgroundJob>();
            builder.Services.AddTransient<SalesPerformanceSnapshotRebuildJob>();
            builder.Services.AddScoped<CodalCompanyReferenceSyncService>();
            builder.Services.AddScoped<CompanyReferenceSyncJob>();
            builder.Services.AddScoped<TsetmcPriceReader>();
            builder.Services.AddScoped<PriceHistoryCollectorService>();
            builder.Services.AddScoped<TsetmcShareChangeCollectorService>();
            builder.Services.AddScoped<CapitalIncreasePriceAdjustmentService>();
            builder.Services.AddScoped<IFileAccessPolicy, UserPaymentRequestFileAccessPolicy>();
        }
        public void ConfigureMiddleware(IApplicationBuilder app)
        {
            // No custom middleware needed
        }

        public void MapEndpoints(IEndpointRouteBuilder endpoints)
        {
            ArgumentNullException.ThrowIfNull(endpoints);

            var versionSet = endpoints.NewApiVersionSet()
                .HasApiVersion(new ApiVersion(1))
                .ReportApiVersions()
                .Build();

            var group = endpoints
                .MapGroup("api/v{version:apiVersion}/marketintelligence")
                .WithTags("MarketIntelligence")
                .WithApiVersionSet(versionSet)
                .RequireAuthorization();

            // Trash routes registered first so the literal `/trash` segment wins
            // over the catch-all `/{id:guid}`.

            group.MapSearchDisclosuresEndpoint();
            group.MapGetFiscalYearSalesEndpoint();
            group.MapGetMySubscriptionEndpoint();
            group.MapGetMySubscriptionSelectionsEndpoint();
            group.MapSelectSubscriptionSymbolEndpoint();
            group.MapGetSubscriptionPlansEndpoint();
            group.MapCreateUserPaymentRequestEndpoint();
            group.MapGetMyPendingPaymentRequestEndpoint();
            group.MapGetPaymentRequestsEndpoint();
            group.MapAttachPaymentReceiptEndpoint();
            group.MapCancelUserPaymentRequestEndpoint();
            group.MapApproveUserPaymentEndpoint();
            group.MapGetPortfolioByDisclosureIdEndpoint();
            group.MapGetPortfolioValuationSnapshotsEndpoint();
            group.MapGetPerformanceEndpoints();
            group.MapGetDataQualityIssuesEndpoint();
            group.MapGetCodalIncrementalScheduleEndpoint();
            group.MapUpdateCodalIncrementalScheduleEndpoint();
            group.MapGetUnmatchedPortfolioCompaniesEndpoint();
            group.MapGetPortfolioCompanyUsageEndpoint();
            group.MapSearchPortfolioCompaniesEndpoint();
            group.MapCreateUnlistedPortfolioCompanyEndpoint();
            group.MapMatchPortfolioCompanyEndpoint();
            group.MapUnmatchPortfolioCompanyEndpoint();
            group.MapGetMatchedPortfolioCompaniesEndpoint();
            group.MapGetRealMoneyFlowSignalEndpoint();
            group.MapGetRealMoneyFlowReportEndpoint();

            group.MapGet("/jobs/status",
                async (MarketIntelligenceDbContext dbContext,
                       CancellationToken cancellationToken) =>
            {
                  var statuses = await dbContext.BackgroundJobStatuses
                    .AsNoTracking()
                    .OrderBy(x => x.JobName)
                    .Select(x => new
                        {
                            x.JobCode,
                            x.JobName,
                            x.LastStartAt,
                            x.LastEndAt,
                            x.LastStatus,
                            x.LastSuccessAt,
                            x.LastFailedAt,
                            x.LastDurationMs,
                            x.LastProcessed,
                            x.LastInserted,
                            x.LastUpdated,
                            x.LastError,
                            x.UpdatedAt,
                        }).ToListAsync(cancellationToken)
                          .ConfigureAwait(false);

            return Results.Ok(statuses);
            });

            group.MapPost("/tsetmc/incremental/DailyPrice", (IJobService jobService) =>
              {
                  string jobId = jobService.Enqueue<TsetmcBackgroundJob>
                    (job => job.RunIncrementalAsync(CancellationToken.None));

                  return Results.Accepted(value: new{jobId, message = "TSETMC daily price incremental queued." });
              }).RequirePermission(MarketIntelligencePermissions
                .CodalOperations
                .Execute);

            group.MapPost("/tsetmc/prices/nightly-reconciliation",
                (IJobService jobService) =>
                {
                    string jobId = jobService.Enqueue<TsetmcBackgroundJob>(
                        job => job.RunNightlyReconciliationAsync(
                            CancellationToken.None));
                    return Results.Accepted(value: new
                    {
                        jobId,
                        message = "TSETMC nightly reconciliation queued."
                    });
                })
                .RequirePermission(
                MarketIntelligencePermissions
                .CodalOperations
                .Execute);

            group.MapPost("/codal/incremental/Disclosures", (IJobService jobService) =>
              {
                  string jobId = jobService.Enqueue<CodalBackgroundJob>
                    (job => job.RunIncrementalAsync(CancellationToken.None));

                  return Results.Accepted(value: new{jobId, message = "Codal incremental import queued." });
              }).RequirePermission(MarketIntelligencePermissions
                .CodalOperations
                .Execute);

            group.MapGet("/disclosure-stats",
                  async Task<IResult> (MarketIntelligenceDbContext dbContext,
                  CancellationToken cancellationToken) =>
                  {
                      var stats =
                          await dbContext.DisclosureStats
                                         .AsNoTracking()
                                         .OrderByDescending(x => x.PersianDate)
                                         .FirstOrDefaultAsync(cancellationToken)
                                         .ConfigureAwait(false);

                      return stats is null
                          ? Results.NotFound()
                          : Results.Ok(stats);
                  }).RequirePermission(MarketIntelligencePermissions.Disclosures.View);
            ////////////////////////////
            group.MapPost("/codal/backfill",
                   async Task<IResult> (
                      IJobService jobService,
                      IConfiguration configuration,
                      MarketIntelligenceDbContext dbContext,
                      CancellationToken cancellationToken) =>
                   {
                   int startPage = 
                        configuration.GetValue<int?>("MarketIntelligence:Codal:BackfillStartPage") ?? 4000;


                   string? fromDate = configuration[
                            "MarketIntelligence:Codal:BackfillFromDate"];

                   string? toDate = configuration[
                            "MarketIntelligence:Codal:BackfillToDate"];

                   if (string.IsNullOrWhiteSpace(fromDate) ||
                            string.IsNullOrWhiteSpace(toDate))
                        {
                            return Results.BadRequest(
                                "Backfill date range is not configured.");
                        }

                        // آخرین صفحه تکمیل‌شده در همین بازه تاریخی
                   int? lastCompletedPage = await dbContext.CodalProcessingLogs
                            .AsNoTracking()
                            .Where(x =>
                                x.Operation == "Backfill" &&
                                x.Stage == "Page" &&
                                x.Status == "Completed" &&
                                x.FromDate == fromDate &&
                                x.ToDate == toDate)
                            .MinAsync(
                                x => x.PageNumber,
                                cancellationToken);

                        // ادامه از صفحه بعدی در مسیر نزولی
                   if (lastCompletedPage.HasValue)
                        {
                            startPage = Math.Min(
                                startPage,
                                lastCompletedPage.Value - 1);
                        }

                   if (startPage < 1)
                        {
                            return Results.Conflict(
                                "Backfill already completed or invalid start page.");
                        }

                   int endPage = Math.Max(1, startPage - 199);

                   string jobId = jobService.Enqueue<CodalBackgroundJob>(
                      job => job.RunBackfillChunkAsync(startPage, endPage,
                                 CancellationToken.None));

                   return Results.Accepted(value: new
                   {
                       jobId,
                       startPage,
                       endPage,
                       message = "Codal backfill queued.",
                   });
               }).RequirePermission(MarketIntelligencePermissions.CodalOperations.Execute);

            group.MapPost("/codal/fund-portfolio/read-test",
                async Task<IResult> (
                    long tracingNo,
                    MarketIntelligenceDbContext dbContext,
                    FundPortfolioReader reader,
                    CancellationToken cancellationToken) =>
                {
                    var disclosure = await dbContext.Disclosures
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.TracingNo == tracingNo,
                        cancellationToken);
                    if (disclosure is null)
                    {
                        return Results.NotFound();
                    }
                    
                    var report = await reader.ReadAsync(
                        disclosure.Url,
                        cancellationToken);
                    return Results.Ok(new
                    {
                        disclosure.TracingNo,
                        disclosure.CompanyId,
                        disclosure.Symbol,
                        report.PeriodEndDate,
                        PositionCount = report.Positions.Count,
                        bankDepositCount = report.BankDeposits?.Count ?? 0,
                        bankDeposits = report.BankDeposits,
                        ValuationAdjustmentCount = report.ValuationAdjustments?.Count ?? 0,
                        ValuationAdjustments = report.ValuationAdjustments,
                        report.ReportedTotalQuantity,
                        CalculatedTotalQuantity = report.Positions
                        .Sum(x => x.EndingQuantity),
                        report.Positions
                    });
                })
                .WithName("ReadFundPortfolioTest")
                .RequirePermission(
                MarketIntelligencePermissions.CodalOperations.Execute);
            group.MapPost("/codal/fund-portfolio/save-test",
                async Task<IResult> (
                    long tracingNo,
                    MarketIntelligenceDbContext dbContext,
                    FundPortfolioProcessor processor,
                    CancellationToken cancellationToken) =>
                {
                    var disclosure = await dbContext.Disclosures
                    .AsNoTracking()
                    .SingleOrDefaultAsync(
                        x => x.TracingNo == tracingNo,
                        cancellationToken);
                    if (disclosure is null)
                    {
                        return Results.NotFound();
                    }
                    if (!processor.CanProcess(disclosure))
                    {
                        return Results.BadRequest(
                            "Invalid fund portfolio disclosure.");
                    }
                    await processor.ProcessAsync(
                        disclosure,
                        cancellationToken);
                    int metadataCount = await dbContext
                    .InvestmentPortfolioReportMetadata
                    .CountAsync(
                        x => x.TracingNo == tracingNo &&
                        x.SourceType == PortfolioSourceType.FundPortfolio,
                        cancellationToken);
                    int positionCount = await dbContext
                    .InvestmentPortfolioPositions
                    .CountAsync(
                        x => x.TracingNo == tracingNo &&
                        x.SourceType == PortfolioSourceType.FundPortfolio,
                        cancellationToken);
                    return Results.Ok(new
                    {
                        disclosure.TracingNo,
                        disclosure.CompanyId,
                        disclosure.Symbol,
                        MetadataCount = metadataCount,
                        PositionCount = positionCount
                    });
                })
                .WithName("SaveFundPortfolioTest")
                .RequirePermission(
                MarketIntelligencePermissions.CodalOperations.Execute);

            group.MapPost("/codal/capital-increase-reprocess/{tracingNo:long}",
                async Task<IResult> (
                    long tracingNo,
                    MarketIntelligenceDbContext dbContext,
                    IEnumerable<ICodalDisclosureProcessor> processors,
                    CancellationToken cancellationToken) =>
                {
                    var disclosure = await dbContext.Disclosures
                        .AsNoTracking()
                        .SingleOrDefaultAsync(
                            x => x.TracingNo == tracingNo,
                            cancellationToken);

                    if (disclosure is null)
                    {
                        return Results.NotFound(new
                        {
                            tracingNo,
                            message = "Disclosure not found."
                        });
                    }

                    var processor = processors
                        .OfType<CapitalIncreaseRegistrationProcessor>()
                        .Single();

                    if (!processor.CanProcess(disclosure))
                    {
                        return Results.BadRequest(new
                        {
                            tracingNo,
                            message = "Not a capital registration disclosure."
                        });
                    }

                    await processor.ProcessAsync(
                        disclosure,
                        cancellationToken);

                    var linkedEvents = await dbContext.CapitalIncreaseEvents
                        .AsNoTracking()
                        .Where(x => x.CodalDisclosureId == disclosure.Id)
                        .Select(x => new
                        {
                            eventId = x.Id,
                            x.InstrumentId,
                            x.AssemblyDate,
                            x.RegistrationDate,
                            x.PreviousCapital,
                            x.NewCapital
                        })
                        .ToListAsync(cancellationToken);

                    return Results.Ok(new
                    {
                        tracingNo,
                        symbol = disclosure.Symbol,
                        linked = linkedEvents.Count == 1,
                        linkedEvents,
                        message = linkedEvents.Count == 1
                            ? "Capital registration linked successfully."
                            : "Processing completed without a unique linked event."
                    });
                })
                .WithName("ReprocessCapitalIncreaseRegistration")
                .RequirePermission(
                    MarketIntelligencePermissions.CodalOperations.Execute);

            group.MapPost("/codal/capital-increase-backfill-test",
                (IJobService jobService, IHostEnvironment environment) =>
                {
                    const int startPage = 299;                    
                    const int endPage = 1;
                    string jobId = jobService.Enqueue<CodalBackgroundJob>(
                        environment.IsDevelopment() ? "development" : "default",
                        job => job.RunCapitalIncreaseBackfillChunkAsync(
                            startPage,
                            endPage,
                            CancellationToken.None));
                    return Results.Ok(new
                    {
                        jobId,
                        startPage,
                        endPage,
                        message = "Capital increase backfill queued."
                    });
                })
                .RequirePermission(
                MarketIntelligencePermissions.CodalOperations.Execute);
            ////////////////////////////
            group.MapPost("/codal/symbol-backfill", IResult
                     (CodalSymbolBackfillRequest request, IJobService jobService) =>
                {
                    if (
                        string.IsNullOrWhiteSpace(
                            request.Symbol) ||
                        string.IsNullOrWhiteSpace(
                            request.FromDate) ||
                        string.IsNullOrWhiteSpace(
                            request.ToDate))
                    {
                        return Results.BadRequest(
                            new
                            {
                                message =
                                    "Symbol, fromDate and toDate are required.",
                            });
                    }

                    string symbol =
                        request.Symbol.Trim();

                    string fromDate =
                        request.FromDate.Trim();

                    string toDate =
                        request.ToDate.Trim();

                    if (
                        string.Compare(
                            fromDate,
                            toDate,
                            StringComparison.Ordinal) > 0)
                    {
                        return Results.BadRequest(
                            new
                            {
                                message =
                                    "fromDate cannot be after toDate.",
                            });
                    }

                    string jobId =
                        jobService.Enqueue<CodalBackgroundJob>(
                            job =>
                                job.RunSymbolBackfillAsync(
                                    symbol,
                                    fromDate,
                                    toDate));

                    return Results.Accepted(
                        value: new
                        {
                            jobId,
                            message =
                                "Targeted Codal backfill queued.",
                        });
                }).WithName("QueueCodalSymbolBackfill")
                  .WithSummary("Queues targeted Codal backfill for one symbol and date range")
                  .RequirePermission(MarketIntelligencePermissions
                          .CodalOperations
                          .Execute);

            group.MapPost("/codal/insight-symbol-backfill",
                (CodalSymbolBackfillRequest request,
                 IJobService jobService) =>
                {
                    if (string.IsNullOrWhiteSpace(request.Symbol) ||
                        string.IsNullOrWhiteSpace(request.FromDate) ||
                        string.IsNullOrWhiteSpace(request.ToDate))
                    {
                        return Results.BadRequest(new
                        {
                            message = "Symbol, fromDate and toDate are required."
                        });
                    }

                    string symbol = request.Symbol.Trim();
                    string fromDate = request.FromDate.Trim();
                    string toDate = request.ToDate.Trim();

                    if (string.Compare(
                            fromDate,
                            toDate,
                            StringComparison.Ordinal) > 0)
                    {
                        return Results.BadRequest(new
                        {
                            message = "fromDate cannot be after toDate."
                        });
                    }

                    string jobId =
                        jobService.Enqueue<CodalBackgroundJob>(
                            job => job.RunInsightSymbolBackfillAsync(
                                symbol,
                                fromDate,
                                toDate));

                    return Results.Accepted(value: new
                    {
                        jobId,
                        message = "Insight Codal backfill queued."
                    });
                })
                .WithName("QueueCodalInsightSymbolBackfill")
                .WithSummary(
                    "Queues monthly activity and investment financial statement backfill")
                .RequirePermission(
                    MarketIntelligencePermissions
                        .CodalOperations
                        .Execute);
            group.MapPost("/codal/monthly-capital/backfill",
                IResult (IJobService jobService) =>
                {
                    DateTime fromDate = new(
                        2020, 3, 20, 0, 0, 0,
                        DateTimeKind.Unspecified);
                    DateTime toDate = DateTime.Today;
                    string jobId = jobService.Enqueue<CodalBackgroundJob>(
                        job => job.RunMonthlyCapitalBackfillAsync(
                            fromDate,
                            toDate,
                            CancellationToken.None));
                    return Results.Accepted(
                        value: new
                        {
                            jobId,
                            fromDate = fromDate.ToString(
                                "yyyy-MM-dd",
                                System.Globalization.CultureInfo.InvariantCulture),
                            toDate = toDate.ToString(
                                "yyyy-MM-dd",
                                System.Globalization.CultureInfo.InvariantCulture),
                            message = "Monthly capital backfill queued."
                        });
                })
                .WithName("QueueMonthlyCapitalBackfill")
                .WithSummary("Backfills monthly registered and unregistered capital")
                .RequireAuthorization();

            group.MapPost("/codal/historical-rebuild", 
                  IResult (IJobService jobService) =>    {
                      string jobId = jobService.Enqueue<CodalBackgroundJob>(
                             job => job.RunHistoricalRebuildAsync());

                    return Results.Accepted(
                        value: new
                        {
                            jobId,
                            message = "Codal historical rebuild queued.",});
                  }).WithName("QueueCodalHistoricalRebuild")
                    .WithSummary("Queues full Codal historical rebuild from 1400/08/08 to current date")
                    .RequirePermission(MarketIntelligencePermissions
                            .CodalOperations
                            .Execute);
            group.MapPost("/codal/disclosures-only",
                    (CodalDisclosuresOnlyRequest request, IJobService jobService) =>
                  {
                    if (string.IsNullOrWhiteSpace(request.FromDate) ||
                        string.IsNullOrWhiteSpace(request.ToDate))
                    {
                        return Results.BadRequest(new
                          {
                             message = "FromDate and ToDate are required."
                          });
                    }

                    string fromDate = request.FromDate.Trim();
                    string toDate = request.ToDate.Trim();

                    string jobId = jobService.Enqueue<CodalBackgroundJob>(
                       job => job.RunDisclosuresOnlyAsync(fromDate, toDate));

                    return Results.Accepted(value: new
                       {
                         jobId,
                         message = "Disclosures-only job queued."
                       });
               })
                 .WithName("QueueCodalDisclosuresOnly")
                 .WithSummary("Collects selected Codal disclosures without processing reports")
                 .RequirePermission(
                MarketIntelligencePermissions.CodalOperations.Execute);
            group.MapPost("/codal/symbol-backfill/direct", async Task<IResult> (
                  CodalSymbolBackfillRequest request,
                  [FromServices] ICodalCollectorService codalCollectorService,
                  CancellationToken cancellationToken) =>
                    {
                      if (
                           string.IsNullOrWhiteSpace(request.Symbol) ||
                           string.IsNullOrWhiteSpace(request.FromDate) ||
                           string.IsNullOrWhiteSpace(request.ToDate))
                      {
                        return Results.BadRequest(
                            new
                                 {
                                    message = "Symbol, fromDate and toDate are required.",
                                 });
                      }

                      string symbol = request.Symbol.Trim();

                      string fromDate = request.FromDate.Trim();

                      string toDate = request.ToDate.Trim();

                      if (string.Compare(fromDate, toDate, StringComparison.Ordinal) > 0)
                           {
                              return Results.BadRequest(
                                 new
                                    {
                                       message = "fromDate cannot be after toDate.",
                                    });
                           }

                  await codalCollectorService.CollectSymbolBackfillAsync(
                               symbol,
                               fromDate,
                               toDate,
                               cancellationToken);

                   return Results.Ok(new
                                          {
                                             message = "Targeted Codal backfill completed.",
                                          });
            }).WithName("RunCodalSymbolBackfill")
              .WithSummary("Runs targeted Codal backfill directly for one symbol and date range")
              .RequirePermission(
                   MarketIntelligencePermissions
                   .CodalOperations
                   .Execute);

            group.MapGet("/company-profiles", async Task<IResult> (
                 MarketIntelligenceDbContext dbContext,
                 CancellationToken cancellationToken) =>
            {
               List<CompanyProfileLookupItem> profiles =
                  await dbContext.Database
                     .SqlQueryRaw<CompanyProfileLookupItem>(
                          """
                          SELECT
                              CompanyId,
                              Symbol,
                              NormalizedSymbol,
                              CompanyName,
                              NormalizedName,
                              InstrumentId,
                              InsCode,
                              Isin,
                              Isic,
                              YVal,
                              TradeDate,
                              FirstDailyPriceDate, 
                              LastDailyPriceRunAt,
                              MonthlyPeriodEndDate,
                              CAST(MonthlyReportingType AS int) AS MonthlyReportingType,
                              MonthlyReportCountSince1398,
                              MonthlyPublishDateTime
                          FROM marketintelligence.CompanyProfileView
                          """)
                     .ToListAsync(cancellationToken);

               return Results.Ok(profiles);
            });
            group.MapGet("/subscriptions/companies",
                async Task<IResult> (
                    string search,
                    int purpose,
                    MarketIntelligenceDbContext dbContext,
                    CancellationToken cancellationToken) =>
            {
                search = search?.Trim() ?? string.Empty;

                if (purpose is not (1 or 2))
                    return Results.BadRequest("Invalid purpose.");

                if (search.Length < 2)
                    return Results.Ok(Array.Empty<object>());

                // Normalize search using the existing SQL function
                string normalizedSearch = await dbContext.Database
                    .SqlQuery<string>(
                        $"SELECT dbo.NormalizeForMatch({search}) AS [Value]")
                    .SingleAsync(cancellationToken);

                var companies = dbContext.Database
                    .SqlQuery<SubscriptionCompanySearchRow>($"""
        SELECT
            CompanyId,
            Symbol,
            CompanyName,
            NormalizedSymbol,
            NormalizedName
        FROM marketintelligence.MasterInfo
        """);

                var filtered = companies.Where(x =>
                    (x.NormalizedSymbol.Contains(normalizedSearch)) ||
                    (x.NormalizedName != null &&
                     x.NormalizedName.Contains(normalizedSearch)));
                if (purpose == 2)
                {
                    string[] fixedSymbols =[NormalizeForMatch("شستا"),
                                            NormalizeForMatch("وغدیر"),
                                            NormalizeForMatch("وبانک")
                                           ];
                    filtered = filtered.Where(x =>
                        !fixedSymbols.Contains(x.NormalizedSymbol) &&
                        dbContext.InvestmentPortfolioPositions
                            .Any(p => p.ParentCompanyId == x.CompanyId));
                }
                var result = await filtered
                    .OrderByDescending(x => x.Symbol == search)
                    .ThenByDescending(x => x.Symbol.StartsWith(search))
                    .ThenBy(x => x.Symbol)
                    .Take(20)
                    .ToListAsync(cancellationToken);
                return Results.Ok(result);                
            })
              .RequireAuthorization();
            ////////////////////
            group.MapPost("/codal/reprocess-disclosures",
                (long[] tracingNos, IJobService jobService, IHostEnvironment environment) =>
                {
                    if (tracingNos is null || tracingNos.Length == 0)
                    {
                        return Results.BadRequest("TracingNos are required.");
                    }
                    if (tracingNos.Any(x => x <= 0))
                    {
                        return Results.BadRequest("Invalid TracingNo.");
                    }
                    long[] targets = tracingNos
                    .Distinct()
                    .ToArray();
                    string jobId = jobService.Enqueue<CodalBackgroundJob>(
                        environment.IsDevelopment() ? "development" : "default",
                        job => job.RunReprocessDisclosuresAsync(
                            targets,
                            CancellationToken.None));
                    return Results.Ok(new
                    {
                        jobId,
                        totalDisclosures = targets.Length,
                        message = "Disclosure reprocessing queued."
                    });
                })
                .WithName("ReprocessCodalDisclosures")
                .RequirePermission(
                MarketIntelligencePermissions.CodalOperations.Execute);
            group.MapPost("/codal/parse-pending",
                (IJobService jobService, IConfiguration configuration) =>
                {
                    string queue =
                    configuration["HangfireOptions:ParsePendingQueue"]
                    ?? "default";
                    string jobId =
                    jobService.Enqueue<CodalBackgroundJob>(
                        queue,
                        job => job.RunParsePendingAsync(CancellationToken.None));
                })
                .RequirePermission(MarketIntelligencePermissions
                .CodalOperations
                .Execute);

            group.MapPost("/tsetmc/prices/backfill/{instrumentId:int}",
                  async Task<IResult> (int instrumentId,
                        PriceHistoryCollectorService collectorService,
                        CancellationToken cancellationToken) =>
            {
                var result = await collectorService
                      .BackfillInstrumentAsync(instrumentId, cancellationToken)
                      .ConfigureAwait(false);

                int inserted = result.Inserted;

                return Results.Ok(new
                         { instrumentId, inserted });
            });
            group.MapPost("/tsetmc/prices/backfill-missing",
                async Task<IResult> (
                    PriceHistoryCollectorService collectorService,
                    CancellationToken cancellationToken) =>
            {
                int completed =
                    await collectorService.BackfillMissingInstrumentsAsync(
                    cancellationToken);

                return Results.Ok(new
                 {
                   completed
                 });
            });
            group.MapPost("/tsetmc/prices/repair-missing-date",
                async Task<IResult> (
                    DateOnly tradeDate,
                    PriceHistoryCollectorService collectorService,
                    CancellationToken cancellationToken) =>
            {
                var result =
                    await collectorService.RepairMissingTradeDateAsync(
                    tradeDate,
                    cancellationToken).ConfigureAwait(false);

                return Results.Ok(new
                 {
                   tradeDate,
                   processed = result.Processed,
                   inserted = result.Inserted
                 });
            }).RequirePermission(
                MarketIntelligencePermissions
                .CodalOperations
                .Execute);

            group.MapGet("/benchmark/tsetmc/test/{insCode}",
    async Task<IResult> (
        string insCode,
        TsetmcBenchmarkReader reader,
        CancellationToken cancellationToken) =>
    {
        IReadOnlyCollection<TsetmcBenchmarkPriceRow> rows =
            await reader
                .GetHistoryAsync(
                    insCode,
                    cancellationToken)
                .ConfigureAwait(false);

        return Results.Ok(
            rows
                .OrderByDescending(x => x.TradeDate)
                .Take(10));
    });
            group.MapPost("/benchmark/sync",
    async Task<IResult> (
        BenchmarkPriceCollectorService collectorService,
        CancellationToken cancellationToken) =>
    {
        BenchmarkSyncResult result =
            await collectorService
                .SyncTsetmcIncrementalAsync(cancellationToken)
                .ConfigureAwait(false);

        return Results.Ok(result);
    });
            

            ////////////////////
            ///// TO DO: Remove after CompanyId + Insight pipeline is fully integrated.
            ///////////////////////////////////
            group.MapGet("/insights/test-sales-record", async (
                  string symbol,
                  string periodEndDate,
                  SalesRecordBrokenDetector detector,
                  CancellationToken cancellationToken) =>
                  {
                     SalesRecordBrokenResult? result =
                         await detector.DetectAsync(
                            symbol,
                            periodEndDate,
                            cancellationToken);

                     return result is null
                       ? Results.NotFound(
                              new
                                  {
                                     symbol,
                                     periodEndDate,
                                     message = "No 12-month sales record was detected."
                                  })
                       : Results.Ok(result);
                  })
                  .WithName("TestSalesRecordBroken")
                  .WithSummary("Tests the SalesRecordBroken insight detector")
                  .RequirePermission(MarketIntelligencePermissions
                                     .CodalOperations
                                     .Execute);
            group.MapGet("/companies/test-resolve", async (
                  string symbol,
                  ICompanyRegistry companyRegistry,
                  CancellationToken cancellationToken) =>
                    {
                       CompanyIdentity? company = await companyRegistry.FindBySymbolAsync(
                          symbol, cancellationToken);

                       return company is null
                           ? Results.NotFound(new
                                  {
                                     symbol,
                                     message = "Company was not found."
                                  })
                           : Results.Ok(company);
                    }).WithName("TestCompanyResolve")
                      .WithSummary("Tests company resolution by symbol")
                      .RequirePermission(MarketIntelligencePermissions
                                         .CodalOperations
                                         .Execute);
            // TO DO: Remove after CompanyId historical backfill is completed.
            group.MapPost("/companies/backfill-company-id",
                async (
                    CompanyIdBackfillService backfillService,
                    CancellationToken cancellationToken) =>
                {
                    CompanyIdBackfillResult result =
                        await backfillService.RunAsync(
                            cancellationToken);

                    return Results.Ok(result);
                })
                .WithName("BackfillDisclosureCompanyIds")
                .WithSummary(
                    "Backfills CompanyId for historical disclosures")
                .RequirePermission(
                    MarketIntelligencePermissions
                        .CodalOperations
                        .Execute);
            group.MapGet("/portfolio/rebuild/plan",
                async (
                    PortfolioHistoryRebuildService rebuildService,
                    CancellationToken cancellationToken) =>
                {
                    PortfolioHistoryRebuildPlan plan =
                        await rebuildService.BuildPlanAsync(
                            cancellationToken);

                    return Results.Ok(plan);
                })
                .WithName("GetPortfolioRebuildPlan")
                .WithSummary("Builds a dry-run plan for portfolio history rebuild")
                .RequirePermission(
                    MarketIntelligencePermissions
                        .CodalOperations
                        .Execute);
            group.MapPost("/portfolio/rebuild",
                async Task<IResult> (
                    PortfolioHistoryRebuildService rebuildService,
                    IJobService jobService,
                    CancellationToken cancellationToken) =>
                {
                    PortfolioHistoryRebuildCompany[] companies =
                        await rebuildService.BuildUniverseAsync(
                            cancellationToken);

                    if (companies.Length == 0)
                    {
                        return Results.BadRequest(
                            new
                            {
                                message =
                                    "Portfolio rebuild universe is empty."
                            });
                    }

                    string jobId =
                        jobService.Enqueue<PortfolioHistoryRebuildService>(
                            service =>
                                service.RebuildAsync(
                                    companies,
                                    CancellationToken.None));

                    return Results.Accepted(
                        value: new
                        {
                            jobId,
                            companyCount = companies.Length,
                            message =
                                "Portfolio history rebuild queued."
                        });
                })
                .WithName("RebuildPortfolioHistory")
                .WithSummary(
                    "Queues a company-by-company portfolio history rebuild")
                .RequirePermission(
                    MarketIntelligencePermissions
                        .CodalOperations
                        .Execute);

            


            //////////////////////////////
            // End of To do Remove
            ///////////////////////
            group.MapGet("/codal/jobs/{jobId}/status", (string jobId) =>
                {
                    using var connection = JobStorage.Current.GetConnection();

                    var jobData = connection.GetJobData(jobId);

                    if (jobData is null)
                    {
                        return Results.NotFound(
                            new
                            {
                                jobId,
                                message = "Job not found."
                            });
                    }

                    var state = connection.GetStateData(jobId);

                    return Results.Ok(
                        new
                        {
                            jobId,
                            status = state?.Name ?? "Unknown",
                            reason = state?.Reason,
                            createdAt = jobData.CreatedAt
                        });
                }).RequirePermission(MarketIntelligencePermissions
                                    .CodalOperations
                                    .Execute);
            group.MapPost("/insights/sales-performance/rebuild/{companyId:int}",
                async Task<IResult> (
                    int companyId,
                    MarketIntelligenceDbContext dbContext,
                    SalesPerformanceSnapshotService snapshotService,
                    CancellationToken cancellationToken) =>
                {
                    if (companyId <= 0)
                    {
                        return Results.BadRequest("Invalid CompanyId.");
                    }
                    var periods = await dbContext.MonthlyActivitySummaries
                       .AsNoTracking()
                       .Where(x =>
                           x.CompanyId == companyId &&
                           x.PeriodAmount.HasValue &&
                           x.PeriodEndDate.Length >= 7)
                       .Select(x => x.PeriodEndDate)
                       .Distinct()
                       .OrderBy(x => x)
                       .ToListAsync(cancellationToken);
                    if (periods.Count == 0)
                    {
                        return Results.NotFound("No valid summaries found.");
                    }
                    int rebuilt = 0;
                    foreach (string period in periods)
                    {
                        var snapshot = await snapshotService.RebuildAsync(
                            companyId,
                            period,
                            cancellationToken);
                        if (snapshot is not null)
                        {
                            rebuilt++;
                        }
                    }
                    return Results.Ok(new
                    {
                        companyId,
                        totalPeriods = periods.Count,
                        rebuilt,
                        skipped = periods.Count - rebuilt
                    });
                })
                .WithName("RebuildCompanySalesPerformanceSnapshots")
                .WithSummary("Rebuilds sales performance snapshots for a company")
                .RequirePermission(
                MarketIntelligencePermissions.CodalOperations.Execute);

            group.MapPost("/insights/sales-performance/rebuild-missing",
                       (IJobService jobService) =>
                       {
                         string jobId =
                                  jobService.Enqueue<SalesPerformanceSnapshotRebuildJob>(
                                  job => job.RunMissingAsync(0, CancellationToken.None));

                return Results.Accepted(
                        value: new
                            {
                               jobId,
                               message = "Sales performance missing snapshots rebuild queued.",
                            });
             }).WithName("RebuildMissingSalesPerformanceSnapshots")
               .WithSummary("Rebuilds missing sales performance snapshots")
               .RequirePermission(MarketIntelligencePermissions
                                  .CodalOperations
                                  .Execute);
            group.MapPost("/codal/companies/sync", async Task<IResult> (
                       CodalCompanyReferenceSyncService syncService,
                       CancellationToken cancellationToken) =>
                { await syncService
                           .SyncAsync(cancellationToken)
                           .ConfigureAwait(false);

                  return Results.Ok( new
                                        {
                                           message = "Codal companies synchronized successfully."
                                        });
                });
            /////////

            group.MapPost("/portfolio/holding-history/rebuild",
                async Task<IResult> (
                    RebuildHoldingHistoryRequest request,
                    PortfolioHoldingHistoryRebuildService rebuildService,
                    CancellationToken cancellationToken) =>
                {
                    if(request.ParentCompanyId <= 0)
                    {
                        return Results.BadRequest(new
                        {
                            message = "Invalid holding history rebuild request."
                        });
                    }
                    try
                    {

                        int processedMonths = await rebuildService.RebuildAsync(
                            request.ParentCompanyId,
                            cancellationToken);
                        if (processedMonths == 0)
                        {
                            return Results.NotFound(new
                            {
                                message = "No portfolio reports found in the requested range."
                            });
                        }

                        return Results.Ok(new
                        {
                            parentCompanyId = request.ParentCompanyId,
                            processedMonths,
                            message = "Holding history rebuilt successfully."
                        });
                    }
                    catch (ArgumentException ex)
                    {
                        return Results.BadRequest(new
                        {
                            message = ex.Message
                        });
                    }

                })
                .WithName("RebuildPortfolioHoldingHistory")
                .WithSummary("Rebuilds holding history from existing monthly portfolio positions")
                .RequirePermission(
                    MarketIntelligencePermissions.CodalOperations.Execute);

            group.MapPost("/portfolio/holding-history/rebuild-all",
    (
        IJobService jobService,
        [Microsoft.AspNetCore.Mvc.FromBody(
            EmptyBodyBehavior =
                Microsoft.AspNetCore.Mvc.ModelBinding
                    .EmptyBodyBehavior.Allow)]
        int[]? companyIds = null
    ) =>
    {
        if (companyIds is not null &&
            (companyIds.Length == 0 ||
             companyIds.Any(x => x <= 0)))
        {
            return Results.BadRequest(new
            {
                message = "Invalid company IDs."
            });
        }

        string jobId = companyIds is null
            ? jobService.Enqueue<PortfolioHoldingHistoryBatchRebuildService>(
                service => service.RunAsync(
                    CancellationToken.None))
            : jobService.Enqueue<PortfolioHoldingHistoryBatchRebuildService>(
                service => service.RunForCompaniesAsync(
                    companyIds,
                    CancellationToken.None));

        return Results.Accepted(
            value: new
            {
                jobId,
                companyCount = companyIds?.Distinct().Count(),
                message = "Holding history batch rebuild queued."
            });
    })
    .WithName("RebuildAllPortfolioHoldingHistories")
    .WithSummary(
        "Queues holding history rebuild for all eligible or selected holding companies")
    .RequirePermission(
        MarketIntelligencePermissions.CodalOperations.Execute);

            group.MapPost("/portfolio/holding-assets/bootstrap",
                  async (
                          PortfolioHoldingAssetBootstrapService bootstrapService,
                          CancellationToken cancellationToken) =>
                    {
                       PortfolioHoldingAssetBootstrapResult result =
                           await bootstrapService.RunAsync(cancellationToken);

                  return Results.Ok(result);
                }).WithName("BootstrapPortfolioHoldingAssets")
                  .WithSummary("Creates portfolio holding assets from existing company aliases")
                  .RequirePermission(MarketIntelligencePermissions
                                     .CodalOperations
                                     .Execute);
            //////////////
            group.MapPost("/portfolio-valuation/backfill-test/{companyId:int}",
                async Task<IResult> (
                    int companyId,
                    PortfolioValuationBackfillService backfillService,
                    CancellationToken cancellationToken) =>
                {
                    if (companyId <= 0)
                    {
                        return Results.BadRequest("Invalid companyId.");
                    }

                    int processed = await backfillService.RunAsync(
                        DateOnly.FromDateTime(DateTime.Today),
                        companyId,
                        cancellationToken);

                    return Results.Ok(new
                    {
                        CompanyId = companyId,
                        Processed = processed,
                        DiagnosticVersion = "Backfill-V3"
                    });
                })
                .WithName("BackfillPortfolioValuationTest")
                .WithSummary("Test portfolio valuation backfill for one company")
                .RequirePermission(
                    MarketIntelligencePermissions.CodalOperations.Execute);
            /////////////

            group.MapPost("/portfolio-valuation/backfill-all",
                (IJobService jobService, IHostEnvironment environment) =>
                {
                    string queue = environment.IsDevelopment()
                       ? "development"
                       : "default";
                    string jobId = jobService.Enqueue<PortfolioValuationBackgroundJob>(
                       queue,
                       job => job.RunAllAsync(CancellationToken.None));

                    return Results.Accepted(
                        value: new
                        {
                            JobId = jobId,
                            Message = "Portfolio valuation backfill queued."
                        });
                })
                .WithName("BackfillAllPortfolioValuations")
                .WithSummary("Queues portfolio valuation backfill for all eligible companies")
                .RequirePermission(
                    MarketIntelligencePermissions.CodalOperations.Execute);

            ////////////////
            group.MapPost("/portfolio-valuation/incremental-test/{companyId:int}",
                async (
                    int companyId,
                    PortfolioValuationIncrementalService service,
                    CancellationToken cancellationToken) =>
                {
                    DateTimeOffset iranNow =
                        TimeZoneInfo.ConvertTimeBySystemTimeZoneId(
                            DateTimeOffset.UtcNow,
                            "Iran Standard Time");

                    DateOnly evaluationDate =
                        DateOnly.FromDateTime(iranNow.DateTime);

                    int processed = await service.RunAsync(
                        evaluationDate,
                        companyId,
                        cancellationToken);

                    return Results.Ok(new
                    {
                        companyId,
                        evaluationDate,
                        processed
                    });
                })
                .RequirePermission(
                    MarketIntelligencePermissions.CodalOperations.Execute);
            ///////////////
            group.MapPost("/portfolio/ownership-monthly/test",
                async Task<IResult> (
                    int parentCompanyId,
                    PortfolioOwnershipMonthlyRebuildService service,
                    CancellationToken cancellationToken) =>
                         {
                             int processed = await service.RunAsync(
                                 parentCompanyId,
                                 cancellationToken);
                             return Results.Ok(new
                             {
                                 parentCompanyId,
                                 processedSnapshots = processed,
                                 message = "Ownership monthly snapshots calculated."
                             });
                         })
                .WithName("TestPortfolioOwnershipMonthly")
                .RequirePermission(
                    MarketIntelligencePermissions.CodalOperations.Execute);
            ///////////////
            group.MapGet("/insights/sales-performance/rebuild-status",  async (
                  MarketIntelligenceDbContext dbContext,
                  CancellationToken cancellationToken) =>
                {
                  int total = await dbContext
                         .MonthlyActivitySummaries
                         .AsNoTracking()
                         .Where(x =>
                                     x.CompanyId.HasValue &&
                                     x.PeriodAmount.HasValue &&
                                     x.PeriodEndDate.Length >= 7)
                         .Select(x => new
                                        {
                                           CompanyId = x.CompanyId!.Value,
                                           x.PeriodEndDate,
                                        })
                         .Distinct()
                         .CountAsync(cancellationToken);

                int completed = await dbContext.SalesPerformanceSnapshots
                         .AsNoTracking()
                         .CountAsync(cancellationToken);

                int remaining = Math.Max(total - completed, 0);

                decimal progressPercent = total == 0
                      ? 100m
                      : Math.Round(completed * 100m / total, 0);

            return Results.Ok(new
                 {
                    total,
                    completed,
                    remaining,
                    progressPercent,
                    isComplete = remaining == 0,
                 });
             }).WithName("GetSalesPerformanceRebuildStatus")
               .WithSummary("Gets sales performance snapshot rebuild progress")
               .RequirePermission(MarketIntelligencePermissions
                                  .CodalOperations
                                  .Execute);
            group.MapPost("/portfolio-valuation/incremental-all",
               (IJobService jobService) =>
               {
                   string jobId =
                    jobService.Enqueue<PortfolioValuationIncrementalBackgroundJob>(
                        job => job.RunAllAsync(CancellationToken.None));

                return Results.Accepted(value: new
                {
                    jobId,
                    message = "Portfolio valuation incremental queued."
                });
            })
               .RequirePermission(MarketIntelligencePermissions.CodalOperations.Execute);
            group.MapGet("/codal/data-quality", async (
                                              int? coverageYears,
                                              CodalDataQualityAuditService auditService,
                                              CancellationToken cancellationToken) =>
            {
                int requestedYears = coverageYears ?? 5;

                if (requestedYears is < 1 or > 20)
                {
                    return Results.BadRequest(
                       new
                       {
                           message = "Coverage years must be between 1 and 20.",
                       });
                }

                CodalDataQualityReport report = await auditService.RunAsync(
                         coverageYears: requestedYears,
                         cancellationToken: cancellationToken);

                return Results.Ok(report);
            }).WithName("GetCodalDataQuality")
              .WithSummary("Audits Codal disclosure and monthly summary data quality")
              .RequirePermission(MarketIntelligencePermissions
              .CodalOperations
              .Execute);

            group.MapGet("/reference/industries",
                async (
                    string? mode,
                    MarketIntelligenceDbContext dbContext,
                    CancellationToken cancellationToken) =>
                {
                    string sql = mode?.Trim().ToUpperInvariant() switch
                    {
                        "PORTFOLIO" => """
                            SELECT DISTINCT
                                RTRIM(ind.IndustryId) AS IndustryId,
                                ind.IndustryName,
                                RTRIM(grp.IndustryGroupId) AS IndustryGroupId,
                                grp.IndustryGroupName
                            FROM marketintelligence.PortfolioPerformanceSnapshots p
                            INNER JOIN marketintelligence.CompanyIndustries ci
                                ON ci.CompanyId = p.CompanyId
                            INNER JOIN dbo.Industries ind
                                ON ind.IndustryId = ci.IndustryId
                            LEFT JOIN dbo.IndustryGroups grp
                                ON grp.IndustryGroupId = ci.IndustryGroupId
                                AND grp.IndustryId = ci.IndustryId
                            WHERE p.PeriodEndDate >= '1399/01/01'
                            """,

                        "SALES" => """
                            SELECT DISTINCT
                                RTRIM(ind.IndustryId) AS IndustryId,
                                ind.IndustryName,
                                RTRIM(grp.IndustryGroupId) AS IndustryGroupId,
                                grp.IndustryGroupName
                            FROM marketintelligence.SalesPerformanceSnapshots s
                            INNER JOIN marketintelligence.CompanyIndustries ci
                                ON ci.CompanyId = s.CompanyId
                            INNER JOIN dbo.Industries ind
                                ON ind.IndustryId = ci.IndustryId
                            LEFT JOIN dbo.IndustryGroups grp
                                ON grp.IndustryGroupId = ci.IndustryGroupId
                                AND grp.IndustryId = ci.IndustryId
                            WHERE s.PeriodEndDate >= '1399/01/01'
                            """,

                        _ => """
                            SELECT
                                RTRIM(ind.IndustryId) AS IndustryId,
                                ind.IndustryName,
                                RTRIM(grp.IndustryGroupId) AS IndustryGroupId,
                                grp.IndustryGroupName
                            FROM dbo.Industries ind
                            LEFT JOIN dbo.IndustryGroups grp
                                ON grp.IndustryId = ind.IndustryId
                            """
                    };
                       
                var rows = await dbContext.Database
                         .SqlQueryRaw<IndustryReferenceRow>(sql)
                         .ToListAsync(cancellationToken);
                       
                var result = rows
                    .GroupBy(x => new
                    {
                        x.IndustryId,
                        x.IndustryName
                    })
                    .OrderBy(x => x.Key.IndustryName)
                    .Select(x => new
                    {
                        x.Key.IndustryId,
                        x.Key.IndustryName,
                        Groups = x
                        .Where(g => g.IndustryGroupId != null)
                        .OrderBy(g => g.IndustryGroupName)
                        .Select(g => new
                        {
                            g.IndustryGroupId,
                            g.IndustryGroupName
                        })
                        .ToList()
                    })
                    .ToList();
        return Results.Ok(result);
    })
    .WithName("GetMarketIntelligenceIndustries")
    .WithSummary("Gets industries and industry groups")
    .RequirePermission(
        MarketIntelligencePermissions.Disclosures.View);

            var jobManager = endpoints.ServiceProvider
                                      .GetService<IRecurringJobManager>();
            
            if (jobManager is not null)
            {
                jobManager.AddOrUpdate(
                    "market-intelligence-company-reference-sync",                    
                    Job.FromExpression<CompanyReferenceSyncJob>(
                        job => job.RunAsync(
                            CancellationToken.None)),
                    "0 7 * * *",
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.FindSystemTimeZoneById(
                            "Iran Standard Time"),});
                jobManager.AddOrUpdate(
                    "market-intelligence-codal-incremental",
                    Job.FromExpression<CodalBackgroundJob>(
                        job => job.RunScheduledIncrementalAsync(
                            CancellationToken.None)),
                    "*/5 * * * *",
                    new RecurringJobOptions
                    {
                        TimeZone = TimeZoneInfo.Utc,
                    });
                
                jobManager.AddOrUpdate(
                    "market-intelligence-tsetmc-incremental-morning",
                    Job.FromExpression<TsetmcBackgroundJob>(
                        job => job.RunIncrementalAsync(
                            CancellationToken.None)),
                    "3,13,23,33,43,53 9-11 * * 0-3,6",
                    new RecurringJobOptions
                    {
                        TimeZone =
                            TimeZoneInfo.FindSystemTimeZoneById(
                                "Iran Standard Time"),
                    });
                jobManager.AddOrUpdate(
                    "market-intelligence-tsetmc-incremental-noon",
                    Job.FromExpression<TsetmcBackgroundJob>(
                        job => job.RunIncrementalAsync(
                            CancellationToken.None)),
                    "3,13,23 12 * * 0-3,6",
                    new RecurringJobOptions
                    {
                        TimeZone =
                            TimeZoneInfo.FindSystemTimeZoneById(
                                "Iran Standard Time"),
                    });
                jobManager.AddOrUpdate(
                    "market-intelligence-tsetmc-incremental-with-share-changes",
                    Job.FromExpression<TsetmcBackgroundJob>(
                        job => job.RunPriceIncrementalWithShareChangesAsync(
                            CancellationToken.None)),
                    "33 12 * * 0-3,6",
                    new RecurringJobOptions
                    {
                        TimeZone =
                            TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time"),
                    });
                jobManager.AddOrUpdate(
                    "market-intelligence-tsetmc-incremental-after-market",
                    Job.FromExpression<TsetmcBackgroundJob>(
                        job => job.RunIncrementalAsync(
                            CancellationToken.None)),
                    "0 19,23 * * 0-3,6",
                    new RecurringJobOptions
                    {
                        TimeZone =
                            TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time"),
                    });
                jobManager.AddOrUpdate(
                    "market-intelligence-benchmark-tgju-incremental",
                    Job.FromExpression<BenchmarkBackgroundJob>(
                        job => job.RunTgjuIncrementalAsync(
                            CancellationToken.None)),
                    "31,59 * * * *",
                    new RecurringJobOptions 
                    {
                      TimeZone = TimeZoneInfo.FindSystemTimeZoneById("Iran Standard Time"),
                    });

                jobManager.AddOrUpdate(
                    "market-intelligence-benchmark-tsetmc-index-incremental",
                    Job.FromExpression<BenchmarkBackgroundJob>(
                        job => job.RunTsetmcIndexIncrementalAsync(
                            CancellationToken.None)),
                    "1,11,21,31,41,51 9-12 * * 0-3,6",
                    new RecurringJobOptions
                    {
                        TimeZone =
                            TimeZoneInfo.FindSystemTimeZoneById(
                                "Iran Standard Time"),
                    });

            }


        }
        public sealed class IndustryReferenceRow
        {
            public string IndustryId { get; set; } = string.Empty;

            public string IndustryName { get; set; } = string.Empty;

            public string? IndustryGroupId { get; set; }

            public string? IndustryGroupName { get; set; }
        }
        public sealed record CompanyProfileLookupItem(
            int CompanyId,
            string Symbol,
            string? NormalizedSymbol,
            string? CompanyName,
            string? NormalizedName,
            int InstrumentId,
            string? InsCode,
            string? Isin,
            string? Isic,
            string? YVal,
            DateTime? TradeDate,
            DateTime? FirstDailyPriceDate,
            string? LastDailyPriceRunAt,
            string? MonthlyPeriodEndDate,
            int? MonthlyReportingType,
            int MonthlyReportCountSince1398,
            DateTime? MonthlyPublishDateTime);


    }

#pragma warning restore S2094
}



// Cron format:  فرمت زمانبندی جاب
// Minute  Hour  DayOfMonth  Month  DayOfWeek
//
// خواسته                         Cron               معنی
// --------------------------------------------------------------------------------
// هر ۳۰ دقیقه                    */30 * * * *        :00 و :30 هر ساعت
// هر ساعت                        0 * * * *           سر هر ساعت
// روزی یک بار ساعت 8             0 8 * * *           هر روز 08:00
// روزی دو بار                    0 8,18 * * *        هر روز 08:00 و 18:00
// هر روز ساعت 8 و 12 و 16        0 8,12,16 * * *     سه بار در روز
// هر هفته شنبه ساعت 9            0 9 * * 6           شنبه‌ها 09:00
// هر هفته دوشنبه ساعت 10         0 10 * * 1          دوشنبه‌ها
// شنبه تا چهارشنبه ساعت 8        0 8 * * 6-3         بهتر است به دلیل عبور از انتهای هفته جدا نوشته شود
// دوشنبه تا جمعه ساعت 8          0 8 * * 1-5         روزهای کاری متداول
// اول هر ماه ساعت 7              0 7 1 * *           روز اول ماه
// پانزدهم هر ماه ساعت 7          0 7 15 * *          روز 15
// ماهی دو بار                    0 8 1,15 * *        اول و پانزدهم ماه ساعت 8
// آخر هر ماه                     -                   با Cron ساده بهتر است منطق مخصوص داشته باشد
// هر سه ماه، روز اول             0 8 1 */3 *         فصل‌وار
// اول ژانویه هر سال              0 8 1 1 *           سالی یک بار
//
// علائم:
// *      = همه
// */30   = هر 30 واحد
// 5-10   = از 5 تا 10
// 1,15   = 1 و 15
