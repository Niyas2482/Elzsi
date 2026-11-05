using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Elzsi.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTasks : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "TaskItems",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrganizationId = table.Column<long>(type: "bigint", nullable: false),
                    ProjectId = table.Column<long>(type: "bigint", nullable: false),
                    ParentTaskId = table.Column<long>(type: "bigint", nullable: true),
                    Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    AssigneeUserId = table.Column<long>(type: "bigint", nullable: true),
                    AssigneeWorkerId = table.Column<long>(type: "bigint", nullable: true),
                    Priority = table.Column<byte>(type: "tinyint", nullable: false),
                    StartDate = table.Column<DateOnly>(type: "date", nullable: true),
                    DueDate = table.Column<DateOnly>(type: "date", nullable: false),
                    Status = table.Column<byte>(type: "tinyint", nullable: false),
                    ProgressPercent = table.Column<byte>(type: "tinyint", nullable: false),
                    CompletedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    IsActive = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<long>(type: "bigint", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<long>(type: "bigint", nullable: true),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TaskItems", x => x.Id);
                    table.CheckConstraint("CK_TaskItems_Completed", "[Status] <> 3 OR [ProgressPercent] = 100");
                    table.CheckConstraint("CK_TaskItems_Dates", "[StartDate] IS NULL OR [DueDate] >= [StartDate]");
                    table.CheckConstraint("CK_TaskItems_MainTaskNoWorker", "[ParentTaskId] IS NOT NULL OR [AssigneeWorkerId] IS NULL");
                    table.CheckConstraint("CK_TaskItems_NotOwnParent", "[ParentTaskId] IS NULL OR [ParentTaskId] <> [Id]");
                    table.CheckConstraint("CK_TaskItems_OneAssignee", "[AssigneeUserId] IS NULL OR [AssigneeWorkerId] IS NULL");
                    table.CheckConstraint("CK_TaskItems_Progress", "[ProgressPercent] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_TaskItems_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskItems_Projects_ProjectId",
                        column: x => x.ProjectId,
                        principalTable: "Projects",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskItems_TaskItems_ParentTaskId",
                        column: x => x.ParentTaskId,
                        principalTable: "TaskItems",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskItems_Users_AssigneeUserId",
                        column: x => x.AssigneeUserId,
                        principalTable: "Users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_TaskItems_Workers_AssigneeWorkerId",
                        column: x => x.AssigneeWorkerId,
                        principalTable: "Workers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_TaskItems_AssigneeUserId_DueDate",
                table: "TaskItems",
                columns: new[] { "AssigneeUserId", "DueDate" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskItems_AssigneeWorkerId",
                table: "TaskItems",
                column: "AssigneeWorkerId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskItems_OrganizationId_IsActive",
                table: "TaskItems",
                columns: new[] { "OrganizationId", "IsActive" });

            migrationBuilder.CreateIndex(
                name: "IX_TaskItems_ParentTaskId",
                table: "TaskItems",
                column: "ParentTaskId");

            migrationBuilder.CreateIndex(
                name: "IX_TaskItems_ProjectId_Status",
                table: "TaskItems",
                columns: new[] { "ProjectId", "Status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TaskItems");
        }
    }
}
