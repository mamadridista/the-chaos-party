using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ChaosParty.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddRoomIndexesAndConcurrencyToken : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "rooms",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "IX_rooms_Id",
                table: "rooms",
                column: "Id");

            migrationBuilder.CreateIndex(
                name: "IX_rooms_Status_CreatedAt",
                table: "rooms",
                columns: new[] { "Status", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_rooms_Id",
                table: "rooms");

            migrationBuilder.DropIndex(
                name: "IX_rooms_Status_CreatedAt",
                table: "rooms");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "rooms");
        }
    }
}
