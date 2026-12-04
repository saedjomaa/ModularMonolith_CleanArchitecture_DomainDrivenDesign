using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CourseHub.Modules.Notifications.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261203030143_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "notifications");

        migrationBuilder.CreateTable(
            name: "CourseTitles",
            schema: "notifications",
            columns: table => new
            {
                CourseId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_CourseTitles", x => x.CourseId);
            });

        migrationBuilder.CreateTable(
            name: "InboxMessages",
            schema: "notifications",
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
            name: "MessageLog",
            schema: "notifications",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                Kind = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                EnrollmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                SentAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                Body = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                Subject = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                RecipientEmail = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                RecipientName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                RecipientId = table.Column<Guid>(type: "uniqueidentifier", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MessageLog", x => x.Id);
            });

        migrationBuilder.CreateTable(
            name: "Recipients",
            schema: "notifications",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                FullName = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Recipients", x => x.UserId);
            });

        migrationBuilder.CreateIndex(
            name: "IX_InboxMessages_ProcessedAt_OccurredAt",
            schema: "notifications",
            table: "InboxMessages",
            columns: new[] { "ProcessedAt", "OccurredAt" });

        migrationBuilder.CreateIndex(
            name: "IX_MessageLog_EnrollmentId_Kind",
            schema: "notifications",
            table: "MessageLog",
            columns: new[] { "EnrollmentId", "Kind" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "CourseTitles",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "InboxMessages",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "MessageLog",
            schema: "notifications");

        migrationBuilder.DropTable(
            name: "Recipients",
            schema: "notifications");
    }
}
