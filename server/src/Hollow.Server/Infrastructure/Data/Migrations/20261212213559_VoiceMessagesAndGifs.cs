using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hollow.Server.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class VoiceMessagesAndGifs : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "voice_duration_ms",
                table: "attachments",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "waveform",
                table: "attachments",
                type: "bytea",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "gifs",
                columns: table => new
                {
                    message_id = table.Column<Guid>(type: "uuid", nullable: false),
                    slug = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    url = table.Column<string>(type: "character varying(2048)", maxLength: 2048, nullable: false),
                    width = table.Column<int>(type: "integer", nullable: false),
                    height = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_gifs", x => x.message_id);
                    table.ForeignKey(
                        name: "fk_gifs_messages_message_id",
                        column: x => x.message_id,
                        principalTable: "messages",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "gifs");

            migrationBuilder.DropColumn(
                name: "voice_duration_ms",
                table: "attachments");

            migrationBuilder.DropColumn(
                name: "waveform",
                table: "attachments");
        }
    }
}
