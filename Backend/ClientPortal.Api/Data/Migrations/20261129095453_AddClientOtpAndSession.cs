using System;
using Microsoft.EntityFrameworkCore.Migrations;
using MySql.EntityFrameworkCore.Metadata;

#nullable disable

namespace ClientPortal.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class AddClientOtpAndSession : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterDatabase()
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ClientOTP",
                columns: table => new
                {
                    OTPID = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("MySQL:ValueGenerationStrategy", MySQLValueGenerationStrategy.IdentityColumn),
                    RequestId = table.Column<string>(type: "char(32)", unicode: false, fixedLength: true, maxLength: 32, nullable: false),
                    ClientID = table.Column<int>(type: "int", nullable: false),
                    EmailHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    OTPHash = table.Column<byte[]>(type: "binary(32)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    IsVerified = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    IsConsumed = table.Column<bool>(type: "tinyint(1)", nullable: false),
                    AttemptCount = table.Column<int>(type: "int", nullable: false),
                    InvalidatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    RequestIp = table.Column<string>(type: "varchar(45)", maxLength: 45, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientOTP", x => x.OTPID);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateTable(
                name: "ClientSession",
                columns: table => new
                {
                    SessionId = table.Column<string>(type: "char(36)", unicode: false, fixedLength: true, maxLength: 36, nullable: false),
                    ClientID = table.Column<int>(type: "int", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "datetime(6)", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "datetime(6)", nullable: true),
                    IpAddress = table.Column<string>(type: "varchar(45)", maxLength: 45, nullable: true),
                    UserAgent = table.Column<string>(type: "varchar(255)", maxLength: 255, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClientSession", x => x.SessionId);
                })
                .Annotation("MySQL:Charset", "utf8mb4");

            migrationBuilder.CreateIndex(
                name: "IX_ClientOTP_ClientID",
                table: "ClientOTP",
                column: "ClientID");

            migrationBuilder.CreateIndex(
                name: "IX_ClientOTP_EmailHash_CreatedAt",
                table: "ClientOTP",
                columns: new[] { "EmailHash", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ClientOTP_ExpiresAt",
                table: "ClientOTP",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_ClientOTP_RequestId",
                table: "ClientOTP",
                column: "RequestId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ClientSession_ClientID",
                table: "ClientSession",
                column: "ClientID");

            migrationBuilder.CreateIndex(
                name: "IX_ClientSession_ExpiresAt",
                table: "ClientSession",
                column: "ExpiresAt");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClientOTP");

            migrationBuilder.DropTable(
                name: "ClientSession");
        }
    }
}
