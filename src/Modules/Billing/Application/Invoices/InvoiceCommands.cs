using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Billing.Application.Abstractions;
using CourseHub.Modules.Billing.Domain.Invoices;

namespace CourseHub.Modules.Billing.Application.Invoices;

// ---------- Pay an invoice (BIL-03, BIL-04) ----------

/// <param name="SimulateFailure">Asks the fake gateway to decline (testing BIL-03 / BIL-08).</param>
internal sealed record PayInvoiceCommand(Guid InvoiceId, Guid StudentId, bool SimulateFailure) : ICommand<PayInvoiceResponse>;

internal sealed record PayInvoiceResponse(Guid InvoiceId, string Status, string? GatewayReference, string? FailureReason);

internal sealed class PayInvoiceCommandHandler(
    IInvoiceRepository invoices,
    IPaymentGateway gateway,
    IBillingUnitOfWork unitOfWork,
    TimeProvider clock) : ICommandHandler<PayInvoiceCommand, PayInvoiceResponse>
{
    public async Task<Result<PayInvoiceResponse>> HandleAsync(PayInvoiceCommand command, CancellationToken cancellationToken)
    {
        var invoice = await invoices.GetByIdAsync(new InvoiceId(command.InvoiceId), cancellationToken);
        if (invoice is null || !invoice.IsOwnedBy(new StudentId(command.StudentId)))
        {
            return InvoiceErrors.NotFound;
        }

        // Ask the domain first, so we never charge for an invoice that can't be paid.
        var payable = invoice.EnsurePayable(clock.GetUtcNow());
        if (payable.IsFailure)
        {
            return payable.Error;
        }

        // Side effect through a port; the domain only receives the answer.
        var outcome = await gateway.ChargeAsync(invoice.Id, invoice.Amount, command.SimulateFailure, cancellationToken);

        var recorded = invoice.RecordPayment(outcome, clock.GetUtcNow());
        if (recorded.IsFailure)
        {
            return recorded.Error;
        }

        var saved = await unitOfWork.CommitAsync(cancellationToken);
        return saved.IsSuccess
            ? new PayInvoiceResponse(invoice.Id.Value, invoice.Status.ToString(), outcome.GatewayReference, outcome.FailureReason)
            : saved.Error;
    }
}

// ---------- Refund an invoice (BIL-05) ----------

internal sealed record RefundInvoiceCommand(Guid InvoiceId, Guid StudentId) : ICommand;

internal sealed class RefundInvoiceCommandHandler(IInvoiceRepository invoices, IBillingUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<RefundInvoiceCommand>
{
    public async Task<Result> HandleAsync(RefundInvoiceCommand command, CancellationToken cancellationToken)
    {
        var invoice = await invoices.GetByIdAsync(new InvoiceId(command.InvoiceId), cancellationToken);
        if (invoice is null || !invoice.IsOwnedBy(new StudentId(command.StudentId)))
        {
            return InvoiceErrors.NotFound;
        }

        var refunded = invoice.Refund(clock.GetUtcNow());
        return refunded.IsSuccess ? await unitOfWork.CommitAsync(cancellationToken) : refunded;
    }
}

// ---------- Expire overdue invoices (BIL-04), sent by the background worker ----------

internal sealed record ExpireOverdueInvoicesCommand(int BatchSize) : ICommand<int>;

internal sealed class ExpireOverdueInvoicesCommandHandler(IInvoiceRepository invoices, IBillingUnitOfWork unitOfWork, TimeProvider clock)
    : ICommandHandler<ExpireOverdueInvoicesCommand, int>
{
    public async Task<Result<int>> HandleAsync(ExpireOverdueInvoicesCommand command, CancellationToken cancellationToken)
    {
        var expired = 0;
        var ids = await invoices.GetOverdueIdsAsync(clock.GetUtcNow(), command.BatchSize, cancellationToken);

        // One aggregate per transaction: each invoice is expired and saved on its own.
        foreach (var id in ids)
        {
            var invoice = await invoices.GetByIdAsync(id, cancellationToken);
            if (invoice is null || invoice.Expire(clock.GetUtcNow()).IsFailure)
            {
                continue; // paid or closed meanwhile
            }

            // A concurrency conflict (just paid at the same moment) skips it; the next run re-checks.
            if ((await unitOfWork.CommitAsync(cancellationToken)).IsSuccess)
            {
                expired++;
            }
        }

        return expired;
    }
}
