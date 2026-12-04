using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ResQ.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class LiveDispatchAndSla : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "BaseLatitude",
                table: "ResponseTeams",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "BaseLongitude",
                table: "ResponseTeams",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CurrentLatitude",
                table: "ResponseTeams",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "CurrentLongitude",
                table: "ResponseTeams",
                type: "decimal(9,6)",
                precision: 9,
                scale: 6,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "LocationUpdatedAt",
                table: "ResponseTeams",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ResponseMinutes",
                table: "Priorities",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTime>(
                name: "RespondedAt",
                table: "Incidents",
                type: "datetime2",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Priorities",
                keyColumn: "PriorityId",
                keyValue: 1,
                column: "ResponseMinutes",
                value: 4320);

            migrationBuilder.UpdateData(
                table: "Priorities",
                keyColumn: "PriorityId",
                keyValue: 2,
                column: "ResponseMinutes",
                value: 1440);

            migrationBuilder.UpdateData(
                table: "Priorities",
                keyColumn: "PriorityId",
                keyValue: 3,
                column: "ResponseMinutes",
                value: 60);

            migrationBuilder.UpdateData(
                table: "Priorities",
                keyColumn: "PriorityId",
                keyValue: 4,
                column: "ResponseMinutes",
                value: 15);

            migrationBuilder.AddCheckConstraint(
                name: "CK_Priority_ResponseMinutes",
                table: "Priorities",
                sql: "[ResponseMinutes] > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Priority_ResponseMinutes",
                table: "Priorities");

            migrationBuilder.DropColumn(
                name: "BaseLatitude",
                table: "ResponseTeams");

            migrationBuilder.DropColumn(
                name: "BaseLongitude",
                table: "ResponseTeams");

            migrationBuilder.DropColumn(
                name: "CurrentLatitude",
                table: "ResponseTeams");

            migrationBuilder.DropColumn(
                name: "CurrentLongitude",
                table: "ResponseTeams");

            migrationBuilder.DropColumn(
                name: "LocationUpdatedAt",
                table: "ResponseTeams");

            migrationBuilder.DropColumn(
                name: "ResponseMinutes",
                table: "Priorities");

            migrationBuilder.DropColumn(
                name: "RespondedAt",
                table: "Incidents");
        }
    }
}
