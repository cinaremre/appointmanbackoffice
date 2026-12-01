using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FixBusinessSearchVisibility : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Onaylı ama "doğrulanmamış" kalan işletmelerin aramada görünmesini sağla.
            // Backoffice onayı artık doğrulamayı da içerir; eski kayıtlar geriye dönük düzeltilir.
            migrationBuilder.Sql(
                "UPDATE [Businesses] SET [IsVerified] = 1 WHERE [IsApproved] = 1 AND [IsVerified] = 0;");

            // Kategori atanmamış işletmelere, işletme tipine karşılık gelen kök kategoriyi ata.
            // Böylece kategori filtresiyle yapılan aramalar eski kayıtları da bulur.
            migrationBuilder.Sql(
                @"UPDATE b SET b.[CategoryId] = c.[Id]
                  FROM [Businesses] b
                  CROSS APPLY (
                      SELECT TOP 1 [Id]
                      FROM [BusinessCategories]
                      WHERE [ParentCategoryId] IS NULL
                        AND [IsDeleted] = 0
                        AND [CorrespondingBusinessType] = b.[BusinessType]
                      ORDER BY [DisplayOrder], [Id]
                  ) c
                  WHERE b.[CategoryId] IS NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Veri geri doldurma işlemi geri alınamaz; kasıtlı olarak boş bırakılmıştır.
        }
    }
}
