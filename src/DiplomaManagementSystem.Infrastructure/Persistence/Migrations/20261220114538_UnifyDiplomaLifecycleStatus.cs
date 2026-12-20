using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DiplomaManagementSystem.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261220114538_UnifyDiplomaLifecycleStatus : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM diplomas
                    WHERE "LifecycleStatus" = 5 AND
                        "CurrentAdmissionStep" IS NOT NULL AND "CurrentAdmissionStep" NOT BETWEEN 0 AND 4
                ) THEN
                    RAISE EXCEPTION 'Invalid admission step for documents in progress';
                END IF;
            END $$;
            UPDATE diplomas
            SET "LifecycleStatus" = CASE
                WHEN "AwaitingAdmissionCorrection" THEN 13 + "CurrentAdmissionStep"
                ELSE 8 + "CurrentAdmissionStep"
            END
            WHERE "LifecycleStatus" = 5 AND "CurrentAdmissionStep" BETWEEN 0 AND 4;
            """);

        migrationBuilder.DropIndex(
            name: "IX_diplomas_CurrentAdmissionStep",
            table: "diplomas");

        migrationBuilder.DropColumn(
            name: "AwaitingAdmissionCorrection",
            table: "diplomas");

        migrationBuilder.DropColumn(
            name: "CurrentAdmissionStep",
            table: "diplomas");

        migrationBuilder.CreateIndex(
            name: "IX_diplomas_LifecycleStatus",
            table: "diplomas",
            column: "LifecycleStatus");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "IX_diplomas_LifecycleStatus",
            table: "diplomas");

        migrationBuilder.AddColumn<bool>(
            name: "AwaitingAdmissionCorrection",
            table: "diplomas",
            type: "boolean",
            nullable: false,
            defaultValue: false);

        migrationBuilder.AddColumn<short>(
            name: "CurrentAdmissionStep",
            table: "diplomas",
            type: "smallint",
            nullable: true);

        migrationBuilder.Sql("""
            UPDATE diplomas
            SET "CurrentAdmissionStep" = CASE
                WHEN "LifecycleStatus" BETWEEN 8 AND 12 THEN "LifecycleStatus" - 8
                WHEN "LifecycleStatus" BETWEEN 13 AND 17 THEN "LifecycleStatus" - 13
            END,
            "AwaitingAdmissionCorrection" = "LifecycleStatus" BETWEEN 13 AND 17,
            "LifecycleStatus" = 5
            WHERE "LifecycleStatus" BETWEEN 8 AND 17;
            """);

        migrationBuilder.CreateIndex(
            name: "IX_diplomas_CurrentAdmissionStep",
            table: "diplomas",
            column: "CurrentAdmissionStep");
    }
}
