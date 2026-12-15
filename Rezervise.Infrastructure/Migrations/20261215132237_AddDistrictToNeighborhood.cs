using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddDistrictToNeighborhood : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "LocalityId",
                table: "Neighborhoods",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "DistrictId",
                table: "Neighborhoods",
                type: "int",
                nullable: true);

            // Mevcut mahalleler semtleri (locality) üzerinden ilçelerine bağlanır.
            migrationBuilder.Sql(
                @"UPDATE n
                  SET n.DistrictId = l.DistrictId
                  FROM Neighborhoods n
                  INNER JOIN Localities l ON l.Id = n.LocalityId
                  WHERE n.DistrictId IS NULL;");

            migrationBuilder.AlterColumn<int>(
                name: "DistrictId",
                table: "Neighborhoods",
                type: "int",
                nullable: false,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Neighborhoods_DistrictId",
                table: "Neighborhoods",
                column: "DistrictId");

            migrationBuilder.CreateIndex(
                name: "IX_Neighborhoods_DistrictId_SearchName",
                table: "Neighborhoods",
                columns: new[] { "DistrictId", "SearchName" });

            migrationBuilder.AddForeignKey(
                name: "FK_Neighborhoods_Districts_DistrictId",
                table: "Neighborhoods",
                column: "DistrictId",
                principalTable: "Districts",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Neighborhoods_Districts_DistrictId",
                table: "Neighborhoods");

            migrationBuilder.DropIndex(
                name: "IX_Neighborhoods_DistrictId",
                table: "Neighborhoods");

            migrationBuilder.DropIndex(
                name: "IX_Neighborhoods_DistrictId_SearchName",
                table: "Neighborhoods");

            migrationBuilder.DropColumn(
                name: "DistrictId",
                table: "Neighborhoods");

            // Eski şemada semt (LocalityId) zorunluydu; geri dönüşte semtsiz
            // mahalleler eski kısıtı ihlal edeceği için temizlenir.
            migrationBuilder.Sql("DELETE FROM Neighborhoods WHERE LocalityId IS NULL;");

            migrationBuilder.AlterColumn<int>(
                name: "LocalityId",
                table: "Neighborhoods",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);
        }
    }
}
