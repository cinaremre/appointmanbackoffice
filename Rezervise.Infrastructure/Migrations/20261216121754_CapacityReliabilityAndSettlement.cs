using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class CapacityReliabilityAndSettlement : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM MessageLog WHERE DATALENGTH(Status) > 60 OR DATALENGTH(ProviderId) > 512)
                    THROW 51001, 'Mesaj alanları yeni üst sınırı aşıyor. Veri kaybını önlemek için geçiş durduruldu.', 1;
                IF EXISTS (SELECT 1 FROM Sales WHERE IsDeleted=0 AND AppointmentId IS NOT NULL AND Status <> 2
                    GROUP BY BusinessId,AppointmentId HAVING COUNT(*) > 1)
                    THROW 51002, 'Mükerrer randevu satışlarını geçişten önce inceleyin.', 1;
                """);
            migrationBuilder.DropIndex(
                name: "IX_MessageLog_BusinessId_AppointmentId_Channel_Template",
                table: "MessageLog");

            migrationBuilder.DropIndex(
                name: "UX_Appointments_EmployeeId_AppointmentDate_Active",
                table: "Appointments");

            migrationBuilder.AddColumn<Guid>(
                name: "AcceptedAppointmentId",
                table: "WaitlistOffers",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "MessageLog",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AlterColumn<string>(
                name: "ProviderId",
                table: "MessageLog",
                type: "nvarchar(256)",
                maxLength: 256,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "Attempts",
                table: "MessageLog",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "DeliveredAt",
                table: "MessageLog",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "DueAt",
                table: "MessageLog",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Marketing",
                table: "MessageLog",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Payload",
                table: "MessageLog",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "RecipientId",
                table: "MessageLog",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "Released",
                table: "MessageLog",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "SlotDate",
                table: "MessageLog",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "UsagePeriod",
                table: "MessageLog",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ValidUntil",
                table: "MessageLog",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "AppointmentId",
                table: "CommissionAccruals",
                type: "uniqueidentifier",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "NextQuantity",
                table: "BusinessFeatureAddOns",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "FreeChannelsFirst",
                table: "Businesses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsGroupSession",
                table: "Appointments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateTable(
                name: "CalendarChange",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmployeeId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    FromLocal = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UntilLocal = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Processed = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_CalendarChange", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PhoneOptOut",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Channel = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                    PhoneHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PhoneOptOut", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Sales_BusinessId_AppointmentId",
                table: "Sales",
                columns: new[] { "BusinessId", "AppointmentId" },
                unique: true,
                filter: "[AppointmentId] IS NOT NULL AND [IsDeleted] = 0 AND [Status] <> 2");

            migrationBuilder.CreateIndex(
                name: "IX_MessageLog_BusinessId_AppointmentId_Channel_Template_SlotDate",
                table: "MessageLog",
                columns: new[] { "BusinessId", "AppointmentId", "Channel", "Template", "SlotDate" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [AppointmentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_MessageLog_ProviderId",
                table: "MessageLog",
                column: "ProviderId");

            migrationBuilder.CreateIndex(
                name: "IX_MessageLog_Status_DueAt",
                table: "MessageLog",
                columns: new[] { "Status", "DueAt" });

            migrationBuilder.CreateIndex(
                name: "IX_CommissionAccruals_BusinessId_AppointmentId",
                table: "CommissionAccruals",
                columns: new[] { "BusinessId", "AppointmentId" },
                unique: true,
                filter: "[AppointmentId] IS NOT NULL AND [IsDeleted] = 0 AND [Status] <> 2");

            migrationBuilder.CreateIndex(
                name: "UX_Appointments_EmployeeId_AppointmentDate_Active",
                table: "Appointments",
                columns: new[] { "EmployeeId", "AppointmentDate" },
                unique: true,
                filter: "[Status] <> 3 AND [Status] <> 4 AND [IsDeleted] = 0 AND [IsGroupSession] = 0");

            migrationBuilder.CreateIndex(
                name: "IX_AppointmentResource_AppointmentId",
                table: "AppointmentResource",
                column: "AppointmentId");

            migrationBuilder.CreateIndex(
                name: "IX_CalendarChange_Processed_FromLocal",
                table: "CalendarChange",
                columns: new[] { "Processed", "FromLocal" });

            migrationBuilder.CreateIndex(
                name: "IX_PhoneOptOut_BusinessId_Channel_PhoneHash",
                table: "PhoneOptOut",
                columns: new[] { "BusinessId", "Channel", "PhoneHash" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_AppointmentResource_Appointments_AppointmentId",
                table: "AppointmentResource",
                column: "AppointmentId",
                principalTable: "Appointments",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_AppointmentResource_Appointments_AppointmentId",
                table: "AppointmentResource");

            migrationBuilder.DropTable(
                name: "CalendarChange");

            migrationBuilder.DropTable(
                name: "PhoneOptOut");

            migrationBuilder.DropIndex(
                name: "IX_Sales_BusinessId_AppointmentId",
                table: "Sales");

            migrationBuilder.DropIndex(
                name: "IX_MessageLog_BusinessId_AppointmentId_Channel_Template_SlotDate",
                table: "MessageLog");

            migrationBuilder.DropIndex(
                name: "IX_MessageLog_ProviderId",
                table: "MessageLog");

            migrationBuilder.DropIndex(
                name: "IX_MessageLog_Status_DueAt",
                table: "MessageLog");

            migrationBuilder.DropIndex(
                name: "IX_CommissionAccruals_BusinessId_AppointmentId",
                table: "CommissionAccruals");

            migrationBuilder.DropIndex(
                name: "UX_Appointments_EmployeeId_AppointmentDate_Active",
                table: "Appointments");

            migrationBuilder.DropIndex(
                name: "IX_AppointmentResource_AppointmentId",
                table: "AppointmentResource");

            migrationBuilder.DropColumn(
                name: "AcceptedAppointmentId",
                table: "WaitlistOffers");

            migrationBuilder.DropColumn(
                name: "Attempts",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "DeliveredAt",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "DueAt",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "Marketing",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "Payload",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "RecipientId",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "Released",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "SlotDate",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "UsagePeriod",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "ValidUntil",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "AppointmentId",
                table: "CommissionAccruals");

            migrationBuilder.DropColumn(
                name: "NextQuantity",
                table: "BusinessFeatureAddOns");

            migrationBuilder.DropColumn(
                name: "FreeChannelsFirst",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "IsGroupSession",
                table: "Appointments");

            migrationBuilder.AlterColumn<string>(
                name: "Status",
                table: "MessageLog",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(30)",
                oldMaxLength: 30);

            migrationBuilder.AlterColumn<string>(
                name: "ProviderId",
                table: "MessageLog",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(256)",
                oldMaxLength: 256,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_MessageLog_BusinessId_AppointmentId_Channel_Template",
                table: "MessageLog",
                columns: new[] { "BusinessId", "AppointmentId", "Channel", "Template" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [AppointmentId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UX_Appointments_EmployeeId_AppointmentDate_Active",
                table: "Appointments",
                columns: new[] { "EmployeeId", "AppointmentDate" },
                unique: true,
                filter: "[Status] <> 3 AND [IsDeleted] = 0");
        }
    }
}
