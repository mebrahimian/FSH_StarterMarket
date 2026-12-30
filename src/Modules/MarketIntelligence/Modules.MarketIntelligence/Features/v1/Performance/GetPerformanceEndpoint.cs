using FSH.Framework.Shared.Identity.Authorization;
using FSH.Modules.MarketIntelligence.Contracts.Authorization;
using FSH.Modules.MarketIntelligence.Contracts.v1.Performance;
using FSH.Modules.MarketIntelligence.Features.v1.UserSubscriptions;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FSH.Modules.MarketIntelligence.Features.v1.Performance;

public static class GetPerformanceEndpoint
{
    internal static void MapGetPerformanceEndpoints(
        this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(
            "/performance/{mode}",
            async (
                string mode,
                string? search,
                int? pageNumber,
                int? pageSize,
                string? sortBy,
                string? sortDir,
                string? industryGroupId,
                string? industryId,
                string? periodMonth,
                IMediator mediator,
                CancellationToken cancellationToken) =>
            {
                if (!IsValidMode(mode))
                {
                    return Results.BadRequest(
                        "Invalid performance mode.");
                }

                periodMonth = string.IsNullOrWhiteSpace(periodMonth)
                    ? null
                    : periodMonth.Trim();

                if (periodMonth is not null &&
                    (periodMonth.Length != 7 ||
                     periodMonth[4] != '/' ||
                     periodMonth.Take(4).Any(c => !char.IsAsciiDigit(c)) ||
                     periodMonth.Skip(5).Any(c => !char.IsAsciiDigit(c)) ||
                     string.CompareOrdinal(periodMonth, "1399/01") < 0 ||
                     string.CompareOrdinal(periodMonth[5..], "01") < 0 ||
                     string.CompareOrdinal(periodMonth[5..], "12") > 0))
                {
                    return Results.BadRequest(
                        "Invalid period month. Expected yyyy/MM.");
                }

                if (string.Equals(
                    mode,
                    "fund",
                    StringComparison.OrdinalIgnoreCase))
                {
                    var selections = await mediator.Send(
                        new GetMySubscriptionSelectionsQuery(),
                        cancellationToken);

                    if (selections.PlanKey != "premium")
                    {
                        return Results.Forbid();
                    }
                }

                var response = await mediator.Send(
                    new GetPerformanceSnapshotsQuery(
                        Mode: mode,
                        Search: search,
                        PageNumber: pageNumber ?? 1,
                        PageSize: pageSize ?? 20,
                        SortBy: sortBy,
                        SortDir: sortDir,
                        IndustryGroupId: industryGroupId,
                        IndustryId: industryId,
                        PeriodMonth: periodMonth),
                    cancellationToken);

                return Results.Ok(response);
            })
            .WithName("GetPerformanceSnapshots")
            .WithSummary("Gets portfolio or sales performance snapshots")
            .RequirePermission(
                MarketIntelligencePermissions.Disclosures.View);

        endpoints.MapGet(
            "/performance/{mode}/{companyId:int}/history",
            async (
                string mode,
                int companyId,
                IMediator mediator,
                CancellationToken cancellationToken) =>
            {
                if (!IsValidMode(mode) || companyId <= 0)
                {
                    return Results.BadRequest(
                        "Invalid mode or company ID.");
                }

                if (string.Equals(
                    mode,
                    "fund",
                    StringComparison.OrdinalIgnoreCase))
                {
                    var selections = await mediator.Send(
                        new GetMySubscriptionSelectionsQuery(),
                        cancellationToken);

                    if (selections.PlanKey != "premium")
                    {
                        return Results.Forbid();
                    }
                }

                var response = await mediator.Send(
                    new GetPerformanceHistoryQuery(
                        Mode: mode,
                        CompanyId: companyId),
                    cancellationToken);

                return Results.Ok(response);
            })
            .WithName("GetPerformanceHistory")
            .WithSummary("Gets historical portfolio or sales performance")
            .RequirePermission(
                MarketIntelligencePermissions.Disclosures.View);
    }

    private static bool IsValidMode(string mode) =>
        string.Equals(
            mode,
            "portfolio",
            StringComparison.OrdinalIgnoreCase)
        ||
        string.Equals(
            mode,
            "sales",
            StringComparison.OrdinalIgnoreCase)
        ||
        string.Equals(
            mode,
            "fund",
            StringComparison.OrdinalIgnoreCase);
}