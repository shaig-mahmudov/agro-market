using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AgroMarket.Api.Database.Migrations
{
    /// <inheritdoc />
    public partial class AddMarketplaceTrustAndDiscoveryFeatures : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsSuspended",
                table: "users",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "SuspendedAt",
                table: "users",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SuspendedReason",
                table: "users",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TrustScore",
                table: "users",
                type: "integer",
                nullable: false,
                defaultValue: 100);

            migrationBuilder.AddColumn<bool>(
                name: "AutoPauseWhenOutOfStock",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DailyAutoRestockKg",
                table: "products",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HighlightPriority",
                table: "products",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "IsAutoPaused",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsHighlighted",
                table: "products",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastAutoRestockDate",
                table: "products",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "LastLowStockAlertAt",
                table: "products",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "LowStockThresholdKg",
                table: "products",
                type: "numeric(12,2)",
                precision: 12,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "RequestIpAddress",
                table: "otp_challenges",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ApproxDeliveryHoursMax",
                table: "business_profiles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ApproxDeliveryHoursMin",
                table: "business_profiles",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "AverageRating",
                table: "business_profiles",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "AvgAccuracyRating",
                table: "business_profiles",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "AvgCommunicationRating",
                table: "business_profiles",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "AvgDeliveryRating",
                table: "business_profiles",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "AvgPackagingRating",
                table: "business_profiles",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "AvgQualityRating",
                table: "business_profiles",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "AvgValueRating",
                table: "business_profiles",
                type: "numeric(3,2)",
                precision: 3,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "HighlightBadge",
                table: "business_profiles",
                type: "character varying(80)",
                maxLength: 80,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "HighlightPriority",
                table: "business_profiles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "HighlightedUntil",
                table: "business_profiles",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsHighlighted",
                table: "business_profiles",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "ReviewCount",
                table: "business_profiles",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string[]>(
                name: "SupportedFulfillmentTypes",
                table: "business_profiles",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.CreateTable(
                name: "farmer_reviews",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: false),
                    FarmerId = table.Column<Guid>(type: "uuid", nullable: false),
                    RestaurantId = table.Column<Guid>(type: "uuid", nullable: false),
                    QualityRating = table.Column<int>(type: "integer", nullable: false),
                    AccuracyRating = table.Column<int>(type: "integer", nullable: false),
                    PackagingRating = table.Column<int>(type: "integer", nullable: false),
                    DeliveryRating = table.Column<int>(type: "integer", nullable: false),
                    CommunicationRating = table.Column<int>(type: "integer", nullable: false),
                    ValueRating = table.Column<int>(type: "integer", nullable: false),
                    OverallRating = table.Column<decimal>(type: "numeric(3,2)", precision: 3, scale: 2, nullable: false),
                    Comment = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    PhotoUrls = table.Column<string[]>(type: "text[]", nullable: false),
                    FarmerReply = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    FarmerRepliedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    ModerationStatus = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ModerationNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ReviewerIpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_farmer_reviews", x => x.Id);
                    table.ForeignKey(
                        name: "FK_farmer_reviews_orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_farmer_reviews_users_FarmerId",
                        column: x => x.FarmerId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_farmer_reviews_users_RestaurantId",
                        column: x => x.RestaurantId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "fraud_alerts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RuleCode = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    Severity = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    SubjectUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    RelatedOrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    RelatedProductId = table.Column<Guid>(type: "uuid", nullable: true),
                    RelatedReviewId = table.Column<Guid>(type: "uuid", nullable: true),
                    Summary = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    MetadataJson = table.Column<string>(type: "jsonb", nullable: true),
                    Status = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ResolvedByUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolutionNote = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_fraud_alerts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_fraud_alerts_users_ResolvedByUserId",
                        column: x => x.ResolvedByUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_fraud_alerts_users_SubjectUserId",
                        column: x => x.SubjectUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "security_audit_logs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Action = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    TargetType = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    TargetId = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    IpAddress = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: true),
                    DetailsJson = table.Column<string>(type: "jsonb", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_security_audit_logs", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "stock_movements",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProductId = table.Column<Guid>(type: "uuid", nullable: false),
                    OrderId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActorUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    MovementType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DeltaKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    BalanceBeforeKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    BalanceAfterKg = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    Reason = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_movements", x => x.Id);
                    table.ForeignKey(
                        name: "FK_stock_movements_orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_stock_movements_products_ProductId",
                        column: x => x.ProductId,
                        principalTable: "products",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_stock_movements_users_ActorUserId",
                        column: x => x.ActorUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateIndex(
                name: "IX_otp_challenges_RequestIpAddress_CreatedAt",
                table: "otp_challenges",
                columns: new[] { "RequestIpAddress", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_business_profiles_ApproxDeliveryHoursMax",
                table: "business_profiles",
                column: "ApproxDeliveryHoursMax");

            migrationBuilder.CreateIndex(
                name: "IX_business_profiles_AverageRating",
                table: "business_profiles",
                column: "AverageRating");

            migrationBuilder.CreateIndex(
                name: "IX_business_profiles_IsHighlighted_HighlightPriority",
                table: "business_profiles",
                columns: new[] { "IsHighlighted", "HighlightPriority" });

            migrationBuilder.CreateIndex(
                name: "IX_farmer_reviews_FarmerId_ModerationStatus_CreatedAt",
                table: "farmer_reviews",
                columns: new[] { "FarmerId", "ModerationStatus", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_farmer_reviews_OrderId",
                table: "farmer_reviews",
                column: "OrderId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_farmer_reviews_RestaurantId_CreatedAt",
                table: "farmer_reviews",
                columns: new[] { "RestaurantId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_fraud_alerts_ResolvedByUserId",
                table: "fraud_alerts",
                column: "ResolvedByUserId");

            migrationBuilder.CreateIndex(
                name: "IX_fraud_alerts_RuleCode",
                table: "fraud_alerts",
                column: "RuleCode");

            migrationBuilder.CreateIndex(
                name: "IX_fraud_alerts_Status_Severity_CreatedAt",
                table: "fraud_alerts",
                columns: new[] { "Status", "Severity", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_fraud_alerts_SubjectUserId_CreatedAt",
                table: "fraud_alerts",
                columns: new[] { "SubjectUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_security_audit_logs_ActorUserId_CreatedAt",
                table: "security_audit_logs",
                columns: new[] { "ActorUserId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_security_audit_logs_CreatedAt",
                table: "security_audit_logs",
                column: "CreatedAt");

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_ActorUserId",
                table: "stock_movements",
                column: "ActorUserId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_OrderId",
                table: "stock_movements",
                column: "OrderId");

            migrationBuilder.CreateIndex(
                name: "IX_stock_movements_ProductId_CreatedAt",
                table: "stock_movements",
                columns: new[] { "ProductId", "CreatedAt" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "farmer_reviews");

            migrationBuilder.DropTable(
                name: "fraud_alerts");

            migrationBuilder.DropTable(
                name: "security_audit_logs");

            migrationBuilder.DropTable(
                name: "stock_movements");

            migrationBuilder.DropIndex(
                name: "IX_otp_challenges_RequestIpAddress_CreatedAt",
                table: "otp_challenges");

            migrationBuilder.DropIndex(
                name: "IX_business_profiles_ApproxDeliveryHoursMax",
                table: "business_profiles");

            migrationBuilder.DropIndex(
                name: "IX_business_profiles_AverageRating",
                table: "business_profiles");

            migrationBuilder.DropIndex(
                name: "IX_business_profiles_IsHighlighted_HighlightPriority",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "IsSuspended",
                table: "users");

            migrationBuilder.DropColumn(
                name: "SuspendedAt",
                table: "users");

            migrationBuilder.DropColumn(
                name: "SuspendedReason",
                table: "users");

            migrationBuilder.DropColumn(
                name: "TrustScore",
                table: "users");

            migrationBuilder.DropColumn(
                name: "AutoPauseWhenOutOfStock",
                table: "products");

            migrationBuilder.DropColumn(
                name: "DailyAutoRestockKg",
                table: "products");

            migrationBuilder.DropColumn(
                name: "HighlightPriority",
                table: "products");

            migrationBuilder.DropColumn(
                name: "IsAutoPaused",
                table: "products");

            migrationBuilder.DropColumn(
                name: "IsHighlighted",
                table: "products");

            migrationBuilder.DropColumn(
                name: "LastAutoRestockDate",
                table: "products");

            migrationBuilder.DropColumn(
                name: "LastLowStockAlertAt",
                table: "products");

            migrationBuilder.DropColumn(
                name: "LowStockThresholdKg",
                table: "products");

            migrationBuilder.DropColumn(
                name: "RequestIpAddress",
                table: "otp_challenges");

            migrationBuilder.DropColumn(
                name: "ApproxDeliveryHoursMax",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "ApproxDeliveryHoursMin",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "AverageRating",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "AvgAccuracyRating",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "AvgCommunicationRating",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "AvgDeliveryRating",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "AvgPackagingRating",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "AvgQualityRating",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "AvgValueRating",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "HighlightBadge",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "HighlightPriority",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "HighlightedUntil",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "IsHighlighted",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "ReviewCount",
                table: "business_profiles");

            migrationBuilder.DropColumn(
                name: "SupportedFulfillmentTypes",
                table: "business_profiles");
        }
    }
}
