using DiplomaManagementSystem.Infrastructure.Persistence;

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DiplomaManagementSystem.Infrastructure.Persistence.Migrations;

[DbContext(typeof(ApplicationDbContext))]
[Migration("20261118121000_HoldWorkUntilReviewerAssigned")]
public partial class HoldWorkUntilReviewerAssigned : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE diplomas AS d
            SET "LifecycleStatus" = 3,
                "UpdatedAt" = NOW()
            WHERE d."LifecycleStatus" = 4
              AND d."AdmissionStatus" = 0
              AND d."CurrentAdmissionStep" IS NULL
              AND (d."ReviewerId" IS NULL OR d."ReviewAssignmentStatus" = 0)
              AND NOT EXISTS (
                  SELECT 1
                  FROM diploma_admission_step_attempts AS a
                  WHERE a."DiplomaId" = d."Id"
              );
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(
            """
            UPDATE diplomas
            SET "LifecycleStatus" = 4,
                "UpdatedAt" = NOW()
            WHERE "LifecycleStatus" = 3
              AND "AdmissionStatus" = 0
              AND "CurrentAdmissionStep" IS NULL
              AND ("ReviewerId" IS NULL OR "ReviewAssignmentStatus" = 0);
            """);
    }
}
