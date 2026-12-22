using System;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NtuAsset.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Phase3AssetCoreAndLifecycle : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "asset_categories",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    AssetClass = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    IsBuildingOrFacility = table.Column<bool>(type: "boolean", nullable: false),
                    DefaultDepreciationRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    DefaultUsefulLifeMonths = table.Column<int>(type: "integer", nullable: false),
                    SpecSchemaJson = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asset_categories", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "procurement_plans",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    PlanCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    FiscalYear = table.Column<int>(type: "integer", nullable: false),
                    UnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    BudgetSource = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Title = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    TotalEstimatedCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ExceedsQuotaWarning = table.Column<bool>(type: "boolean", nullable: false),
                    QuotaJustification = table.Column<string>(type: "text", nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    LineItemsJson = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    CreatedById = table.Column<Guid>(type: "uuid", nullable: false),
                    ReviewedByHtId = table.Column<Guid>(type: "uuid", nullable: true),
                    BudgetedByFinanceId = table.Column<Guid>(type: "uuid", nullable: true),
                    ApprovedByRectorId = table.Column<Guid>(type: "uuid", nullable: true),
                    ActedAsDelegateForId = table.Column<Guid>(type: "uuid", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_procurement_plans", x => x.Id);
                    table.ForeignKey(
                        name: "FK_procurement_plans_organization_units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "organization_units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_procurement_plans_users_CreatedById",
                        column: x => x.CreatedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "software_licenses",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    Vendor = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    LicenseKeyMasked = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true),
                    TotalSeats = table.Column<int>(type: "integer", nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    OriginalCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ManagingUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_software_licenses", x => x.Id);
                    table.ForeignKey(
                        name: "FK_software_licenses_organization_units_ManagingUnitId",
                        column: x => x.ManagingUnitId,
                        principalTable: "organization_units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "asset_models",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    Manufacturer = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    MaintenanceIntervalDays = table.Column<int>(type: "integer", nullable: true),
                    DefaultSpecsJson = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asset_models", x => x.Id);
                    table.ForeignKey(
                        name: "FK_asset_models_asset_categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "asset_categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "consumable_batches",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    CategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    UnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    IsConsumedOnUse = table.Column<bool>(type: "boolean", nullable: false),
                    QuantityOnHand = table.Column<int>(type: "integer", nullable: false),
                    MeasureUnit = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ExpiryDate = table.Column<DateOnly>(type: "date", nullable: true),
                    UnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consumable_batches", x => x.Id);
                    table.CheckConstraint("CK_consumable_qty_nonnegative", "\"QuantityOnHand\" >= 0");
                    table.ForeignKey(
                        name: "FK_consumable_batches_asset_categories_CategoryId",
                        column: x => x.CategoryId,
                        principalTable: "asset_categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_consumable_batches_organization_units_UnitId",
                        column: x => x.UnitId,
                        principalTable: "organization_units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "quota_standards",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    QuotaCategory = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    AssetCategoryId = table.Column<Guid>(type: "uuid", nullable: false),
                    MaxQuantityPerUnit = table.Column<int>(type: "integer", nullable: false),
                    MaxUnitPrice = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ApprovalStatus = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_quota_standards", x => x.Id);
                    table.ForeignKey(
                        name: "FK_quota_standards_asset_categories_AssetCategoryId",
                        column: x => x.AssetCategoryId,
                        principalTable: "asset_categories",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "consumable_transactions",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    BatchId = table.Column<Guid>(type: "uuid", nullable: false),
                    TxType = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    QuantityDelta = table.Column<int>(type: "integer", nullable: false),
                    ActorId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConfirmedByFinanceId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consumable_transactions", x => x.Id);
                    table.ForeignKey(
                        name: "FK_consumable_transactions_consumable_batches_BatchId",
                        column: x => x.BatchId,
                        principalTable: "consumable_batches",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_consumable_transactions_users_ActorId",
                        column: x => x.ActorId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "assets",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetCode = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    QrCode = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Name = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    ModelId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetClass = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    Status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FundingSource = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    UsagePurpose = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    ManagingUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    HomeLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    CurrentLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignedUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    QuotaStandardId = table.Column<Guid>(type: "uuid", nullable: true),
                    ReplacesAssetId = table.Column<Guid>(type: "uuid", nullable: true),
                    OriginalCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DepreciationRate = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    AccumulatedDepreciation = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    RemainingValue = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    PutInUseDate = table.Column<DateOnly>(type: "date", nullable: true),
                    NextMaintenanceDueDate = table.Column<DateOnly>(type: "date", nullable: true),
                    InsurancePolicyNo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    InsuranceExpiry = table.Column<DateOnly>(type: "date", nullable: true),
                    IsStateSecret = table.Column<bool>(type: "boolean", nullable: false),
                    IsUnderLeaseOrJv = table.Column<bool>(type: "boolean", nullable: false),
                    IsPhysicalInventoryOnly = table.Column<bool>(type: "boolean", nullable: false),
                    IsPendingAccountingValuation = table.Column<bool>(type: "boolean", nullable: false),
                    CustomSpecsJson = table.Column<JsonDocument>(type: "jsonb", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_assets", x => x.Id);
                    table.ForeignKey(
                        name: "FK_assets_asset_models_ModelId",
                        column: x => x.ModelId,
                        principalTable: "asset_models",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assets_assets_ReplacesAssetId",
                        column: x => x.ReplacesAssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assets_locations_CurrentLocationId",
                        column: x => x.CurrentLocationId,
                        principalTable: "locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assets_locations_HomeLocationId",
                        column: x => x.HomeLocationId,
                        principalTable: "locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assets_organization_units_ManagingUnitId",
                        column: x => x.ManagingUnitId,
                        principalTable: "organization_units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_assets_quota_standards_QuotaStandardId",
                        column: x => x.QuotaStandardId,
                        principalTable: "quota_standards",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_assets_users_AssignedUserId",
                        column: x => x.AssignedUserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "asset_documents",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    DocType = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    FileName = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    FileUrl = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    PhysicalArchiveUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    ArchiveLocationNote = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: true),
                    UploadedById = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asset_documents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_asset_documents_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_asset_documents_organization_units_PhysicalArchiveUnitId",
                        column: x => x.PhysicalArchiveUnitId,
                        principalTable: "organization_units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_asset_documents_users_UploadedById",
                        column: x => x.UploadedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "asset_revaluations",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Reason = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    OldOriginalCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NewOriginalCost = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DecisionNo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Note = table.Column<string>(type: "text", nullable: true),
                    ApprovedById = table.Column<Guid>(type: "uuid", nullable: false),
                    RevaluedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_asset_revaluations", x => x.Id);
                    table.ForeignKey(
                        name: "FK_asset_revaluations_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_asset_revaluations_users_ApprovedById",
                        column: x => x.ApprovedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "disposal_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestNo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Method = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    DestroyTechnique = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    RequiresMoetApproval = table.Column<bool>(type: "boolean", nullable: false),
                    ProceedsAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    ExpenseAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    NetSupplementAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    DecisionRefNo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RequestedById = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                    ActedAsDelegateForId = table.Column<Guid>(type: "uuid", nullable: true),
                    SalvagedAssetId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_disposal_requests", x => x.Id);
                    table.ForeignKey(
                        name: "FK_disposal_requests_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_disposal_requests_users_RequestedById",
                        column: x => x.RequestedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "license_assignments",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    LicenseId = table.Column<Guid>(type: "uuid", nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: true),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    AssignedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_license_assignments", x => x.Id);
                    table.ForeignKey(
                        name: "FK_license_assignments_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_license_assignments_software_licenses_LicenseId",
                        column: x => x.LicenseId,
                        principalTable: "software_licenses",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_license_assignments_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "transfer_requests",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    RequestNo = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    AssetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Scope = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    FromUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    ToUnitId = table.Column<Guid>(type: "uuid", nullable: false),
                    FromLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToLocationId = table.Column<Guid>(type: "uuid", nullable: true),
                    ToAssignedUserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Reason = table.Column<string>(type: "text", nullable: false),
                    PaymentAmount = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    RequestedById = table.Column<Guid>(type: "uuid", nullable: false),
                    ApprovedById = table.Column<Guid>(type: "uuid", nullable: true),
                    ActedAsDelegateForId = table.Column<Guid>(type: "uuid", nullable: true),
                    ConfirmedByHtId = table.Column<Guid>(type: "uuid", nullable: true),
                    CompletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transfer_requests", x => x.Id);
                    table.CheckConstraint("CK_transfer_payment_zero", "\"PaymentAmount\" = 0");
                    table.ForeignKey(
                        name: "FK_transfer_requests_assets_AssetId",
                        column: x => x.AssetId,
                        principalTable: "assets",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transfer_requests_locations_FromLocationId",
                        column: x => x.FromLocationId,
                        principalTable: "locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transfer_requests_locations_ToLocationId",
                        column: x => x.ToLocationId,
                        principalTable: "locations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transfer_requests_organization_units_FromUnitId",
                        column: x => x.FromUnitId,
                        principalTable: "organization_units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transfer_requests_organization_units_ToUnitId",
                        column: x => x.ToUnitId,
                        principalTable: "organization_units",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transfer_requests_users_RequestedById",
                        column: x => x.RequestedById,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_asset_categories_Code",
                table: "asset_categories",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_asset_documents_AssetId",
                table: "asset_documents",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_asset_documents_PhysicalArchiveUnitId",
                table: "asset_documents",
                column: "PhysicalArchiveUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_asset_documents_UploadedById",
                table: "asset_documents",
                column: "UploadedById");

            migrationBuilder.CreateIndex(
                name: "IX_asset_models_CategoryId",
                table: "asset_models",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_asset_models_Code",
                table: "asset_models",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_asset_revaluations_ApprovedById",
                table: "asset_revaluations",
                column: "ApprovedById");

            migrationBuilder.CreateIndex(
                name: "IX_asset_revaluations_AssetId",
                table: "asset_revaluations",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_assets_AssetCode",
                table: "assets",
                column: "AssetCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_assets_AssignedUserId",
                table: "assets",
                column: "AssignedUserId");

            migrationBuilder.CreateIndex(
                name: "IX_assets_CurrentLocationId",
                table: "assets",
                column: "CurrentLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_assets_CustomSpecsJson",
                table: "assets",
                column: "CustomSpecsJson")
                .Annotation("Npgsql:IndexMethod", "gin");

            migrationBuilder.CreateIndex(
                name: "IX_assets_HomeLocationId",
                table: "assets",
                column: "HomeLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_assets_IsStateSecret_Status",
                table: "assets",
                columns: new[] { "IsStateSecret", "Status" },
                filter: "\"IsStateSecret\" = false");

            migrationBuilder.CreateIndex(
                name: "IX_assets_ManagingUnitId_Status",
                table: "assets",
                columns: new[] { "ManagingUnitId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_assets_ModelId",
                table: "assets",
                column: "ModelId");

            migrationBuilder.CreateIndex(
                name: "IX_assets_QrCode",
                table: "assets",
                column: "QrCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_assets_QuotaStandardId",
                table: "assets",
                column: "QuotaStandardId");

            migrationBuilder.CreateIndex(
                name: "IX_assets_ReplacesAssetId",
                table: "assets",
                column: "ReplacesAssetId");

            migrationBuilder.CreateIndex(
                name: "IX_consumable_batches_BatchCode",
                table: "consumable_batches",
                column: "BatchCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_consumable_batches_CategoryId",
                table: "consumable_batches",
                column: "CategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_consumable_batches_UnitId",
                table: "consumable_batches",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_consumable_transactions_ActorId",
                table: "consumable_transactions",
                column: "ActorId");

            migrationBuilder.CreateIndex(
                name: "IX_consumable_transactions_BatchId",
                table: "consumable_transactions",
                column: "BatchId");

            migrationBuilder.CreateIndex(
                name: "IX_disposal_requests_AssetId",
                table: "disposal_requests",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_disposal_requests_RequestedById",
                table: "disposal_requests",
                column: "RequestedById");

            migrationBuilder.CreateIndex(
                name: "IX_disposal_requests_RequestNo",
                table: "disposal_requests",
                column: "RequestNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_license_assignments_AssetId",
                table: "license_assignments",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_license_assignments_LicenseId",
                table: "license_assignments",
                column: "LicenseId");

            migrationBuilder.CreateIndex(
                name: "IX_license_assignments_UserId",
                table: "license_assignments",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_procurement_plans_CreatedById",
                table: "procurement_plans",
                column: "CreatedById");

            migrationBuilder.CreateIndex(
                name: "IX_procurement_plans_PlanCode",
                table: "procurement_plans",
                column: "PlanCode",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_procurement_plans_UnitId",
                table: "procurement_plans",
                column: "UnitId");

            migrationBuilder.CreateIndex(
                name: "IX_quota_standards_AssetCategoryId",
                table: "quota_standards",
                column: "AssetCategoryId");

            migrationBuilder.CreateIndex(
                name: "IX_quota_standards_Code",
                table: "quota_standards",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_software_licenses_Code",
                table: "software_licenses",
                column: "Code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_software_licenses_ManagingUnitId",
                table: "software_licenses",
                column: "ManagingUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_requests_AssetId",
                table: "transfer_requests",
                column: "AssetId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_requests_FromLocationId",
                table: "transfer_requests",
                column: "FromLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_requests_FromUnitId",
                table: "transfer_requests",
                column: "FromUnitId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_requests_RequestedById",
                table: "transfer_requests",
                column: "RequestedById");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_requests_RequestNo",
                table: "transfer_requests",
                column: "RequestNo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_transfer_requests_ToLocationId",
                table: "transfer_requests",
                column: "ToLocationId");

            migrationBuilder.CreateIndex(
                name: "IX_transfer_requests_ToUnitId",
                table: "transfer_requests",
                column: "ToUnitId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "asset_documents");

            migrationBuilder.DropTable(
                name: "asset_revaluations");

            migrationBuilder.DropTable(
                name: "consumable_transactions");

            migrationBuilder.DropTable(
                name: "disposal_requests");

            migrationBuilder.DropTable(
                name: "license_assignments");

            migrationBuilder.DropTable(
                name: "procurement_plans");

            migrationBuilder.DropTable(
                name: "transfer_requests");

            migrationBuilder.DropTable(
                name: "consumable_batches");

            migrationBuilder.DropTable(
                name: "software_licenses");

            migrationBuilder.DropTable(
                name: "assets");

            migrationBuilder.DropTable(
                name: "asset_models");

            migrationBuilder.DropTable(
                name: "quota_standards");

            migrationBuilder.DropTable(
                name: "asset_categories");
        }
    }
}
