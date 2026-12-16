using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SniperKOZA.Modules.Squads.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialSquadsSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "squads");

            migrationBuilder.CreateTable(
                name: "squads",
                schema: "squads",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    leader_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tag = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: true),
                    description = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    target_rank = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    logo_path = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    role_balance_index = table.Column<double>(type: "double precision", nullable: true),
                    predicted_win_share = table.Column<double>(type: "double precision", nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_squads", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "squad_members",
                schema: "squads",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    squad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    display_name = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    tactical_role = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    is_captain = table.Column<bool>(type: "boolean", nullable: false),
                    joined_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_squad_members", x => x.id);
                    table.ForeignKey(
                        name: "FK_squad_members_squads_squad_id",
                        column: x => x.squad_id,
                        principalSchema: "squads",
                        principalTable: "squads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_squad_members_squad_id_user_id",
                schema: "squads",
                table: "squad_members",
                columns: new[] { "squad_id", "user_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_squads_leader_id",
                schema: "squads",
                table: "squads",
                column: "leader_id");

            migrationBuilder.CreateIndex(
                name: "IX_squads_name",
                schema: "squads",
                table: "squads",
                column: "name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "squad_members",
                schema: "squads");

            migrationBuilder.DropTable(
                name: "squads",
                schema: "squads");
        }
    }
}
