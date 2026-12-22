using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NtuAsset.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase4OperationsAndPublicDisclosure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "asset_usage_logs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    LoggedById = table.Column<Guid>(type: "uuid", nullable: false),
                    UsageDate = table.Column<DateOnly>(type: "date", nullable: false),
                    HoursUsed = table.Column<decimal>(type: "numeric(10,2)", precision: 10, scale: 2, nullable: false),
                    SessionCount = table.Column<int>(type: "integer", nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asset_usage_logs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_asset_usage_logs_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_asset_usage_logs_users_LoggedById",
                        column: x => x.LoggedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "audit_sessions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    SessionType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CutoffTimestamp = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ScopeUnitId = table.Column<Guid>(type: "uuid", nullable: true),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    CreatedById = table.Column<Guid>(type: "uuid", nullable: false),
                    ClosedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_sessions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_audit_sessions_organization_units_ScopeUnitId",
                        column: x => x.ScopeUnitId,
                        principalTable: "organization_units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_audit_sessions_users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "exploitation_contracts",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ProposalNo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    ContractNo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    ParentProposalId = table.Column<Guid>(type: "uuid", nullable: true),
                    PartnerName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    LeaseMethod = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                    EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                    ContractValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    LesseeAddedInvestmentValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CostDepreciation = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CostValuationAuction = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CostManagement = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CostOther = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    HasThreeRequiredDocs = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_exploitation_contracts", x => x.Id);
                    table.ForeignKey(
                        name: "FK_exploitation_contracts_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "feedback_suggestions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SubmittedById = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Content = table.Column<string>(type: "text", nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ResponseNote = table.Column<string>(type: "text", nullable: true),
                    RespondedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_feedback_suggestions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_feedback_suggestions_users_SubmittedById",
                        column: x => x.SubmittedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "gate_pass_logs",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    CarrierUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    SecurityUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Purpose = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CheckedOutAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ReturnedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_gate_pass_logs", x => x.Id);
                    table.ForeignKey(
                        name: "FK_gate_pass_logs_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_gate_pass_logs_users_CarrierUserId",
                        column: x => x.CarrierUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_gate_pass_logs_users_SecurityUserId",
                        column: x => x.SecurityUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "incident_reports",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportNo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReporterId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsCrossUnitReport = table.Column<bool>(type: "boolean", nullable: false),
                    Severity = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Description = table.Column<string>(type: "text", nullable: false),
                    PhotoUrl = table.Column<string>(type: "text", nullable: true),
                    IsForceMajeure = table.Column<bool>(type: "boolean", nullable: false),
                    CompensationType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    CompensationAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    ReplacementAssetId = table.Column<Guid>(type: "uuid", nullable: true),
                    ResolutionNote = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ResolvedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_incident_reports", x => x.Id);
                    table.ForeignKey(
                        name: "FK_incident_reports_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_incident_reports_users_ReporterId",
                        column: x => x.ReporterId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "maintenance_tickets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    FormCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    ReportedById = table.Column<Guid>(type: "uuid", nullable: false),
                    MaintenanceType = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    IssueDescription = table.Column<string>(type: "text", nullable: false),
                    ResolutionNote = table.Column<string>(type: "text", nullable: true),
                    ActualCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    IsRecoveryInitiative = table.Column<bool>(type: "boolean", nullable: false),
                    IsUnrepairable = table.Column<bool>(type: "boolean", nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    HandledByHtId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_maintenance_tickets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_maintenance_tickets_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_maintenance_tickets_users_ReportedById",
                        column: x => x.ReportedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "regulation_documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    DocNumber = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Category = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    IssuedDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Summary = table.Column<string>(type: "text", nullable: false),
                    FileUrl = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_regulation_documents", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "audit_items",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    SessionId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: true),
                    SurplusAssetName = table.Column<string>(type: "text", nullable: true),
                    ExpectedLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActualLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    Result = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    ScannedById = table.Column<Guid>(type: "uuid", nullable: true),
                    ScannedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    AdjustmentStatus = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_items", x => x.Id);
                    table.ForeignKey(
                        name: "FK_audit_items_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_audit_items_audit_sessions_SessionId",
                        column: x => x.SessionId,
                        principalTable: "audit_sessions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_audit_items_locations_ActualLocationId",
                        column: x => x.ActualLocationId,
                        principalTable: "locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_audit_items_locations_ExpectedLocationId",
                        column: x => x.ExpectedLocationId,
                        principalTable: "locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_asset_usage_logs_AssetId_UsageDate",
                table: "asset_usage_logs",
                columns: new[] { "AssetId", "UsageDate" });

            migrationBuilder.CreateIndex(
                name: "IX_asset_usage_logs_LoggedById",
                table: "asset_usage_logs",
                column: "LoggedById");

            migrationBuilder.CreateIndex(
                name: "IX_audit_items_ActualLocationId",
                table: "audit_items",
                column: "ActualLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_items_AssetId",
                table: "audit_items",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_items_ExpectedLocationId",
                table: "audit_items",
                column: "ExpectedLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_items_SessionId_AssetId",
                table: "audit_items",
                columns: new[] { "SessionId", "AssetId" },
                unique: true,
                filter: "\"AssetId\" IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_audit_sessions_CreatedById",
                table: "audit_sessions",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_audit_sessions_ScopeUnitId",
                table: "audit_sessions",
                column: "ScopeUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_audit_sessions_SessionCode",
                table: "audit_sessions",
                column: "SessionCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_exploitation_contracts_AssetId",
                table: "exploitation_contracts",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_exploitation_contracts_ContractNo",
                table: "exploitation_contracts",
                column: "ContractNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_feedback_suggestions_SubmittedById",
                table: "feedback_suggestions",
                column: "SubmittedById");

            migrationBuilder.CreateIndex(
                name: "IX_gate_pass_logs_AssetId",
                table: "gate_pass_logs",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_gate_pass_logs_CarrierUserId",
                table: "gate_pass_logs",
                column: "CarrierUserId");

            migrationBuilder.CreateIndex(
                name: "IX_gate_pass_logs_SecurityUserId",
                table: "gate_pass_logs",
                column: "SecurityUserId");

            migrationBuilder.CreateIndex(
                name: "IX_incident_reports_AssetId",
                table: "incident_reports",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_incident_reports_ReporterId",
                table: "incident_reports",
                column: "ReporterId");

            migrationBuilder.CreateIndex(
                name: "IX_incident_reports_ReportNo",
                table: "incident_reports",
                column: "ReportNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_maintenance_tickets_AssetId",
                table: "maintenance_tickets",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_maintenance_tickets_FormCode",
                table: "maintenance_tickets",
                column: "FormCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_maintenance_tickets_ReportedById",
                table: "maintenance_tickets",
                column: "ReportedById");

            migrationBuilder.CreateIndex(
                name: "IX_regulation_documents_DocNumber",
                table: "regulation_documents",
                column: "DocNumber",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "asset_usage_logs");

            migrationBuilder.DropTable(
                name: "audit_items");

            migrationBuilder.DropTable(
                name: "exploitation_contracts");

            migrationBuilder.DropTable(
                name: "feedback_suggestions");

            migrationBuilder.DropTable(
                name: "gate_pass_logs");

            migrationBuilder.DropTable(
                name: "incident_reports");

            migrationBuilder.DropTable(
                name: "maintenance_tickets");

            migrationBuilder.DropTable(
                name: "regulation_documents");

            migrationBuilder.DropTable(
                name: "audit_sessions");
        }
    }
}
