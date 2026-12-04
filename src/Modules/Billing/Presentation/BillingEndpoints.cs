using System.Security.Claims;
using CourseHub.BuildingBlocks.Application.Auth;
using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Application.Persistence;
using CourseHub.BuildingBlocks.Presentation.Auth;
using CourseHub.BuildingBlocks.Presentation.Endpoints;
using CourseHub.BuildingBlocks.Presentation.Results;
using CourseHub.Modules.Billing.Application.Invoices;
using CourseHub.Modules.Billing.Domain.Invoices;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace CourseHub.Modules.Billing.Presentation;

public static class BillingEndpoints
{
    public static IServiceCollection AddBillingPresentation(this IServiceCollection services) => services.AddValidation();

    public static IEndpointRouteBuilder MapBillingModule(this IEndpointRouteBuilder app)
    {
        app.MapGroup("/billing/invoices").WithTags("Billing").MapEndpointsFrom(typeof(BillingEndpoints).Assembly);
        return app;
    }
}

internal sealed class GetMyInvoicesEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet(string.Empty, async Task<Ok<IReadOnlyList<InvoiceDto>>> (
                ClaimsPrincipal principal, IQueryHandler<GetMyInvoicesQuery, IReadOnlyList<InvoiceDto>> handler, CancellationToken cancellationToken) =>
                TypedResults.Ok((await handler.HandleAsync(new GetMyInvoicesQuery(principal.GetUserId()), cancellationToken)).Value))
            .RequireAuthorization(Policies.StudentOnly)
            .WithName("GetMyInvoices")
            .WithSummary("My invoices, newest first");
}

internal sealed class GetInvoiceEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapGet("/{invoiceId:guid}", async Task<Results<Ok<InvoiceDto>, ProblemHttpResult>> (
                Guid invoiceId, ClaimsPrincipal principal, IQueryHandler<GetInvoiceQuery, InvoiceDto> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new GetInvoiceQuery(invoiceId, principal.GetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .RequireAuthorization(Policies.StudentOnly)
            .ProducesErrors(InvoiceErrors.NotFound)
            .WithName("GetInvoice")
            .WithSummary("One of my invoices, with its payment attempts");
}

/// <param name="SimulateFailure">true asks the fake gateway to decline the payment.</param>
internal sealed record PayInvoiceRequest(bool SimulateFailure = false);

internal sealed class PayInvoiceEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{invoiceId:guid}/pay", async Task<Results<Ok<PayInvoiceResponse>, ProblemHttpResult>> (
                Guid invoiceId, PayInvoiceRequest? request, ClaimsPrincipal principal,
                ICommandHandler<PayInvoiceCommand, PayInvoiceResponse> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(
                    new PayInvoiceCommand(invoiceId, principal.GetUserId(), request?.SimulateFailure ?? false), cancellationToken);
                return result.IsSuccess ? TypedResults.Ok(result.Value) : result.ToProblem();
            })
            .RequireAuthorization(Policies.StudentOnly)
            .ProducesErrors(
                InvoiceErrors.NotFound, InvoiceErrors.AlreadyPaid, InvoiceErrors.NotOpenDoc, InvoiceErrors.PaymentWindowClosed,
                ApplicationErrors.ConcurrencyConflict)
            .WithName("PayInvoice")
            .WithSummary("Pay an invoice through the fake gateway (simulateFailure: true to decline)");
}

internal sealed class RefundInvoiceEndpoint : IEndpoint
{
    public void Map(IEndpointRouteBuilder app) =>
        app.MapPost("/{invoiceId:guid}/refund", async Task<Results<NoContent, ProblemHttpResult>> (
                Guid invoiceId, ClaimsPrincipal principal, ICommandHandler<RefundInvoiceCommand> handler, CancellationToken cancellationToken) =>
            {
                var result = await handler.HandleAsync(new RefundInvoiceCommand(invoiceId, principal.GetUserId()), cancellationToken);
                return result.IsSuccess ? TypedResults.NoContent() : result.ToProblem();
            })
            .RequireAuthorization(Policies.StudentOnly)
            .ProducesErrors(InvoiceErrors.NotFound, InvoiceErrors.NotPaid, InvoiceErrors.RefundWindowClosed, ApplicationErrors.ConcurrencyConflict)
            .WithName("RefundInvoice")
            .WithSummary("Refund a paid invoice within 14 days; the enrollment is cancelled");
}
