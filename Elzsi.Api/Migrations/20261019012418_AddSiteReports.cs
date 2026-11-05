using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Elzsi.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSiteReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "SiteReports",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<long>(type: "bigint", nullable: false),
                    ProjectId = table.Column<long>(type: "bigint", nullable: false),
                    ReportDate = table.Column<DateOnly>(type: "date", nullable: false),
                    WeatherCondition = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: true),
                    WorkCompleted = table.Column<string>(type: "nvarchar(4000)", maxLength: 4000, nullable: false),
                    WorkforceCount = table.Column<int>(type: "int", nullable: false),
                    Delays = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    SafetyIssues = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    NextDayPlan = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    SubmittedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewedBy = table.Column<long>(type: "bigint", nullable: true),
                    ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ReviewNote = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteReports", x => x.Id);
                    table.CheckConstraint("CK_SiteReports_ReturnNote", "[Status] <> 3 OR [ReviewNote] IS NOT NULL");
                    table.CheckConstraint("CK_SiteReports_Reviewed", "[Status] NOT IN (2, 3) OR ([ReviewedBy] IS NOT NULL AND [ReviewedAt] IS NOT NULL)");
                    table.CheckConstraint("CK_SiteReports_Submitted", "[Status] = 0 OR [SubmittedAt] IS NOT NULL");
                    table.CheckConstraint("CK_SiteReports_Workforce", "[WorkforceCount] >= 0");
                    table.ForeignKey(
                        name: "FK_SiteReports_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SiteReports_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "SiteReportEvents",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<long>(type: "bigint", nullable: false),
                    SiteReportId = table.Column<long>(type: "bigint", nullable: false),
                    Action = table.Column<byte>(type: "tinyint", nullable: false),
                    ActorId = table.Column<long>(type: "bigint", nullable: false),
                    ActionAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Note = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_SiteReportEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_SiteReportEvents_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_SiteReportEvents_SiteReports_SiteReportId",
                        column: x => x.SiteReportId,
                        principalTable: "SiteReports",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_SiteReportEvents_OrganizationId",
                table: "SiteReportEvents",
                column: "OrganizationId");

            migrationBuilder.CreateIndex(
                name: "IX_SiteReportEvents_SiteReportId",
                table: "SiteReportEvents",
                column: "SiteReportId");

            migrationBuilder.CreateIndex(
                name: "IX_SiteReports_OrganizationId_Status",
                table: "SiteReports",
                columns: new[] { "OrganizationId", "Status" });

            migrationBuilder.CreateIndex(
                name: "IX_SiteReports_ProjectId_ReportDate",
                table: "SiteReports",
                columns: new[] { "ProjectId", "ReportDate" });

            migrationBuilder.CreateIndex(
                name: "IX_SiteReports_ProjectId_ReportDate_CreatedBy",
                table: "SiteReports",
                columns: new[] { "ProjectId", "ReportDate", "CreatedBy" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "SiteReportEvents");

            migrationBuilder.DropTable(
                name: "SiteReports");
        }
    }
}
