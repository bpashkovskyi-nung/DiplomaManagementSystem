using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DiplomaManagementSystem.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261221092621_RemoveDiplomaAdmissionStatus : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DO $$
            BEGIN
                IF EXISTS (
                    SELECT 1 FROM diplomas
                    WHERE "LifecycleStatus" NOT BETWEEN 0 AND 17
                       OR "AdmissionStatus" NOT IN (0, 1)
                       OR ("LifecycleStatus" = 7 AND "AdmissionStatus" <> 1)
                       OR ("LifecycleStatus" <> 7 AND "AdmissionStatus" <> 0)
                ) THEN
                    RAISE EXCEPTION 'Ambiguous diploma admission status; reconcile records before migration';
                END IF;
            END $$;
            """);

        migrationBuilder.DropColumn(
            name: "AdmissionStatus",
            table: "diplomas");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<short>(
            name: "AdmissionStatus",
            table: "diplomas",
            type: "smallint",
            nullable: false,
            defaultValue: (short)0);

        migrationBuilder.Sql("""
            UPDATE diplomas
            SET "AdmissionStatus" = CASE WHEN "LifecycleStatus" = 7 THEN 1 ELSE 0 END;
            """);
    }
}
