using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddFeatureEntitlementsAndAddOns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "DefaultQuota",
                table: "FeatureDefinitions",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GroupName",
                table: "FeatureDefinitions",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Icon",
                table: "FeatureDefinitions",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsConfigurable",
                table: "FeatureDefinitions",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "FeatureDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "FeatureDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Unit",
                table: "FeatureDefinitions",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "BusinessFeaturePreferences",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    IsEnabled = table.Column<bool>(type: "bit", nullable: false),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessFeaturePreferences", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessFeaturePreferences_Businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessFeaturePreferences_FeatureDefinitions_FeatureId",
                        column: x => x.FeatureId,
                        principalTable: "FeatureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "FeaturePrices",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BillingPeriod = table.Column<int>(type: "int", nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    VatRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    ValidFrom = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ValidTo = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FeaturePrices", x => x.Id);
                    table.ForeignKey(
                        name: "FK_FeaturePrices_FeatureDefinitions_FeatureId",
                        column: x => x.FeatureId,
                        principalTable: "FeatureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "BusinessFeatureAddOns",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BusinessId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeatureId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    FeaturePriceId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    BillingPeriod = table.Column<int>(type: "int", nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    UnitNetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    VatRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    UnitGrossAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    Currency = table.Column<string>(type: "nvarchar(3)", maxLength: 3, nullable: false),
                    StartsAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    EndsAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelledAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CancelAtPeriodEnd = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    Status = table.Column<int>(type: "int", nullable: false),
                    PurchasedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BusinessFeatureAddOns", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BusinessFeatureAddOns_Businesses_BusinessId",
                        column: x => x.BusinessId,
                        principalTable: "Businesses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessFeatureAddOns_FeatureDefinitions_FeatureId",
                        column: x => x.FeatureId,
                        principalTable: "FeatureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BusinessFeatureAddOns_FeaturePrices_FeaturePriceId",
                        column: x => x.FeaturePriceId,
                        principalTable: "FeaturePrices",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SubscriptionPaymentLines",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PaymentId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LineType = table.Column<int>(type: "int", nullable: false),
                    FeatureId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    BusinessFeatureAddOnId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Quantity = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    UnitNetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    NetAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    VatRate = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    VatAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    GrossAmount = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsDeleted = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    DeletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SubscriptionPaymentLines", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SubscriptionPaymentLines_BusinessFeatureAddOns_BusinessFeatureAddOnId",
                        column: x => x.BusinessFeatureAddOnId,
                        principalTable: "BusinessFeatureAddOns",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionPaymentLines_FeatureDefinitions_FeatureId",
                        column: x => x.FeatureId,
                        principalTable: "FeatureDefinitions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SubscriptionPaymentLines_SubscriptionPayments_PaymentId",
                        column: x => x.PaymentId,
                        principalTable: "SubscriptionPayments",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessFeatureAddOns_BusinessId_Status",
                table: "BusinessFeatureAddOns",
                columns: new[] { "BusinessId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_BusinessFeatureAddOns_FeatureId",
                table: "BusinessFeatureAddOns",
                column: "FeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessFeatureAddOns_FeaturePriceId",
                table: "BusinessFeatureAddOns",
                column: "FeaturePriceId");

            migrationBuilder.CreateIndex(
                name: "UX_BusinessFeatureAddOns_Business_Feature_Active",
                table: "BusinessFeatureAddOns",
                columns: new[] { "BusinessId", "FeatureId" },
                unique: true,
                filter: "[Status] IN (0, 1)");

            migrationBuilder.CreateIndex(
                name: "IX_BusinessFeaturePreferences_FeatureId",
                table: "BusinessFeaturePreferences",
                column: "FeatureId");

            migrationBuilder.CreateIndex(
                name: "UX_BusinessFeaturePreferences_BusinessId_FeatureId",
                table: "BusinessFeaturePreferences",
                columns: new[] { "BusinessId", "FeatureId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UX_FeaturePrices_FeatureId_BillingPeriod_ValidFrom",
                table: "FeaturePrices",
                columns: new[] { "FeatureId", "BillingPeriod", "ValidFrom" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPaymentLines_BusinessFeatureAddOnId",
                table: "SubscriptionPaymentLines",
                column: "BusinessFeatureAddOnId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPaymentLines_FeatureId",
                table: "SubscriptionPaymentLines",
                column: "FeatureId");

            migrationBuilder.CreateIndex(
                name: "IX_SubscriptionPaymentLines_PaymentId",
                table: "SubscriptionPaymentLines",
                column: "PaymentId");

            // P0-2: mevcut ödeme kayıtlarının her biri için tek Plan kalemi
            // oluşturulur. Yeni ödemeler kalemlerle birlikte yazılır.
            migrationBuilder.Sql(@"
INSERT INTO [SubscriptionPaymentLines]
    ([Id], [PaymentId], [LineType], [FeatureId], [BusinessFeatureAddOnId], [Description],
     [Quantity], [UnitNetAmount], [NetAmount], [VatRate], [VatAmount], [GrossAmount],
     [CreatedAt], [IsDeleted])
SELECT
    NEWID(),
    p.[Id],
    0,
    NULL,
    NULL,
    COALESCE(pl.[Name], N'Abonelik planı'),
    1,
    p.[NetAmount],
    p.[NetAmount],
    p.[VatRate],
    p.[VatAmount],
    p.[GrossAmount],
    SYSUTCDATETIME(),
    0
FROM [SubscriptionPayments] p
LEFT JOIN [BusinessSubscriptions] bs ON bs.[Id] = p.[SubscriptionId]
LEFT JOIN [SubscriptionPlans] pl ON pl.[Id] = bs.[PlanId]
WHERE NOT EXISTS (
    SELECT 1 FROM [SubscriptionPaymentLines] l
    WHERE l.[PaymentId] = p.[Id] AND l.[LineType] = 0
);");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "BusinessFeaturePreferences");

            migrationBuilder.DropTable(
                name: "SubscriptionPaymentLines");

            migrationBuilder.DropTable(
                name: "BusinessFeatureAddOns");

            migrationBuilder.DropTable(
                name: "FeaturePrices");

            migrationBuilder.DropColumn(
                name: "DefaultQuota",
                table: "FeatureDefinitions");

            migrationBuilder.DropColumn(
                name: "GroupName",
                table: "FeatureDefinitions");

            migrationBuilder.DropColumn(
                name: "Icon",
                table: "FeatureDefinitions");

            migrationBuilder.DropColumn(
                name: "IsConfigurable",
                table: "FeatureDefinitions");

            migrationBuilder.DropColumn(
                name: "Kind",
                table: "FeatureDefinitions");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "FeatureDefinitions");

            migrationBuilder.DropColumn(
                name: "Unit",
                table: "FeatureDefinitions");
        }
    }
}
