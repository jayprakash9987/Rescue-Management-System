using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DisasterRescueSystem.Migrations
{
    /// <inheritdoc />
    public partial class AddAnalyticsTrackingFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "AllocatedQuantity",
                table: "Resources",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "CompletedAtUtc",
                table: "RescueMissions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StartedAtUtc",
                table: "RescueMissions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "StatusUpdatedAtUtc",
                table: "RescueMissions",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "RegisteredAtUtc",
                table: "Agencies",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_RescueMissions_AssignmentDate",
                table: "RescueMissions",
                column: "AssignmentDate");

            migrationBuilder.CreateIndex(
                name: "IX_RescueMissions_CompletedAtUtc",
                table: "RescueMissions",
                column: "CompletedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_RescueMissions_StartedAtUtc",
                table: "RescueMissions",
                column: "StartedAtUtc");

            migrationBuilder.CreateIndex(
                name: "IX_DisasterAlerts_DateTime",
                table: "DisasterAlerts",
                column: "DateTime");

            migrationBuilder.CreateIndex(
                name: "IX_Agencies_RegisteredAtUtc",
                table: "Agencies",
                column: "RegisteredAtUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_RescueMissions_AssignmentDate",
                table: "RescueMissions");

            migrationBuilder.DropIndex(
                name: "IX_RescueMissions_CompletedAtUtc",
                table: "RescueMissions");

            migrationBuilder.DropIndex(
                name: "IX_RescueMissions_StartedAtUtc",
                table: "RescueMissions");

            migrationBuilder.DropIndex(
                name: "IX_DisasterAlerts_DateTime",
                table: "DisasterAlerts");

            migrationBuilder.DropIndex(
                name: "IX_Agencies_RegisteredAtUtc",
                table: "Agencies");

            migrationBuilder.DropColumn(
                name: "AllocatedQuantity",
                table: "Resources");

            migrationBuilder.DropColumn(
                name: "CompletedAtUtc",
                table: "RescueMissions");

            migrationBuilder.DropColumn(
                name: "StartedAtUtc",
                table: "RescueMissions");

            migrationBuilder.DropColumn(
                name: "StatusUpdatedAtUtc",
                table: "RescueMissions");

            migrationBuilder.DropColumn(
                name: "RegisteredAtUtc",
                table: "Agencies");
        }
    }
}
