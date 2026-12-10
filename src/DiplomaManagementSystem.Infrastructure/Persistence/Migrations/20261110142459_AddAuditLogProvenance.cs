using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DiplomaManagementSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAuditLogProvenance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "PerformedById",
                table: "audit_logs",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<string>(
                name: "ActorNameSnapshot",
                table: "audit_logs",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Confidence",
                table: "audit_logs",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Exact");

            migrationBuilder.AddColumn<string>(
                name: "Provenance",
                table: "audit_logs",
                type: "character varying(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Live");

            migrationBuilder.AddColumn<string>(
                name: "SourceKey",
                table: "audit_logs",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_audit_logs_SourceKey",
                table: "audit_logs",
                column: "SourceKey",
                unique: true);

            migrationBuilder.Sql(
                """
                UPDATE audit_logs AS audit
                SET "SourceKey" = 'audit:' || audit."Id"::text,
                    "ActorNameSnapshot" = users."FullName"
                FROM users
                WHERE users."Id" = audit."PerformedById";
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_audit_logs_SourceKey",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "ActorNameSnapshot",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "Confidence",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "Provenance",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "SourceKey",
                table: "audit_logs");

            migrationBuilder.AlterColumn<Guid>(
                name: "PerformedById",
                table: "audit_logs",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}
