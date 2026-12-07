using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeePermissionApprovalFlow : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "EmployeeTimeOffs",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RequestedByUserId",
                table: "EmployeeTimeOffs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresApproval",
                table: "EmployeeTimeOffs",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "EmployeeTimeOffs",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByUserId",
                table: "EmployeeTimeOffs",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RejectionReason",
                table: "EmployeeSpecialWorkingHours",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RequestedByUserId",
                table: "EmployeeSpecialWorkingHours",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "RequiresApproval",
                table: "EmployeeSpecialWorkingHours",
                type: "bit",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ReviewedAt",
                table: "EmployeeSpecialWorkingHours",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ReviewedByUserId",
                table: "EmployeeSpecialWorkingHours",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "CanAddLeaveForOthers",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanCreateEmployee",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanCreateEmployeeAccount",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanEditAllWorkingHours",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanEditOthersLeaves",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "CanEditOthersSpecialHours",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "RequireApprovalForOwnLeave",
                table: "Employees",
                type: "bit",
                nullable: false,
                defaultValue: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "EmployeeTimeOffs");

            migrationBuilder.DropColumn(
                name: "RequestedByUserId",
                table: "EmployeeTimeOffs");

            migrationBuilder.DropColumn(
                name: "RequiresApproval",
                table: "EmployeeTimeOffs");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "EmployeeTimeOffs");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "EmployeeTimeOffs");

            migrationBuilder.DropColumn(
                name: "RejectionReason",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "RequestedByUserId",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "RequiresApproval",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "ReviewedAt",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "ReviewedByUserId",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "CanAddLeaveForOthers",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CanCreateEmployee",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CanCreateEmployeeAccount",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CanEditAllWorkingHours",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CanEditOthersLeaves",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "CanEditOthersSpecialHours",
                table: "Employees");

            migrationBuilder.DropColumn(
                name: "RequireApprovalForOwnLeave",
                table: "Employees");
        }
    }
}
