using FSH.Framework.Shared.Identity.Authorization;
using FSH.Modules.MarketIntelligence.Contracts.Authorization;
using FSH.Modules.MarketIntelligence.Contracts.v1.PortfolioOwnership;
using FSH.Modules.MarketIntelligence.Features.v1.UserSubscriptions;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FSH.Modules.MarketIntelligence.Features.v1.PortfolioOwnership;

public static class GetPortfolioOwnershipNetworkEndpoint
{
    internal static RouteHandlerBuilder
        MapGetPortfolioOwnershipNetworkEndpoint(
            this IEndpointRouteBuilder endpoints)
    {
        return endpoints
            .MapGet("/portfolio/ownership/network",
                async Task<IResult> (
                    int companyId,
                    string? mode,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    if (companyId <= 0)
                    {
                        return Results.BadRequest(
                            "Invalid companyId.");
                    }

                    string normalizedMode =
                        mode?.Trim().ToUpperInvariant()
                        ?? "PORTFOLIO";

                    if (normalizedMode is not
                        ("PORTFOLIO" or "FUND"))
                    {
                        return Results.BadRequest(
                            "Invalid mode.");
                    }

                    // Fund Intelligence: Gold subscription.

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
                        new GetPortfolioOwnershipNetworkQuery(
                            CompanyId: companyId,
                            Mode: normalizedMode),
                        cancellationToken);

                    return result is null
                        ? Results.NotFound()
                        : Results.Ok(result);
                })
            .WithName("GetPortfolioOwnershipNetwork")
            .WithSummary(
                "Gets graphical portfolio ownership network")
            .RequirePermission(
                MarketIntelligencePermissions.Disclosures.View);
    }
}