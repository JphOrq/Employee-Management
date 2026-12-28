using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EmployeeManagement.Migrations
{
    /// <inheritdoc />
    public partial class UsePhilippineTimeForOtp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE [dbo].[Users]
                SET [ip_created] = DATEADD(hour, 8, [ip_created]),
                    [otp_expires] = DATEADD(hour, 8, [otp_expires])
                WHERE [ip_created] IS NOT NULL OR [otp_expires] IS NOT NULL;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE [dbo].[Users]
                SET [ip_created] = DATEADD(hour, -8, [ip_created]),
                    [otp_expires] = DATEADD(hour, -8, [otp_expires])
                WHERE [ip_created] IS NOT NULL OR [otp_expires] IS NOT NULL;
                """);
        }
    }
}
