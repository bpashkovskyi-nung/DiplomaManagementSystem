using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DiplomaManagementSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAwaitingAdmissionCorrection : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AwaitingAdmissionCorrection",
                table: "diplomas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(
                """
                UPDATE diplomas AS diploma
                SET "AwaitingAdmissionCorrection" = TRUE
                WHERE diploma."CurrentAdmissionStep" IS NOT NULL
                  AND EXISTS (
                      SELECT 1
                      FROM diploma_admission_step_attempts AS attempt
                      WHERE attempt."DiplomaId" = diploma."Id"
                        AND attempt."Step" = diploma."CurrentAdmissionStep"
                        AND attempt."Outcome" = 1
                        AND attempt."AttemptNumber" = (
                            SELECT MAX(latest."AttemptNumber")
                            FROM diploma_admission_step_attempts AS latest
                            WHERE latest."DiplomaId" = diploma."Id"
                              AND latest."Step" = diploma."CurrentAdmissionStep")
                        AND NOT EXISTS (
                            SELECT 1
                            FROM diploma_documents AS document
                            WHERE document."DiplomaId" = diploma."Id"
                              AND document."Kind" = 0
                              AND document."UploadedAt" > attempt."RecordedAt"));
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AwaitingAdmissionCorrection",
                table: "diplomas");
        }
    }
}
