using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DiplomaManagementSystem.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTopicOrderSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "GenitiveDisplayName",
                table: "users",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScientificDegree",
                table: "users",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EducationalProgram",
                table: "specialties",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GenitiveName",
                table: "faculties",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GenitiveName",
                table: "departments",
                type: "character varying(256)",
                maxLength: 256,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ShortName",
                table: "departments",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GenitiveDisplayName",
                table: "department_employees",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ScientificDegree",
                table: "department_employees",
                type: "character varying(32)",
                maxLength: 32,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GenitiveDisplayName",
                table: "users");

            migrationBuilder.DropColumn(
                name: "ScientificDegree",
                table: "users");

            migrationBuilder.DropColumn(
                name: "EducationalProgram",
                table: "specialties");

            migrationBuilder.DropColumn(
                name: "GenitiveName",
                table: "faculties");

            migrationBuilder.DropColumn(
                name: "GenitiveName",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "ShortName",
                table: "departments");

            migrationBuilder.DropColumn(
                name: "GenitiveDisplayName",
                table: "department_employees");

            migrationBuilder.DropColumn(
                name: "ScientificDegree",
                table: "department_employees");
        }
    }
}
