using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CourseHub.Modules.Billing.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203030141_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "billing");

        migrationBuilder.CreateTable(
            name: "CoursePrices",
            schema: "billing",
            columns: table => new
            {
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Price = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CoursePrices", x => x.CourseId);
            });

        migrationBuilder.CreateTable(
            name: "InboxMessages",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ReceivedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ProcessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Attempts = table.Column<int>(type: "int", nullable: false),
                Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Invoices",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                EnrollmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                StudentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                DueAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                PaidAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RefundedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                ClosedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invoices", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "OutboxMessages",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Type = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Content = table.Column<string>(type: "nvarchar(max)", nullable: false),
                OccurredAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                ProcessedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: true),
                Attempts = table.Column<int>(type: "int", nullable: false),
                Error = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_OutboxMessages", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "PaymentAttempts",
            schema: "billing",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                InvoiceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Amount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                Succeeded = table.Column<bool>(type: "bit", nullable: false),
                GatewayReference = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                FailureReason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                AttemptedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentAttempts", x => x.Id);
                table.ForeignKey(
                    name: "FK_PaymentAttempts_Invoices_InvoiceId",
                    column: x => x.InvoiceId,
                    principalSchema: "billing",
                    principalTable: "Invoices",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_ProcessedAt_OccurredAt",
            schema: "billing",
            table: "InboxMessages",
            columns: new[] { "ProcessedAt", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_EnrollmentId",
            schema: "billing",
            table: "Invoices",
            column: "EnrollmentId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_Status_DueAt",
            schema: "billing",
            table: "Invoices",
            columns: new[] { "Status", "DueAt" });

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_StudentId",
            schema: "billing",
            table: "Invoices",
            column: "StudentId");

        migrationBuilder.CreateIndex(
            name: "IX_OutboxMessages_ProcessedAt_OccurredAt",
            schema: "billing",
            table: "OutboxMessages",
            columns: new[] { "ProcessedAt", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_PaymentAttempts_InvoiceId",
            schema: "billing",
            table: "PaymentAttempts",
            column: "InvoiceId");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CoursePrices",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "InboxMessages",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "OutboxMessages",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "PaymentAttempts",
            schema: "billing");

        migrationBuilder.DropTable(
            name: "Invoices",
            schema: "billing");
    }
}
