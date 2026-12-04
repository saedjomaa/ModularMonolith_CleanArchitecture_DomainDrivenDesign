using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Billing.Application.Abstractions;
using CourseHub.Modules.Billing.Application.Invoices;
using CourseHub.Modules.Billing.Domain.Invoices;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace CourseHub.Modules.Billing.Infrastructure.Payments;

/// <summary>"Billing" section in appsettings.</summary>
internal sealed class BillingOptions : IBillingSettings
{
    public const string SectionName = "Billing";

    /// <summary>BIL-04: time to pay an invoice.</summary>
    public TimeSpan PaymentTimeout { get; set; } = PaymentWindow.Standard.Length;

    /// <summary>How often the worker looks for overdue invoices.</summary>
    public TimeSpan ExpiryCheckInterval { get; set; } = TimeSpan.FromSeconds(10);

    /// <summary>Makes the fake gateway decline every payment (testing).</summary>
    public bool FakeGatewayDeclinesAll { get; set; }

    public PaymentWindow PaymentWindow => PaymentWindow.Of(PaymentTimeout);
}

/// <summary>ADAPTER for <see cref="IPaymentGateway"/> (BIL-07): no real provider; succeeds unless asked to fail.</summary>
internal sealed class FakePaymentGateway(IOptions<BillingOptions> options) : IPaymentGateway
{
    public Task<PaymentOutcome> ChargeAsync(InvoiceId idempotencyKey, Money amount, bool simulateFailure, CancellationToken cancellationToken)
    {
        if (simulateFailure || options.Value.FakeGatewayDeclinesAll)
        {
            return Task.FromResult(PaymentOutcome.Declined("Card declined (simulated by the fake gateway)."));
        }

        var reference = $"FAKE-{idempotencyKey.Value.ToString("N")[..12].ToUpperInvariant()}";
        return Task.FromResult(PaymentOutcome.Success(reference));
    }
}

/// <summary>
/// BIL-04: every few seconds, sends <see cref="ExpireOverdueInvoicesCommand"/>. The worker is only a trigger:
/// the rule (when an invoice expires) is in <see cref="Invoice.Expire"/>.
/// </summary>
internal sealed partial class PaymentTimeoutWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<BillingOptions> options,
    ILogger<PaymentTimeoutWorker> logger) : BackgroundService
{
    private const int BatchSize = 50;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(options.Value.ExpiryCheckInterval);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var handler = scope.ServiceProvider.GetRequiredService<ICommandHandler<ExpireOverdueInvoicesCommand, int>>();
                var result = await handler.HandleAsync(new ExpireOverdueInvoicesCommand(BatchSize), stoppingToken);
                if (result.IsSuccess && result.Value > 0)
                {
                    LogExpired(result.Value);
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                LogFailed(ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Expired {Count} overdue invoice(s)")]
    private partial void LogExpired(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "Expiring overdue invoices failed")]
    private partial void LogFailed(Exception exception);
}
