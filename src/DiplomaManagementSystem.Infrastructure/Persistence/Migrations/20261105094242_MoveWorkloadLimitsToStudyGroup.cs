using System;

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DiplomaManagementSystem.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class MoveWorkloadLimitsToStudyGroup : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "employee_group_workload_limits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                StudyGroupId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                MaxSupervisorStudents = table.Column<int>(type: "integer", nullable: true),
                MaxReviewerStudents = table.Column<int>(type: "integer", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_employee_group_workload_limits", x => x.Id);
                table.ForeignKey(
                    name: "FK_employee_group_workload_limits_study_groups_StudyGroupId",
                    column: x => x.StudyGroupId,
                    principalTable: "study_groups",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_employee_group_workload_limits_users_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_employee_group_workload_limits_EmployeeId",
            table: "employee_group_workload_limits",
            column: "EmployeeId");

        migrationBuilder.CreateIndex(
            name: "IX_employee_group_workload_limits_StudyGroupId_EmployeeId",
            table: "employee_group_workload_limits",
            columns: new[] { "StudyGroupId", "EmployeeId" },
            unique: true);

        migrationBuilder.Sql(
            """
            INSERT INTO employee_group_workload_limits (
                "Id",
                "StudyGroupId",
                "EmployeeId",
                "MaxSupervisorStudents",
                "MaxReviewerStudents",
                "UpdatedAt")
            SELECT
                gen_random_uuid(),
                sg."Id",
                lim."EmployeeId",
                lim."MaxSupervisorStudents",
                lim."MaxReviewerStudents",
                lim."UpdatedAt"
            FROM employee_session_workload_limits AS lim
            INNER JOIN study_groups AS sg ON sg."DefenceSessionId" = lim."DefenceSessionId";
            """);

        migrationBuilder.DropTable(
            name: "employee_session_workload_limits");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "employee_session_workload_limits",
            columns: table => new
            {
                Id = table.Column<Guid>(type: "uuid", nullable: false),
                DefenceSessionId = table.Column<Guid>(type: "uuid", nullable: false),
                EmployeeId = table.Column<Guid>(type: "uuid", nullable: false),
                MaxReviewerStudents = table.Column<int>(type: "integer", nullable: true),
                MaxSupervisorStudents = table.Column<int>(type: "integer", nullable: true),
                UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_employee_session_workload_limits", x => x.Id);
                table.ForeignKey(
                    name: "FK_employee_session_workload_limits_defence_sessions_DefenceSe~",
                    column: x => x.DefenceSessionId,
                    principalTable: "defence_sessions",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_employee_session_workload_limits_users_EmployeeId",
                    column: x => x.EmployeeId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_employee_session_workload_limits_DefenceSessionId_EmployeeId",
            table: "employee_session_workload_limits",
            columns: new[] { "DefenceSessionId", "EmployeeId" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_employee_session_workload_limits_EmployeeId",
            table: "employee_session_workload_limits",
            column: "EmployeeId");

        migrationBuilder.Sql(
            """
            INSERT INTO employee_session_workload_limits (
                "Id",
                "DefenceSessionId",
                "EmployeeId",
                "MaxSupervisorStudents",
                "MaxReviewerStudents",
                "UpdatedAt")
            SELECT DISTINCT ON (sg."DefenceSessionId", lim."EmployeeId")
                gen_random_uuid(),
                sg."DefenceSessionId",
                lim."EmployeeId",
                lim."MaxSupervisorStudents",
                lim."MaxReviewerStudents",
                lim."UpdatedAt"
            FROM employee_group_workload_limits AS lim
            INNER JOIN study_groups AS sg ON sg."Id" = lim."StudyGroupId"
            ORDER BY sg."DefenceSessionId", lim."EmployeeId", lim."UpdatedAt" DESC;
            """);

        migrationBuilder.DropTable(
            name: "employee_group_workload_limits");
    }
}
