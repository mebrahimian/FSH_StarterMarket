using FSH.Modules.MarketIntelligence.Contracts.Authorization;
using FSH.Modules.MarketIntelligence.Contracts.v1.PortfolioValuation;
using FSH.Modules.MarketIntelligence.Features.v1.UserSubscriptions;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Http;
using FSH.Framework.Shared.Identity.Authorization;

namespace FSH.Modules.MarketIntelligence.Features.v1.PortfolioValuation;

public static class GetPortfolioValuationSnapshotsEndpoint
{
    internal static RouteHandlerBuilder MapGetPortfolioValuationSnapshotsEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        return endpoints
            .MapGet("/portfolio-valuations",
                async Task<IResult> (
                    string? mode,
                    string? search,
                    int? pageNumber,
                    int? pageSize,
                    string? sortBy,
                    string? sortDir,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    string normalizedMode =
                        mode?.Trim().ToUpperInvariant()
                        ?? "PORTFOLIO";

                    if (normalizedMode is not
                        ("PORTFOLIO" or "FUND"))
                    {
                        return Results.BadRequest("Invalid mode.");
                    }

                    if (normalizedMode == "FUND")
                    {
                        var selections = await mediator.Send(
                            new GetMySubscriptionSelectionsQuery(),
                            cancellationToken);

                        if (selections.PlanKey != "premium")
                        {
                            return Results.Forbid();
                        }
                    }

                    var result = await mediator.Send(
                        new GetPortfolioValuationSnapshotsQuery(
                            Search: search,
                            PageNumber: pageNumber ?? 1,
                            PageSize: pageSize ?? 20,
                            SortBy: sortBy,
                            SortDir: sortDir,
                            Mode: normalizedMode),
                        cancellationToken);

                    return Results.Ok(result);
                })
            .WithName("GetPortfolioValuationSnapshots")
            .WithSummary(
                "Gets company or fund portfolio valuations from persisted snapshots")
            .RequirePermission(
                MarketIntelligencePermissions.Disclosures.View);
    }
}