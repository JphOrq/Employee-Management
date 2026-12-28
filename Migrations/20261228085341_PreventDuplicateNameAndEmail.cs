using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeManagement.Migrations
{
    /// <inheritdoc />
    public partial class PreventDuplicateNameAndEmail : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "registration_name_hash",
                schema: "dbo",
                table: "Users",
                type: "varchar(64)",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Users_RegistrationName_Email",
                schema: "dbo",
                table: "Users",
                columns: new[] { "registration_name_hash", "NormalizedEmail" },
                unique: true,
                filter: "[registration_name_hash] IS NOT NULL AND [NormalizedEmail] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "UX_Users_RegistrationName_Email",
                schema: "dbo",
                table: "Users");

            migrationBuilder.DropColumn(
                name: "registration_name_hash",
                schema: "dbo",
                table: "Users");
        }
    }
}
