using FSH.Framework.Shared.Identity.Authorization;
using FSH.Modules.MarketIntelligence.Contracts.Authorization;
using FSH.Modules.MarketIntelligence.Contracts.v1.PortfolioViewer;
using Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace FSH.Modules.MarketIntelligence.Features.v1.PortfolioViewer;

public static class GetPortfolioByDisclosureIdEndpoint
{
    internal static RouteHandlerBuilder MapGetPortfolioByDisclosureIdEndpoint(
        this IEndpointRouteBuilder endpoints)
    {
        return endpoints
            .MapGet(
                "/portfolio-viewer/{disclosureId:guid}",
                async Task<IResult> (
                    Guid disclosureId,
                    bool? latest,
                    int? companyId,
                    IMediator mediator,
                    CancellationToken cancellationToken) =>
                {
                    try
                    {
                        var result = await mediator.Send(
                            new GetPortfolioByDisclosureIdQuery(
                                disclosureId,
                                latest ?? false,
                                companyId),
                            cancellationToken);

                        return result is null
                            ? Results.NotFound()
                            : Results.Ok(result);
                    }
                    catch (FundPortfolioAccessDeniedException)
                    {
                        return Results.Forbid();
                    }
                })
            .WithName("GetPortfolioByDisclosureId")
            .WithSummary(
                "Gets investment portfolio positions for a disclosure")
            .Produces<PortfolioReportDto>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status403Forbidden)
            .Produces(StatusCodes.Status404NotFound)
            .RequirePermission(
                MarketIntelligencePermissions.Disclosures.View);
    }
}

public sealed class FundPortfolioAccessDeniedException : Exception
{
    public FundPortfolioAccessDeniedException()
        : base("Fund Intelligence requires a premium subscription.")
    {
    }

    public FundPortfolioAccessDeniedException(string message)
        : base(message)
    {
    }

    public FundPortfolioAccessDeniedException(
        string message,
        Exception innerException)
        : base(message, innerException)
    {
    }
}