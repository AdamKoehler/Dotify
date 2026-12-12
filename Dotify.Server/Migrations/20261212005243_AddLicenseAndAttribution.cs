using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Dotify.API.Migrations
{
    /// <inheritdoc />
    public partial class AddLicenseAndAttribution : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Attribution",
                table: "Tracks",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "License",
                table: "Tracks",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LicenseUrl",
                table: "Tracks",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "Tracks",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Attribution",
                table: "Albums",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "License",
                table: "Albums",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "LicenseUrl",
                table: "Albums",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "SourceUrl",
                table: "Albums",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Attribution",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "License",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "LicenseUrl",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "Tracks");

            migrationBuilder.DropColumn(
                name: "Attribution",
                table: "Albums");

            migrationBuilder.DropColumn(
                name: "License",
                table: "Albums");

            migrationBuilder.DropColumn(
                name: "LicenseUrl",
                table: "Albums");

            migrationBuilder.DropColumn(
                name: "SourceUrl",
                table: "Albums");
        }
    }
}
