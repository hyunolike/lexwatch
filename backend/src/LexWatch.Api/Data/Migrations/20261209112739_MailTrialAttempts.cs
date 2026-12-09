using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LexWatch.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class MailTrialAttempts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MailTrialAttempts",
                columns: table => new
                {
                    AccountHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    RequestHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    At = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MailTrialAttempts", x => new { x.AccountHash, x.RequestHash });
                });

            migrationBuilder.CreateIndex(
                name: "IX_MailTrialAttempts_AccountHash_At",
                table: "MailTrialAttempts",
                columns: new[] { "AccountHash", "At" });

            migrationBuilder.CreateIndex(
                name: "IX_MailTrialAttempts_At",
                table: "MailTrialAttempts",
                column: "At");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MailTrialAttempts");
        }
    }
}
