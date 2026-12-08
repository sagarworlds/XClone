using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace XCloneAPI.Migrations
{
    /// <inheritdoc />
    public partial class AddQuotePosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_quote",
                table: "posts",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "quoted_post_id",
                table: "posts",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_posts_quoted_post_id",
                table: "posts",
                column: "quoted_post_id");

            migrationBuilder.AddForeignKey(
                name: "FK_posts_posts_quoted_post_id",
                table: "posts",
                column: "quoted_post_id",
                principalTable: "posts",
                principalColumn: "id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // IF EXISTS throughout: the local database was built by hand and may not have every object the
            // migrations create
            migrationBuilder.Sql("ALTER TABLE posts DROP CONSTRAINT IF EXISTS \"FK_posts_posts_quoted_post_id\";");
            migrationBuilder.Sql("DROP INDEX IF EXISTS \"IX_posts_quoted_post_id\";");
            migrationBuilder.Sql("ALTER TABLE posts DROP COLUMN IF EXISTS is_quote;");
            migrationBuilder.Sql("ALTER TABLE posts DROP COLUMN IF EXISTS quoted_post_id;");
        }
    }
}
