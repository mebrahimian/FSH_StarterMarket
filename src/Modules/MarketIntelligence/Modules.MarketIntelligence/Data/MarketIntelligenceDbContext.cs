using Finbuckle.MultiTenant.Abstractions;
using FSH.Framework.Persistence.Context;
using FSH.Framework.Shared.Multitenancy;
using FSH.Framework.Shared.Persistence;
using FSH.Modules.MarketIntelligence.Data.Views;
using FSH.Modules.MarketIntelligence.Domain;
using FSH.Modules.MarketIntelligence.Domain.Insights;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Modules.MarketIntelligence.Data.Views;
using Modules.MarketIntelligence.Domain;

namespace FSH.Modules.MarketIntelligence.Data;

public sealed class MarketIntelligenceDbContext : BaseDbContext
{
    public const string Schema = "marketintelligence";

    public MarketIntelligenceDbContext(
        IMultiTenantContextAccessor<AppTenantInfo> multiTenantContextAccessor,
        DbContextOptions<MarketIntelligenceDbContext> options,
        IOptions<DatabaseOptions> settings,
        IHostEnvironment environment) : base(multiTenantContextAccessor, options, settings, environment) { }

    public DbSet<Disclosure> Disclosures => Set<Disclosure>();
    public DbSet<MonthlyActivitySummary> MonthlyActivitySummaries =>  Set<MonthlyActivitySummary>();
    public DbSet<PortfolioCompanyAlias> PortfolioCompanyAliases => Set<PortfolioCompanyAlias>();
    public DbSet<InvestmentPortfolioPosition> InvestmentPortfolioPositions => Set<InvestmentPortfolioPosition>();
    public DbSet<FundMonthlyIncome> FundMonthlyIncomes => Set<FundMonthlyIncome>();
    public DbSet<InvestmentPortfolioReportMetadata> InvestmentPortfolioReportMetadata => Set<InvestmentPortfolioReportMetadata>();
    public DbSet<CodalIncrementalScheduleSetting> CodalIncrementalScheduleSettings => Set<CodalIncrementalScheduleSetting>();
    public DbSet<CodalProcessingLog> CodalProcessingLogs => Set<CodalProcessingLog>();
    public DbSet<Insight> Insights => Set<Insight>();
    public DbSet<SalesPerformanceSnapshot> SalesPerformanceSnapshots => Set<SalesPerformanceSnapshot>();
    public DbSet<PortfolioPerformanceSnapshot> PortfolioPerformanceSnapshots => Set<PortfolioPerformanceSnapshot>();
    public DbSet<RealMoneyFlowSnapshot> RealMoneyFlowSnapshots => Set<RealMoneyFlowSnapshot>();
    public DbSet<CompanyMasterView> CompanyMaster => Set<CompanyMasterView>();
    public DbSet<CalculationWorkItem> CalculationWorkItems => Set<CalculationWorkItem>();
    public DbSet<DisclosureStats> DisclosureStats => Set<DisclosureStats>();
    public DbSet<CodalCompanyImport> CodalCompanyImports => Set<CodalCompanyImport>();
    public DbSet<Industry> Industries => Set<Industry>();
    public DbSet<PortfolioHoldingAsset> PortfolioHoldingAssets => Set<PortfolioHoldingAsset>();
    public DbSet<InvestmentPortfolioHoldingPeriod> InvestmentPortfolioHoldingPeriods => Set<InvestmentPortfolioHoldingPeriod>();
    public DbSet<PortfolioOwnershipMonthlySnapshot>PortfolioOwnershipMonthlySnapshots => Set<PortfolioOwnershipMonthlySnapshot>();
    public DbSet<ExternalSourceSetting> ExternalSourceSettings => Set<ExternalSourceSetting>();
    public DbSet<TsetmcInstrument> TsetmcInstruments => Set<TsetmcInstrument>();
    public DbSet<DailyPrice> DailyPrices => Set<DailyPrice>();
    public DbSet<BackgroundJobStatus> BackgroundJobStatuses => Set<BackgroundJobStatus>();
    public DbSet<BenchmarkAsset> BenchmarkAssets => Set<BenchmarkAsset>();
    public DbSet<BenchmarkDailyPrice> BenchmarkDailyPrices => Set<BenchmarkDailyPrice>();
    public DbSet<InstrumentShareChange> InstrumentShareChanges => Set<InstrumentShareChange>();
    public DbSet<CapitalIncreaseEvent> CapitalIncreaseEvents => Set<CapitalIncreaseEvent>();
    public DbSet<InstrumentValuationHistory> InstrumentValuationHistory => Set<InstrumentValuationHistory>();
    public DbSet<PortfolioValuationSnapshot> PortfolioValuationSnapshots => Set<PortfolioValuationSnapshot>();
    public DbSet<UserSubscription> UserSubscriptions => Set<UserSubscription>();
    public DbSet<UserSelectedSymbol> UserSelectedSymbols => Set<UserSelectedSymbol>();
    public DbSet<UserSelectedPortfolioValuationSymbol> UserSelectedPortfolioValuationSymbols => Set<UserSelectedPortfolioValuationSymbol>();
    public DbSet<UserPlanLimit> UserPlanLimits => Set<UserPlanLimit>();
    public DbSet<UserPaymentRequest> UserPaymentRequests => Set<UserPaymentRequest>();
    public DbSet<UserSubscriptionTerm> UserSubscriptionTerms => Set<UserSubscriptionTerm>();
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MarketIntelligenceDbContext).Assembly);
        // base.OnModelCreating runs LAST so BaseDbContext's auto-apply sees
        // fully-configured entities (including HasMany child types like ProductImage).
        base.OnModelCreating(modelBuilder);
    }
    [DbFunction(
    Name = "NormalizeForMatch",
    Schema = "dbo")]
    public static string NormalizeForMatchSql(string value)
    => throw new NotSupportedException();
}
