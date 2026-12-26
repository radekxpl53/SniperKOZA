using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SniperKOZA.Modules.Billing.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddLfgPosts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "lfg_posts",
                schema: "billing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    squad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    author_user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    squad_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    title = table.Column<string>(type: "character varying(140)", maxLength: 140, nullable: false),
                    description = table.Column<string>(type: "character varying(1200)", maxLength: 1200, nullable: false),
                    desired_role = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    min_rank = table.Column<int>(type: "integer", nullable: false),
                    preferred_maps = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    is_promoted = table.Column<bool>(type: "boolean", nullable: false),
                    promoted_until_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_lfg_posts", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_lfg_posts_desired_role_min_rank",
                schema: "billing",
                table: "lfg_posts",
                columns: new[] { "desired_role", "min_rank" });

            migrationBuilder.CreateIndex(
                name: "IX_lfg_posts_is_active_is_promoted_created_at_utc",
                schema: "billing",
                table: "lfg_posts",
                columns: new[] { "is_active", "is_promoted", "created_at_utc" });

            migrationBuilder.CreateIndex(
                name: "IX_lfg_posts_squad_id",
                schema: "billing",
                table: "lfg_posts",
                column: "squad_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "lfg_posts",
                schema: "billing");
        }
    }
}
