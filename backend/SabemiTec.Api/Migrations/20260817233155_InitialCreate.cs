using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SabemiTec.Api.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "LogEventosBrutos",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    IdTransacao = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    IdContrato = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Valor = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    DataPagamento = table.Column<DateTime>(type: "datetime2", nullable: false),
                    StatusBanco = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    PayloadJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    RecebidoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ProcessadoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    StatusProcessamento = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    MensagemErro = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_LogEventosBrutos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "StatusContrato",
                columns: table => new
                {
                    IdContrato = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    UltimoStatusBanco = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    UltimoValor = table.Column<decimal>(type: "decimal(18,2)", nullable: false),
                    UltimaDataPagamento = table.Column<DateTime>(type: "datetime2", nullable: false),
                    UltimaTransacaoId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_StatusContrato", x => x.IdContrato);
                });

            migrationBuilder.CreateIndex(
                name: "IX_LogEventosBrutos_IdContrato",
                table: "LogEventosBrutos",
                column: "IdContrato");

            migrationBuilder.CreateIndex(
                name: "UQ_LogEventosBrutos_IdTransacao",
                table: "LogEventosBrutos",
                column: "IdTransacao",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "LogEventosBrutos");

            migrationBuilder.DropTable(
                name: "StatusContrato");
        }
    }
}
