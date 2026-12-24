using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NtuAsset.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAssetTechnicianAndCustody : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "AssignedTechnicianId",
                table: "maintenance_tickets",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TechnicianReportNote",
                table: "maintenance_tickets",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "TechnicianSubmittedAt",
                table: "maintenance_tickets",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "TechnicianSuggestsUnrepairable",
                table: "maintenance_tickets",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "CustodianUserId",
                table: "locations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "OperatorUserId",
                table: "assets",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_maintenance_tickets_AssignedTechnicianId",
                table: "maintenance_tickets",
                column: "AssignedTechnicianId");

            migrationBuilder.CreateIndex(
                name: "IX_locations_CustodianUserId",
                table: "locations",
                column: "CustodianUserId");

            migrationBuilder.CreateIndex(
                name: "IX_assets_OperatorUserId",
                table: "assets",
                column: "OperatorUserId");

            migrationBuilder.AddForeignKey(
                name: "FK_assets_users_OperatorUserId",
                table: "assets",
                column: "OperatorUserId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_locations_users_CustodianUserId",
                table: "locations",
                column: "CustodianUserId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_maintenance_tickets_users_AssignedTechnicianId",
                table: "maintenance_tickets",
                column: "AssignedTechnicianId",
                principalTable: "users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_assets_users_OperatorUserId",
                table: "assets");

            migrationBuilder.DropForeignKey(
                name: "FK_locations_users_CustodianUserId",
                table: "locations");

            migrationBuilder.DropForeignKey(
                name: "FK_maintenance_tickets_users_AssignedTechnicianId",
                table: "maintenance_tickets");

            migrationBuilder.DropIndex(
                name: "IX_maintenance_tickets_AssignedTechnicianId",
                table: "maintenance_tickets");

            migrationBuilder.DropIndex(
                name: "IX_locations_CustodianUserId",
                table: "locations");

            migrationBuilder.DropIndex(
                name: "IX_assets_OperatorUserId",
                table: "assets");

            migrationBuilder.DropColumn(
                name: "AssignedTechnicianId",
                table: "maintenance_tickets");

            migrationBuilder.DropColumn(
                name: "TechnicianReportNote",
                table: "maintenance_tickets");

            migrationBuilder.DropColumn(
                name: "TechnicianSubmittedAt",
                table: "maintenance_tickets");

            migrationBuilder.DropColumn(
                name: "TechnicianSuggestsUnrepairable",
                table: "maintenance_tickets");

            migrationBuilder.DropColumn(
                name: "CustodianUserId",
                table: "locations");

            migrationBuilder.DropColumn(
                name: "OperatorUserId",
                table: "assets");
        }
    }
}
