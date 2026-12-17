using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class RebookingAndAddOnIntegrity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_BusinessFeatureAddOns_Business_Feature_Active",
                table: "BusinessFeatureAddOns");

            migrationBuilder.AddColumn<string>(
                name: "ConsentSource",
                table: "MessageLog",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "AutoRebook",
                table: "Businesses",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "RebookWeeks",
                table: "Businesses",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "RebookProposal",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    AppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CustomerId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProposedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AcceptedAppointmentId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    NotifiedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RebookProposal", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "UX_BusinessFeatureAddOns_Business_Feature_Active",
                table: "BusinessFeatureAddOns",
                columns: new[] { "BusinessId", "FeatureId" },
                unique: true,
                filter: "[IsDeleted] = 0 AND [Status] IN (0, 1, 4)");

            migrationBuilder.CreateIndex(
                name: "IX_RebookProposal_AppointmentId",
                table: "RebookProposal",
                column: "AppointmentId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RebookProposal_BusinessId_CustomerId_ExpiresAt",
                table: "RebookProposal",
                columns: new[] { "BusinessId", "CustomerId", "ExpiresAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RebookProposal");

            migrationBuilder.DropIndex(
                name: "UX_BusinessFeatureAddOns_Business_Feature_Active",
                table: "BusinessFeatureAddOns");

            migrationBuilder.DropColumn(
                name: "ConsentSource",
                table: "MessageLog");

            migrationBuilder.DropColumn(
                name: "AutoRebook",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "RebookWeeks",
                table: "Businesses");

            migrationBuilder.CreateIndex(
                name: "UX_BusinessFeatureAddOns_Business_Feature_Active",
                table: "BusinessFeatureAddOns",
                columns: new[] { "BusinessId", "FeatureId" },
                unique: true,
                filter: "[Status] IN (0, 1)");
        }
    }
}
