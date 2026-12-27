using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeManagement.Migrations
{
    /// <inheritdoc />
    public partial class AddUserRole : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "role",
                schema: "dbo",
                table: "Users",
                type: "nvarchar(6)",
                maxLength: 6,
                nullable: false,
                defaultValue: "member");

            migrationBuilder.AddCheckConstraint(
                name: "CK_Users_role",
                schema: "dbo",
                table: "Users",
                sql: "[role] IN ('admin', 'member')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_Users_role",
                schema: "dbo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "role",
                schema: "dbo",
                table: "Users");
        }
    }
}
