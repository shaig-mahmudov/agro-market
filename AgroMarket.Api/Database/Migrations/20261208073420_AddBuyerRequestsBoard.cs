using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgroMarket.Api.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddBuyerRequestsBoard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "buyer_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BuyerId = table.Column<Guid>(type: "uuid", nullable: false),
                    BuyerType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Category = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    ProductName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    QuantityKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    NeededByDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Region = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    DeliveryAddress = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: true),
                    TargetMaxPricePerKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    FulfillmentType = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    IsOrganicPreferred = table.Column<bool>(type: "boolean", nullable: false),
                    ContactPhone = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    Notes = table.Column<string>(type: "character varying(1500)", maxLength: 1500, nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    AcceptedOfferId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_buyer_requests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_buyer_requests_users_BuyerId",
                        column: x => x.BuyerId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "buyer_request_offers",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BuyerRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uuid", nullable: false),
                    OfferedPricePerKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    AvailableQuantityKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ProposedDeliveryDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Message = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_buyer_request_offers", x => x.Id);
                    table.ForeignKey(
                        name: "FK_buyer_request_offers_buyer_requests_BuyerRequestId",
                        column: x => x.BuyerRequestId,
                        principalTable: "buyer_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_buyer_request_offers_users_FarmerId",
                        column: x => x.FarmerId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_buyer_request_offers_BuyerRequestId_FarmerId",
                table: "buyer_request_offers",
                columns: new[] { "BuyerRequestId", "FarmerId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_buyer_request_offers_BuyerRequestId_Status",
                table: "buyer_request_offers",
                columns: new[] { "BuyerRequestId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_buyer_request_offers_FarmerId_CreatedAt",
                table: "buyer_request_offers",
                columns: new[] { "FarmerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_buyer_requests_BuyerId_CreatedAt",
                table: "buyer_requests",
                columns: new[] { "BuyerId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_buyer_requests_BuyerType_Status",
                table: "buyer_requests",
                columns: new[] { "BuyerType", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_buyer_requests_Category_Status",
                table: "buyer_requests",
                columns: new[] { "Category", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_buyer_requests_Status_NeededByDate",
                table: "buyer_requests",
                columns: new[] { "Status", "NeededByDate" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "buyer_request_offers");

            migrationBuilder.DropTable(
                name: "buyer_requests");
        }
    }
}
