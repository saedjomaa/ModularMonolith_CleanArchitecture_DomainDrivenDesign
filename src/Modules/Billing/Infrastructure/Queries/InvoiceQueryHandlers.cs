using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Billing.Application.Invoices;
using CourseHub.Modules.Billing.Domain.Invoices;
using CourseHub.Modules.Billing.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseHub.Modules.Billing.Infrastructure.Queries;

internal sealed class GetMyInvoicesQueryHandler(BillingDbContext db) : IQueryHandler<GetMyInvoicesQuery, IReadOnlyList<InvoiceDto>>
{
    public async Task<Result<IReadOnlyList<InvoiceDto>>> HandleAsync(GetMyInvoicesQuery query, CancellationToken cancellationToken)
    {
        var studentId = new StudentId(query.StudentId);
        var invoices = await db.Invoices
            .AsNoTracking()
            .Include(i => i.Attempts)
            .Where(i => i.StudentId == studentId)
            .OrderByDescending(i => i.CreatedAt)
            .ToListAsync(cancellationToken);

        return Result.Success<IReadOnlyList<InvoiceDto>>([.. invoices.Select(InvoiceMapping.ToDto)]);
    }
}

internal sealed class GetInvoiceQueryHandler(BillingDbContext db) : IQueryHandler<GetInvoiceQuery, InvoiceDto>
{
    public async Task<Result<InvoiceDto>> HandleAsync(GetInvoiceQuery query, CancellationToken cancellationToken)
    {
        var id = new InvoiceId(query.InvoiceId);
        var invoice = await db.Invoices.AsNoTracking().Include(i => i.Attempts).FirstOrDefaultAsync(i => i.Id == id, cancellationToken);

        return invoice is null || !invoice.IsOwnedBy(new StudentId(query.StudentId))
            ? InvoiceErrors.NotFound
            : InvoiceMapping.ToDto(invoice);
    }
}

internal static class InvoiceMapping
{
    public static InvoiceDto ToDto(Invoice invoice) => new(
        invoice.Id.Value,
        invoice.EnrollmentId.Value,
        invoice.CourseId.Value,
        invoice.Amount.Amount,
        invoice.Status.ToString(),
        invoice.CreatedAt,
        invoice.DueAt,
        invoice.PaidAt,
        invoice.RefundableUntil,
        invoice.RefundedAt,
        [.. invoice.Attempts
            .OrderBy(a => a.AttemptedAt)
            .Select(a => new PaymentAttemptDto(a.Succeeded, a.GatewayReference, a.FailureReason, a.AttemptedAt))]);
}
