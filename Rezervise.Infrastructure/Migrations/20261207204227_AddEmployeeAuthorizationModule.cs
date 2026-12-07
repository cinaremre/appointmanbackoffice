using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeAuthorizationModule : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ApprovedBy",
                table: "EmployeeSpecialWorkingHours",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "EmployeeSpecialWorkingHours",
                type: "int",
                nullable: false,
                defaultValue: 1);

            migrationBuilder.AddColumn<bool>(
                name: "CanListEmployees",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanManageOwnSpecialWorkingHours",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanManageOwnTimeOffs",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanManageOwnWorkingHours",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "SpecialWorkingHourApprovalRequired",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApprovedBy",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "CanListEmployees",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CanManageOwnSpecialWorkingHours",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CanManageOwnTimeOffs",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CanManageOwnWorkingHours",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "SpecialWorkingHourApprovalRequired",
                table: "Employees");
        }
    }
}
