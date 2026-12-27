using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddUserOtpAndIpFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<byte>(
                name: "2FA",
                schema: "dbo",
                table: "Users",
                type: "tinyint",
                nullable: false,
                defaultValue: (byte)1);

            migrationBuilder.AddColumn<string>(
                name: "generated_otp",
                schema: "dbo",
                table: "Users",
                type: "varchar(64)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ip_address",
                schema: "dbo",
                table: "Users",
                type: "varchar(255)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "ip_created",
                schema: "dbo",
                table: "Users",
                type: "datetime",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "otp_expires",
                schema: "dbo",
                table: "Users",
                type: "datetime",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "2FA",
                schema: "dbo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "generated_otp",
                schema: "dbo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ip_address",
                schema: "dbo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "ip_created",
                schema: "dbo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "otp_expires",
                schema: "dbo",
                table: "Users");
        }
    }
}
