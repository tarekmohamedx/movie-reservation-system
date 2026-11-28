using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MovieReservationSystem.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class Sprint5_ReservationHolds : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_ReservationSeats_SeatId",
                table: "ReservationSeats");

            migrationBuilder.AddColumn<DateTime>(
                name: "ReleasedAt",
                table: "ReservationSeats",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "ShowtimeId",
                table: "ReservationSeats",
                type: "uniqueidentifier",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            // Backfill the denormalised ShowtimeId from the parent reservation
            // before the FK is added (no rows in a fresh dev DB, but safe if present).
            migrationBuilder.Sql(
                "UPDATE rs SET rs.ShowtimeId = r.ShowtimeId " +
                "FROM ReservationSeats rs INNER JOIN Reservations r ON r.Id = rs.ReservationId " +
                "WHERE rs.ShowtimeId = '00000000-0000-0000-0000-000000000000'");

            migrationBuilder.CreateTable(
                name: "BookingAttempts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ShowtimeId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Reason = table.Column<int>(type: "int", nullable: false),
                    SeatLabels = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    AttemptedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_BookingAttempts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_BookingAttempts_Showtimes_ShowtimeId",
                        column: x => x.ShowtimeId,
                        principalTable: "Showtimes",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_BookingAttempts_Users_UserId",
                        column: x => x.UserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReservationSeats_ActiveSeatPerShowtime",
                table: "ReservationSeats",
                columns: new[] { "SeatId", "ShowtimeId" },
                unique: true,
                filter: "[ReleasedAt] IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ReservationSeats_ShowtimeId",
                table: "ReservationSeats",
                column: "ShowtimeId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingAttempts_ShowtimeId",
                table: "BookingAttempts",
                column: "ShowtimeId");

            migrationBuilder.CreateIndex(
                name: "IX_BookingAttempts_UserId",
                table: "BookingAttempts",
                column: "UserId");

            migrationBuilder.AddForeignKey(
                name: "FK_ReservationSeats_Showtimes_ShowtimeId",
                table: "ReservationSeats",
                column: "ShowtimeId",
                principalTable: "Showtimes",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_ReservationSeats_Showtimes_ShowtimeId",
                table: "ReservationSeats");

            migrationBuilder.DropTable(
                name: "BookingAttempts");

            migrationBuilder.DropIndex(
                name: "IX_ReservationSeats_ActiveSeatPerShowtime",
                table: "ReservationSeats");

            migrationBuilder.DropIndex(
                name: "IX_ReservationSeats_ShowtimeId",
                table: "ReservationSeats");

            migrationBuilder.DropColumn(
                name: "ReleasedAt",
                table: "ReservationSeats");

            migrationBuilder.DropColumn(
                name: "ShowtimeId",
                table: "ReservationSeats");

            migrationBuilder.CreateIndex(
                name: "IX_ReservationSeats_SeatId",
                table: "ReservationSeats",
                column: "SeatId");
        }
    }
}
