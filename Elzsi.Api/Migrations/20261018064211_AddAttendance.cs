using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Elzsi.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddAttendance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Attendance",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<long>(type: "bigint", nullable: false),
                    WorkerId = table.Column<long>(type: "bigint", nullable: false),
                    ProjectId = table.Column<long>(type: "bigint", nullable: false),
                    AttendanceDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    HoursWorked = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    OvertimeHours = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    Remarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Attendance", x => x.Id);
                    table.CheckConstraint("CK_Attendance_Hours", "[HoursWorked] IS NULL OR ([HoursWorked] > 0 AND [HoursWorked] <= 24)");
                    table.CheckConstraint("CK_Attendance_HoursWhenPresent", "[Status] IN (1, 4) OR [HoursWorked] IS NOT NULL");
                    table.CheckConstraint("CK_Attendance_NoHoursWhenAway", "[Status] NOT IN (1, 4) OR [HoursWorked] IS NULL");
                    table.CheckConstraint("CK_Attendance_Overtime", "[OvertimeHours] >= 0 AND [OvertimeHours] <= ISNULL([HoursWorked], 0)");
                    table.CheckConstraint("CK_Attendance_OvertimeOnly", "[Status] = 3 OR [OvertimeHours] = 0");
                    table.CheckConstraint("CK_Attendance_OvertimeStatus", "[Status] <> 3 OR [OvertimeHours] > 0");
                    table.ForeignKey(
                        name: "FK_Attendance_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Attendance_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_Attendance_Workers_WorkerId",
                        column: x => x.WorkerId,
                        principalTable: "Workers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "AttendanceCorrections",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<long>(type: "bigint", nullable: false),
                    AttendanceId = table.Column<long>(type: "bigint", nullable: false),
                    OldStatus = table.Column<byte>(type: "tinyint", nullable: false),
                    NewStatus = table.Column<byte>(type: "tinyint", nullable: false),
                    OldHoursWorked = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    NewHoursWorked = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    OldOvertimeHours = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    NewOvertimeHours = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: false),
                    OldRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    NewRemarks = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    CorrectedBy = table.Column<long>(type: "bigint", nullable: false),
                    CorrectedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AttendanceCorrections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_AttendanceCorrections_Attendance_AttendanceId",
                        column: x => x.AttendanceId,
                        principalTable: "Attendance",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_AttendanceCorrections_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Attendance_OrganizationId_AttendanceDate",
                table: "Attendance",
                columns: new[] { "OrganizationId", "AttendanceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Attendance_ProjectId_AttendanceDate",
                table: "Attendance",
                columns: new[] { "ProjectId", "AttendanceDate" });

            migrationBuilder.CreateIndex(
                name: "IX_Attendance_WorkerId_ProjectId_AttendanceDate",
                table: "Attendance",
                columns: new[] { "WorkerId", "ProjectId", "AttendanceDate" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_AttendanceId",
                table: "AttendanceCorrections",
                column: "AttendanceId");

            migrationBuilder.CreateIndex(
                name: "IX_AttendanceCorrections_OrganizationId",
                table: "AttendanceCorrections",
                column: "OrganizationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AttendanceCorrections");

            migrationBuilder.DropTable(
                name: "Attendance");
        }
    }
}
