using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SniperKOZA.Modules.Matches.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialMatches : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "matches");

            migrationBuilder.CreateTable(
                name: "ingest_jobs",
                schema: "matches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: false),
                    steam_id64 = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    match_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    source_type = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    temp_file_path = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    error_message = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ingest_jobs", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "match_records",
                schema: "matches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    match_id = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    map_name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    played_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    score_team_a = table.Column<int>(type: "integer", nullable: false),
                    score_team_b = table.Column<int>(type: "integer", nullable: false),
                    replay_status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_match_records", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "player_career_stats",
                schema: "matches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    steam_id64 = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    matches_count = table.Column<int>(type: "integer", nullable: false),
                    ema5_adr = table.Column<double>(type: "double precision", nullable: false),
                    ema5_kast = table.Column<double>(type: "double precision", nullable: false),
                    ema5_entry_success = table.Column<double>(type: "double precision", nullable: false),
                    ema5_utility_damage = table.Column<double>(type: "double precision", nullable: false),
                    ema5_clutch_winrate = table.Column<double>(type: "double precision", nullable: false),
                    ema5_flash_assists = table.Column<double>(type: "double precision", nullable: false),
                    ema5_headshot_percent = table.Column<double>(type: "double precision", nullable: false),
                    fcm_membership_json = table.Column<string>(type: "jsonb", nullable: true),
                    dominant_tactical_role = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    dominant_weapon_role = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    updated_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_player_career_stats", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "match_player_stats",
                schema: "matches",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    match_record_id = table.Column<Guid>(type: "uuid", nullable: false),
                    steam_id64 = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    team_side = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    won_match = table.Column<bool>(type: "boolean", nullable: false),
                    kills = table.Column<int>(type: "integer", nullable: false),
                    deaths = table.Column<int>(type: "integer", nullable: false),
                    assists = table.Column<int>(type: "integer", nullable: false),
                    adr = table.Column<double>(type: "double precision", nullable: false),
                    kast = table.Column<double>(type: "double precision", nullable: false),
                    entry_success = table.Column<double>(type: "double precision", nullable: false),
                    first_kills = table.Column<int>(type: "integer", nullable: false),
                    first_deaths = table.Column<int>(type: "integer", nullable: false),
                    trade_kills = table.Column<int>(type: "integer", nullable: false),
                    clutch_winrate = table.Column<double>(type: "double precision", nullable: false),
                    utility_damage = table.Column<double>(type: "double precision", nullable: false),
                    flash_assists = table.Column<double>(type: "double precision", nullable: false),
                    headshot_percent = table.Column<double>(type: "double precision", nullable: false),
                    impact_rating = table.Column<double>(type: "double precision", nullable: false),
                    consistency_index = table.Column<double>(type: "double precision", nullable: false),
                    dominant_weapon_category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_match_player_stats", x => x.id);
                    table.ForeignKey(
                        name: "FK_match_player_stats_match_records_match_record_id",
                        column: x => x.match_record_id,
                        principalSchema: "matches",
                        principalTable: "match_records",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ingest_jobs_steam_id64_match_id",
                schema: "matches",
                table: "ingest_jobs",
                columns: new[] { "steam_id64", "match_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ingest_jobs_user_id",
                schema: "matches",
                table: "ingest_jobs",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_match_player_stats_match_record_id_steam_id64",
                schema: "matches",
                table: "match_player_stats",
                columns: new[] { "match_record_id", "steam_id64" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_match_player_stats_steam_id64",
                schema: "matches",
                table: "match_player_stats",
                column: "steam_id64");

            migrationBuilder.CreateIndex(
                name: "IX_match_records_match_id",
                schema: "matches",
                table: "match_records",
                column: "match_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_match_records_played_at_utc",
                schema: "matches",
                table: "match_records",
                column: "played_at_utc");

            migrationBuilder.CreateIndex(
                name: "IX_player_career_stats_steam_id64",
                schema: "matches",
                table: "player_career_stats",
                column: "steam_id64",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ingest_jobs",
                schema: "matches");

            migrationBuilder.DropTable(
                name: "match_player_stats",
                schema: "matches");

            migrationBuilder.DropTable(
                name: "player_career_stats",
                schema: "matches");

            migrationBuilder.DropTable(
                name: "match_records",
                schema: "matches");
        }
    }
}
