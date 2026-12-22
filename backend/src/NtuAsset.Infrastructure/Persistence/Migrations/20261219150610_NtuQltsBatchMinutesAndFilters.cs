using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NtuAsset.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class NtuQltsBatchMinutesAndFilters : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "IsLocked",
                table: "transfer_requests",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "IsUserAssignment",
                table: "transfer_requests",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateOnly>(
                name: "MinuteDate",
                table: "transfer_requests",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SignedMinuteFileName",
                table: "transfer_requests",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SignedMinuteFilePath",
                table: "transfer_requests",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BatchCode",
                table: "assets",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "BatchTotalQuantity",
                table: "assets",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "InstanceNo",
                table: "assets",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "PurchaseYear",
                table: "assets",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ReceiptVoucherNo",
                table: "assets",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "transfer_minute_items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    TransferRequestId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToAssignedUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transfer_minute_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_transfer_minute_items_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transfer_minute_items_locations_FromLocationId",
                        column: x => x.FromLocationId,
                        principalTable: "locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transfer_minute_items_locations_ToLocationId",
                        column: x => x.ToLocationId,
                        principalTable: "locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transfer_minute_items_transfer_requests_TransferRequestId",
                        column: x => x.TransferRequestId,
                        principalTable: "transfer_requests",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_transfer_minute_items_users_ToAssignedUserId",
                        column: x => x.ToAssignedUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_assets_BatchCode",
                table: "assets",
                column: "BatchCode");

            migrationBuilder.CreateIndex(
                name: "IX_assets_PurchaseYear",
                table: "assets",
                column: "PurchaseYear");

            migrationBuilder.CreateIndex(
                name: "IX_assets_ReceiptVoucherNo",
                table: "assets",
                column: "ReceiptVoucherNo");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_minute_items_AssetId",
                table: "transfer_minute_items",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_minute_items_FromLocationId",
                table: "transfer_minute_items",
                column: "FromLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_minute_items_ToAssignedUserId",
                table: "transfer_minute_items",
                column: "ToAssignedUserId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_minute_items_ToLocationId",
                table: "transfer_minute_items",
                column: "ToLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_minute_items_TransferRequestId_AssetId",
                table: "transfer_minute_items",
                columns: new[] { "TransferRequestId", "AssetId" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "transfer_minute_items");

            migrationBuilder.DropIndex(
                name: "IX_assets_BatchCode",
                table: "assets");

            migrationBuilder.DropIndex(
                name: "IX_assets_PurchaseYear",
                table: "assets");

            migrationBuilder.DropIndex(
                name: "IX_assets_ReceiptVoucherNo",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "IsLocked",
                table: "transfer_requests");

            migrationBuilder.DropColumn(
                name: "IsUserAssignment",
                table: "transfer_requests");

            migrationBuilder.DropColumn(
                name: "MinuteDate",
                table: "transfer_requests");

            migrationBuilder.DropColumn(
                name: "SignedMinuteFileName",
                table: "transfer_requests");

            migrationBuilder.DropColumn(
                name: "SignedMinuteFilePath",
                table: "transfer_requests");

            migrationBuilder.DropColumn(
                name: "BatchCode",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "BatchTotalQuantity",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "InstanceNo",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "PurchaseYear",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "ReceiptVoucherNo",
                table: "assets");
        }
    }
}
