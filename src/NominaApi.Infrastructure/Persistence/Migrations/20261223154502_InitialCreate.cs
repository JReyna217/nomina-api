using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace NominaApi.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "users",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    Email = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    PasswordHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    FullName = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    MfaEnabled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    EncryptedMfaSecret = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    RecoveryCodesHash = table.Column<string>(type: "character varying(1024)", maxLength: 1024, nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    UpdatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_users", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "cfdi_nominas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    Uuid = table.Column<string>(type: "character varying(36)", maxLength: 36, nullable: false),
                    Version = table.Column<int>(type: "integer", nullable: false),
                    TipoNomina = table.Column<int>(type: "integer", nullable: false),
                    Serie = table.Column<string>(type: "character varying(25)", maxLength: 25, nullable: true),
                    Folio = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    FechaEmision = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechaTimbrado = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    FechaPago = table.Column<DateOnly>(type: "date", nullable: false),
                    FechaInicialPago = table.Column<DateOnly>(type: "date", nullable: false),
                    FechaFinalPago = table.Column<DateOnly>(type: "date", nullable: false),
                    NumDiasPagados = table.Column<decimal>(type: "numeric(10,3)", precision: 10, scale: 3, nullable: false),
                    EmisorRfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    EmisorNombre = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    ReceptorRfc = table.Column<string>(type: "character varying(13)", maxLength: 13, nullable: false),
                    ReceptorNombre = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    EncryptedReceptorCurp = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    EncryptedReceptorNss = table.Column<string>(type: "character varying(512)", maxLength: 512, nullable: true),
                    TotalPercepciones = table.Column<decimal>(type: "numeric(18,4)", nullable: false, defaultValue: 0m),
                    TotalDeducciones = table.Column<decimal>(type: "numeric(18,4)", nullable: false, defaultValue: 0m),
                    TotalOtrosPagos = table.Column<decimal>(type: "numeric(18,4)", nullable: false, defaultValue: 0m),
                    NetoPagado = table.Column<decimal>(type: "numeric(18,4)", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cfdi_nominas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_cfdi_nominas_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "refresh_tokens",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    UserId = table.Column<int>(type: "integer", nullable: false),
                    TokenHash = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    ExpiresAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    RevokedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    CreatedAt = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_refresh_tokens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_refresh_tokens_users_UserId",
                        column: x => x.UserId,
                        principalTable: "users",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "cfdi_nomina_partidas",
                columns: table => new
                {
                    Id = table.Column<int>(type: "integer", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    CfdiNominaId = table.Column<int>(type: "integer", nullable: false),
                    TipoMovimiento = table.Column<int>(type: "integer", nullable: false),
                    ClaveSat = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    ClaveInterna = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    Concepto = table.Column<string>(type: "character varying(250)", maxLength: 250, nullable: false),
                    ImporteGravado = table.Column<decimal>(type: "numeric(18,4)", nullable: false, defaultValue: 0m),
                    ImporteExento = table.Column<decimal>(type: "numeric(18,4)", nullable: false, defaultValue: 0m)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cfdi_nomina_partidas", x => x.Id);
                    table.ForeignKey(
                        name: "FK_cfdi_nomina_partidas_cfdi_nominas_CfdiNominaId",
                        column: x => x.CfdiNominaId,
                        principalTable: "cfdi_nominas",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cfdi_nomina_partidas_CfdiNominaId",
                table: "cfdi_nomina_partidas",
                column: "CfdiNominaId");

            migrationBuilder.CreateIndex(
                name: "IX_cfdi_nominas_EmisorRfc",
                table: "cfdi_nominas",
                column: "EmisorRfc");

            migrationBuilder.CreateIndex(
                name: "IX_cfdi_nominas_UserId_Uuid",
                table: "cfdi_nominas",
                columns: new[] { "UserId", "Uuid" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_TokenHash",
                table: "refresh_tokens",
                column: "TokenHash");

            migrationBuilder.CreateIndex(
                name: "IX_refresh_tokens_UserId",
                table: "refresh_tokens",
                column: "UserId");

            migrationBuilder.CreateIndex(
                name: "IX_users_Email",
                table: "users",
                column: "Email",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cfdi_nomina_partidas");

            migrationBuilder.DropTable(
                name: "refresh_tokens");

            migrationBuilder.DropTable(
                name: "cfdi_nominas");

            migrationBuilder.DropTable(
                name: "users");
        }
    }
}
