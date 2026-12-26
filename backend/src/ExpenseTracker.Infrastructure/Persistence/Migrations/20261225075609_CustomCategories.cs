using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace ExpenseTracker.Infrastructure.Persistence.Migrations
{
    // Turns the 10 shared default categories into per-user categories.
    // The order matters: existing users get their own copies and their expenses are re-pointed BEFORE the shared rows are removed.
    /// <inheritdoc />
    public partial class CustomCategories : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_categories_UserId_Name",
                table: "categories");

            migrationBuilder.AddColumn<int>(
                name: "SortOrder",
                table: "categories",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            // The shared rows were inserted with explicit ids 1-10, which never advanced the identity sequence.
            // Move it past them, otherwise the first copy would try to reuse id 1.
            migrationBuilder.Sql(@"
                SELECT setval(pg_get_serial_sequence('categories', 'Id'),
                              GREATEST((SELECT COALESCE(MAX(""Id""), 0) FROM categories), 10) + 1, false);");

            // Every existing user gets their own copy of each shared category, keeping the original order (1-10 -> 0-9).
            migrationBuilder.Sql(@"
                INSERT INTO categories (""Name"", ""UserId"", ""SortOrder"")
                SELECT shared.""Name"", u.""Id"", shared.""Id"" - 1
                FROM ""AspNetUsers"" u
                CROSS JOIN categories shared
                WHERE shared.""UserId"" IS NULL;");

            // Re-point each user's expenses from the shared category to that user's copy with the same name.
            migrationBuilder.Sql(@"
                UPDATE expenses e
                SET ""CategoryId"" = mine.""Id""
                FROM categories shared
                JOIN categories mine ON mine.""Name"" = shared.""Name"" AND mine.""UserId"" IS NOT NULL
                WHERE shared.""UserId"" IS NULL
                  AND e.""CategoryId"" = shared.""Id""
                  AND mine.""UserId"" = e.""UserId"";");

            // Nothing references the shared rows any more.
            migrationBuilder.Sql(@"DELETE FROM categories WHERE ""UserId"" IS NULL;");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "categories",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"),
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_categories_UserId_Name",
                table: "categories",
                columns: new[] { "UserId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_categories_UserId_SortOrder",
                table: "categories",
                columns: new[] { "UserId", "SortOrder" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_categories_UserId_Name",
                table: "categories");

            migrationBuilder.DropIndex(
                name: "IX_categories_UserId_SortOrder",
                table: "categories");

            migrationBuilder.AlterColumn<Guid>(
                name: "UserId",
                table: "categories",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.InsertData(
                table: "categories",
                columns: new[] { "Id", "Name", "UserId" },
                values: new object[,]
                {
                    { 1, "Food", null },
                    { 2, "Transportation", null },
                    { 3, "Shopping", null },
                    { 4, "Entertainment", null },
                    { 5, "Bills & Utilities", null },
                    { 6, "Healthcare", null },
                    { 7, "Education", null },
                    { 8, "Rent", null },
                    { 9, "Travel", null },
                    { 10, "Other", null }
                });

            // Back to the shared categories: expenses move to the shared category with the same name.
            // A custom category has no shared equivalent, so its expenses fall back to "Other" (id 10).
            migrationBuilder.Sql(@"
                UPDATE expenses e
                SET ""CategoryId"" = COALESCE(
                    (SELECT shared.""Id"" FROM categories shared
                     WHERE shared.""UserId"" IS NULL AND shared.""Name"" = mine.""Name""), 10)
                FROM categories mine
                WHERE e.""CategoryId"" = mine.""Id"" AND mine.""UserId"" IS NOT NULL;");

            migrationBuilder.Sql(@"DELETE FROM categories WHERE ""UserId"" IS NOT NULL;");

            migrationBuilder.DropColumn(
                name: "SortOrder",
                table: "categories");

            migrationBuilder.CreateIndex(
                name: "IX_categories_UserId_Name",
                table: "categories",
                columns: new[] { "UserId", "Name" },
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }
    }
}
