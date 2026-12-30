using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChaosParty.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class FixRoomPlayerIndex : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_rooms_Id",
                table: "rooms");

            migrationBuilder.CreateIndex(
                name: "IX_room_players_Id",
                table: "room_players",
                column: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_room_players_Id",
                table: "room_players");

            migrationBuilder.CreateIndex(
                name: "IX_rooms_Id",
                table: "rooms",
                column: "Id");
        }
    }
}
