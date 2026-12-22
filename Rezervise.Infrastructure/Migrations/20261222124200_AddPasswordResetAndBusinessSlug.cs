using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Rezervise.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPasswordResetAndBusinessSlug : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PasswordResetAttemptCount",
                table: "Users",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordResetCodeConsumedAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordResetCodeExpiresAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PasswordResetCodeHash",
                table: "Users",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "PasswordResetRequestedAt",
                table: "Users",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Users_PasswordResetCodeHash",
                table: "Users",
                column: "PasswordResetCodeHash",
                filter: "[PasswordResetCodeHash] IS NOT NULL");

            // Slug önce nullable eklenir, mevcut işletmeler için Türkçe
            // normalizasyon ve çakışma kurallarıyla doldurulur, ardından
            // zorunlu hale getirilip tekil indeks oluşturulur.
            migrationBuilder.AddColumn<string>(
                name: "Slug",
                table: "Businesses",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.Sql(@"
DECLARE @BusinessId uniqueidentifier;
DECLARE @Name nvarchar(max);
DECLARE @Slug nvarchar(80);
DECLARE @Base nvarchar(80);
DECLARE @Candidate nvarchar(80);
DECLARE @Trimmed nvarchar(80);
DECLARE @Suffix nvarchar(12);
DECLARE @SuffixNumber int;
DECLARE @Index int;
DECLARE @Char nchar(1);
DECLARE @Mapped nvarchar(2);
DECLARE @Result nvarchar(max);
DECLARE @PendingHyphen bit;

DECLARE @Taken TABLE (Slug nvarchar(80) NOT NULL PRIMARY KEY);

DECLARE BusinessCursor CURSOR LOCAL FAST_FORWARD FOR
    SELECT Id, Name FROM Businesses ORDER BY CreatedAt, Id;

OPEN BusinessCursor;
FETCH NEXT FROM BusinessCursor INTO @BusinessId, @Name;

WHILE @@FETCH_STATUS = 0
BEGIN
    SET @Result = N'';
    SET @PendingHyphen = 0;
    SET @Index = 1;

    WHILE @Index <= LEN(@Name)
    BEGIN
        SET @Char = SUBSTRING(@Name, @Index, 1);

        SET @Mapped = CASE
            WHEN @Char IN (N'ç', N'Ç') THEN N'c'
            WHEN @Char IN (N'ğ', N'Ğ') THEN N'g'
            WHEN @Char IN (N'ı', N'İ', N'I', N'i') THEN N'i'
            WHEN @Char IN (N'ö', N'Ö') THEN N'o'
            WHEN @Char IN (N'ş', N'Ş') THEN N's'
            WHEN @Char IN (N'ü', N'Ü') THEN N'u'
            WHEN UNICODE(@Char) BETWEEN 65 AND 90 THEN NCHAR(UNICODE(@Char) + 32)
            WHEN UNICODE(@Char) BETWEEN 97 AND 122 THEN @Char
            WHEN UNICODE(@Char) BETWEEN 48 AND 57 THEN @Char
            WHEN @Char IN (N'â', N'Â', N'á', N'Á', N'à', N'À', N'ä', N'Ä', N'ã', N'Ã', N'å', N'Å') THEN N'a'
            WHEN @Char IN (N'é', N'É', N'è', N'È', N'ê', N'Ê', N'ë', N'Ë') THEN N'e'
            WHEN @Char IN (N'í', N'Í', N'ì', N'Ì', N'î', N'Î', N'ï', N'Ï') THEN N'i'
            WHEN @Char IN (N'ñ', N'Ñ') THEN N'n'
            WHEN @Char IN (N'ó', N'Ó', N'ò', N'Ò', N'ô', N'Ô', N'õ', N'Õ', N'ø', N'Ø') THEN N'o'
            WHEN @Char IN (N'ú', N'Ú', N'ù', N'Ù', N'û', N'Û') THEN N'u'
            WHEN @Char IN (N'ý', N'Ý', N'ÿ', N'Ÿ') THEN N'y'
            WHEN @Char = N'ß' THEN N's'
            ELSE N''
        END;

        IF @Mapped <> N''
        BEGIN
            IF @PendingHyphen = 1 AND LEN(@Result) > 0
                SET @Result = @Result + N'-';

            SET @PendingHyphen = 0;
            SET @Result = @Result + @Mapped;
        END
        ELSE IF LEN(@Result) > 0
        BEGIN
            SET @PendingHyphen = 1;
        END

        SET @Index = @Index + 1;
    END

    IF LEN(@Result) > 80
        SET @Result = LEFT(@Result, 80);

    WHILE LEN(@Result) > 0 AND RIGHT(@Result, 1) = N'-'
        SET @Result = LEFT(@Result, LEN(@Result) - 1);

    IF @Result IS NULL OR @Result = N''
        SET @Result = N'isletme';

    SET @Base = @Result;

    SET @SuffixNumber = CASE
        WHEN @Base IN (N'api', N'admin', N'login', N'register', N'profile', N'dashboard', N'settings', N'support')
            THEN 2
        ELSE 1
    END;

    WHILE 1 = 1
    BEGIN
        IF @SuffixNumber = 1
        BEGIN
            SET @Candidate = @Base;
        END
        ELSE
        BEGIN
            SET @Suffix = N'-' + CAST(@SuffixNumber AS nvarchar(12));
            SET @Trimmed = LEFT(@Base, 80 - LEN(@Suffix));

            WHILE LEN(@Trimmed) > 0 AND RIGHT(@Trimmed, 1) = N'-'
                SET @Trimmed = LEFT(@Trimmed, LEN(@Trimmed) - 1);

            IF @Trimmed IS NULL OR @Trimmed = N''
                SET @Trimmed = N'isletme';

            SET @Candidate = @Trimmed + @Suffix;
        END

        IF NOT EXISTS (SELECT 1 FROM @Taken WHERE Slug = @Candidate)
            AND @Candidate NOT IN (N'api', N'admin', N'login', N'register', N'profile', N'dashboard', N'settings', N'support')
            BREAK;

        SET @SuffixNumber = @SuffixNumber + 1;
    END

    UPDATE Businesses SET Slug = @Candidate WHERE Id = @BusinessId;
    INSERT INTO @Taken (Slug) VALUES (@Candidate);

    FETCH NEXT FROM BusinessCursor INTO @BusinessId, @Name;
END

CLOSE BusinessCursor;
DEALLOCATE BusinessCursor;
");

            migrationBuilder.AlterColumn<string>(
                name: "Slug",
                table: "Businesses",
                type: "nvarchar(80)",
                maxLength: 80,
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(80)",
                oldMaxLength: 80,
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Businesses_Slug",
                table: "Businesses",
                column: "Slug",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Users_PasswordResetCodeHash",
                table: "Users");

            migrationBuilder.DropIndex(
                name: "UX_Businesses_Slug",
                table: "Businesses");

            migrationBuilder.DropColumn(
                name: "PasswordResetAttemptCount",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PasswordResetCodeConsumedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PasswordResetCodeExpiresAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PasswordResetCodeHash",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "PasswordResetRequestedAt",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "Slug",
                table: "Businesses");
        }
    }
}
