using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Hamgam.Inventory.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddReservationOwnership : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Historical consumption cannot be reconstructed without an approved reconciliation.
            migrationBuilder.Sql("IF EXISTS (SELECT 1 FROM [inventory].[DepartureConsumptions]) THROW 51000, 'Reservation history requires reconciliation before migration.', 1;");
            migrationBuilder.CreateTable(
                name: "Reservations",
                schema: "inventory",
                columns: table => new
                {
                    Id = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Company = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Fulfillment = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Line = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Warehouse = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Good = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Uom = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    OriginalBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    CreatedBy = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false),
                    Revision = table.Column<int>(type: "int", nullable: false),
                    Version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Reservations", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ReservationFacts",
                schema: "inventory",
                columns: table => new
                {
                    ReservationId = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    Sequence = table.Column<int>(type: "int", nullable: false),
                    Kind = table.Column<int>(type: "int", nullable: false),
                    DepartureId = table.Column<byte[]>(type: "varbinary(258)", nullable: true),
                    AmountBits = table.Column<byte[]>(type: "binary(16)", nullable: false),
                    Actor = table.Column<byte[]>(type: "varbinary(258)", nullable: false),
                    At = table.Column<DateTimeOffset>(type: "datetimeoffset", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ReservationFacts", x => new { x.ReservationId, x.Sequence });
                    table.CheckConstraint("CK_ReservationFacts_Kind", "([Kind] = 1 AND [DepartureId] IS NOT NULL) OR ([Kind] = 2 AND [DepartureId] IS NULL)");
                    table.ForeignKey(
                        name: "FK_ReservationFacts_Reservations_ReservationId",
                        column: x => x.ReservationId,
                        principalSchema: "inventory",
                        principalTable: "Reservations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ReservationFacts_StockDepartures_DepartureId",
                        column: x => x.DepartureId,
                        principalSchema: "inventory",
                        principalTable: "StockDepartures",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ReservationFacts_DepartureId",
                schema: "inventory",
                table: "ReservationFacts",
                column: "DepartureId");

            migrationBuilder.CreateIndex(
                name: "IX_ReservationFacts_ReservationId_DepartureId",
                schema: "inventory",
                table: "ReservationFacts",
                columns: new[] { "ReservationId", "DepartureId" },
                unique: true,
                filter: "[DepartureId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Company_Fulfillment_Line",
                schema: "inventory",
                table: "Reservations",
                columns: new[] { "Company", "Fulfillment", "Line" });

            migrationBuilder.CreateIndex(
                name: "IX_Reservations_Company_Warehouse_Good",
                schema: "inventory",
                table: "Reservations",
                columns: new[] { "Company", "Warehouse", "Good" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ReservationFacts",
                schema: "inventory");

            migrationBuilder.DropTable(
                name: "Reservations",
                schema: "inventory");
        }
    }
}
