using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HelixCrm.Api.Migrations
{
    /// <inheritdoc />
    public partial class ChithiiIntegration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "HostConnections",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    HostPlatform = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    HostCustomerId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    HostProjectId = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    ExternalWorkspaceReference = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    Status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    ApiContractVersion = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    PausedByHost = table.Column<bool>(type: "boolean", nullable: false),
                    LastError = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    ProvisionedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastConnectedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HostConnections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HostConnections_Organizations_OrganizationId",
                        column: x => x.OrganizationId,
                        principalTable: "Organizations",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HostRequestReplays",
                columns: table => new
                {
                    SignatureHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    SeenAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HostRequestReplays", x => x.SignatureHash);
                });

            migrationBuilder.CreateTable(
                name: "HostIdentityLinks",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Subject = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    LastSignInAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HostIdentityLinks", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HostIdentityLinks_HostConnections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "HostConnections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "HostLaunchCodes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    CodeHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Kind = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    Subject = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    DisplayName = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    ReturnPath = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_HostLaunchCodes", x => x.Id);
                    table.ForeignKey(
                        name: "FK_HostLaunchCodes_HostConnections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "HostConnections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "IntegrationApiKeys",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OrganizationId = table.Column<Guid>(type: "uuid", nullable: false),
                    ConnectionId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    KeyHash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    KeyPrefix = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Scopes = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    IsRevoked = table.Column<bool>(type: "boolean", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    LastUsedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_IntegrationApiKeys", x => x.Id);
                    table.ForeignKey(
                        name: "FK_IntegrationApiKeys_HostConnections_ConnectionId",
                        column: x => x.ConnectionId,
                        principalTable: "HostConnections",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_HostConnections_HostPlatform_HostCustomerId_HostProjectId",
                table: "HostConnections",
                columns: new[] { "HostPlatform", "HostCustomerId", "HostProjectId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HostConnections_OrganizationId",
                table: "HostConnections",
                column: "OrganizationId",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HostIdentityLinks_ConnectionId_Subject",
                table: "HostIdentityLinks",
                columns: new[] { "ConnectionId", "Subject" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HostIdentityLinks_ConnectionId_UserId",
                table: "HostIdentityLinks",
                columns: new[] { "ConnectionId", "UserId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HostLaunchCodes_CodeHash",
                table: "HostLaunchCodes",
                column: "CodeHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_HostLaunchCodes_ConnectionId",
                table: "HostLaunchCodes",
                column: "ConnectionId");

            migrationBuilder.CreateIndex(
                name: "IX_HostLaunchCodes_ExpiresAt",
                table: "HostLaunchCodes",
                column: "ExpiresAt");

            migrationBuilder.CreateIndex(
                name: "IX_HostRequestReplays_SeenAt",
                table: "HostRequestReplays",
                column: "SeenAt");

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationApiKeys_ConnectionId",
                table: "IntegrationApiKeys",
                column: "ConnectionId");

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationApiKeys_KeyHash",
                table: "IntegrationApiKeys",
                column: "KeyHash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_IntegrationApiKeys_OrganizationId",
                table: "IntegrationApiKeys",
                column: "OrganizationId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "HostIdentityLinks");

            migrationBuilder.DropTable(
                name: "HostLaunchCodes");

            migrationBuilder.DropTable(
                name: "HostRequestReplays");

            migrationBuilder.DropTable(
                name: "IntegrationApiKeys");

            migrationBuilder.DropTable(
                name: "HostConnections");
        }
    }
}
