using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace WorkTime.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUserLastFailedLoginAt : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "fk_audit_user",
                table: "audit_logs");

            migrationBuilder.AddColumn<DateTime>(
                name: "last_failed_at",
                table: "users",
                type: "datetime",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "last_failed_at",
                table: "users");

            migrationBuilder.AddForeignKey(
                name: "fk_audit_user",
                table: "audit_logs",
                column: "user_id",
                principalTable: "users",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }
    }
}
