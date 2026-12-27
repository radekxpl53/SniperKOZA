using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SniperKOZA.Modules.Billing.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddTimedDiscounts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "timed_discounts",
                schema: "billing",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    code = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    target_addon_type = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    discount_percent = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    is_active = table.Column<bool>(type: "boolean", nullable: false),
                    starts_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_timed_discounts", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_timed_discounts_code",
                schema: "billing",
                table: "timed_discounts",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_timed_discounts_is_active_expires_at_utc",
                schema: "billing",
                table: "timed_discounts",
                columns: new[] { "is_active", "expires_at_utc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "timed_discounts",
                schema: "billing");
        }
    }
}
