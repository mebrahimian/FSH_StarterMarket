using FSH.Framework.Shared.Persistence;
using FSH.Modules.MarketIntelligence.Contracts.Dtos;
using Mediator;

namespace FSH.Modules.MarketIntelligence.Contracts.v1.Performance;

public sealed record GetPerformanceSnapshotsQuery(
    string Mode,
    string? Search = null,
    int PageNumber = 1,
    int PageSize = 20,
    string? SortBy = null,
    string? SortDir = null,
    string? IndustryGroupId = null,
    string? IndustryId = null)
    : IQuery<PagedResponse<PerformanceCompanyItemDto>>;