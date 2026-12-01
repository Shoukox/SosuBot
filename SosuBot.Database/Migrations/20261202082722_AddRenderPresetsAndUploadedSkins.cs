using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SosuBot.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddRenderPresetsAndUploadedSkins : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "RenderPresets",
                table: "OsuUsers",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'{\"Active\":1,\"Inactive\":{}}'::jsonb");

            migrationBuilder.AddColumn<string>(
                name: "UploadedSkins",
                table: "OsuUsers",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");

            // Picking the built-in skin in /settings used to save "default.osk", which the render server rejects.
            migrationBuilder.Sql("""
                UPDATE "OsuUsers"
                SET "RenderSettings" = jsonb_set("RenderSettings", '{SkinName}', '"default"')
                WHERE "RenderSettings" ->> 'SkinName' = 'default.osk';
                """);

            migrationBuilder.UpdateData(
                table: "OsuUsers",
                keyColumn: "TelegramId",
                keyValue: 728384906L,
                columns: new[] { "RenderPresets", "UploadedSkins" },
                values: new object[] { "{\"Active\":1,\"Inactive\":{}}", "[]" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RenderPresets",
                table: "OsuUsers");

            migrationBuilder.DropColumn(
                name: "UploadedSkins",
                table: "OsuUsers");
        }
    }
}
