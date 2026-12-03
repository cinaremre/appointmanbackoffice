using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddEmployeeLeaveManagement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Yeni kolonlar. IsApproved bilgisi kaybolmadan önce Status'a taşınır.
            migrationBuilder.AddColumn<bool>(
                name: "IsFullDay",
                table: "EmployeeTimeOffs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "BusinessId",
                table: "EmployeeTimeOffs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "CreatedByUserId",
                table: "EmployeeTimeOffs",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "EmployeeTimeOffs",
                type: "int",
                nullable: false,
                defaultValue: 0);

            // Mevcut izinleri işletmeye ve oluşturan kullanıcıya bağla.
            migrationBuilder.Sql(@"
UPDATE t
SET BusinessId = e.BusinessId
FROM EmployeeTimeOffs t
INNER JOIN Employees e ON e.Id = t.EmployeeId;");

            migrationBuilder.Sql(@"
UPDATE t
SET CreatedByUserId = COALESCE(e.UserId, b.OwnerId)
FROM EmployeeTimeOffs t
INNER JOIN Employees e ON e.Id = t.EmployeeId
INNER JOIN Businesses b ON b.Id = e.BusinessId;");

            // Onaylı kayıtlar Approved(1), silinmiş/reddedilmiş kayıtlar Rejected(3),
            // diğerleri Pending(0) olur.
            migrationBuilder.Sql(@"
UPDATE EmployeeTimeOffs
SET Status = CASE
    WHEN IsApproved = 1 THEN 1
    WHEN IsDeleted = 1 THEN 3
    ELSE 0
END;");

            migrationBuilder.DropColumn(
                name: "IsApproved",
                table: "EmployeeTimeOffs");

            migrationBuilder.CreateTable(
                name: "EmployeeSpecialWorkingHours",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StartTime = table.Column<long>(type: "bigint", nullable: false),
                    EndTime = table.Column<long>(type: "bigint", nullable: false),
                    IsClosed = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EmployeeSpecialWorkingHours", x => x.Id);
                    table.ForeignKey(
                        name: "FK_EmployeeSpecialWorkingHours_Employees_EmployeeId",
                        column: x => x.EmployeeId,
                        principalTable: "Employees",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeTimeOffs_BusinessId",
                table: "EmployeeTimeOffs",
                column: "BusinessId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSpecialWorkingHours_EmployeeId",
                table: "EmployeeSpecialWorkingHours",
                column: "EmployeeId");

            migrationBuilder.CreateIndex(
                name: "IX_EmployeeSpecialWorkingHours_EmployeeId_Date",
                table: "EmployeeSpecialWorkingHours",
                columns: new[] { "EmployeeId", "Date" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EmployeeSpecialWorkingHours");

            migrationBuilder.DropIndex(
                name: "IX_EmployeeTimeOffs_BusinessId",
                table: "EmployeeTimeOffs");

            migrationBuilder.AddColumn<bool>(
                name: "IsApproved",
                table: "EmployeeTimeOffs",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql(@"
UPDATE EmployeeTimeOffs
SET IsApproved = CASE WHEN Status = 1 THEN 1 ELSE 0 END;");

            migrationBuilder.DropColumn(
                name: "BusinessId",
                table: "EmployeeTimeOffs");

            migrationBuilder.DropColumn(
                name: "CreatedByUserId",
                table: "EmployeeTimeOffs");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "EmployeeTimeOffs");

            migrationBuilder.DropColumn(
                name: "IsFullDay",
                table: "EmployeeTimeOffs");
        }
    }
}
