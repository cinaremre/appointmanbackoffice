using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAvailabilityRules : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<long>(
                name: "BreakEndTime",
                table: "EmployeeSpecialWorkingHours",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "BreakStartTime",
                table: "EmployeeSpecialWorkingHours",
                type: "bigint",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "AppointmentBufferMinutes",
                table: "Businesses",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "BusinessSpecialClosures",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                    IsFullDay = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    StartTime = table.Column<long>(type: "bigint", nullable: true),
                    EndTime = table.Column<long>(type: "bigint", nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessSpecialClosures", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessSpecialClosures_Businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessSpecialClosures_BusinessId_StartDate_EndDate",
                table: "BusinessSpecialClosures",
                columns: new[] { "BusinessId", "StartDate", "EndDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessSpecialClosures");

            migrationBuilder.DropColumn(
                name: "BreakEndTime",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "BreakStartTime",
                table: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropColumn(
                name: "AppointmentBufferMinutes",
                table: "Businesses");
        }
    }
}
