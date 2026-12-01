using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SosuBot.Database.Migrations
{
    /// <inheritdoc />
    public partial class Add_BeatmapColors_BeatmapHitsounds_RenderSettings : Migration
    {
        // Only the snapshot changes: RenderSettings is jsonb, and a missing key reads as the default. The generated
        // UpdateData would reset the seeded admin's own render settings.

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
        }
    }
}
