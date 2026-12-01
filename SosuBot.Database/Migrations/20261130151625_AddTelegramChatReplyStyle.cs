using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SosuBot.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddTelegramChatReplyStyle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Every chat answers with text until someone picks pictures in /start.
            migrationBuilder.AddColumn<int>(
                name: "ReplyStyle",
                table: "TelegramChats",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ReplyStyle",
                table: "TelegramChats");
        }
    }
}
