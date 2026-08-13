using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Estoque.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MovimentosEstoque",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    ChaveIdempotencia = table.Column<string>(type: "TEXT", maxLength: 120, nullable: false),
                    Origem = table.Column<string>(type: "TEXT", maxLength: 60, nullable: false),
                    ReferenciaExterna = table.Column<string>(type: "TEXT", maxLength: 120, nullable: true),
                    Tipo = table.Column<string>(type: "TEXT", maxLength: 20, nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimentosEstoque", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "Produtos",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    Codigo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    Descricao = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Saldo = table.Column<int>(type: "INTEGER", nullable: false),
                    Versao = table.Column<int>(type: "INTEGER", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "TEXT", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Produtos", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MovimentoEstoqueItens",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "TEXT", nullable: false),
                    MovimentoEstoqueId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProdutoId = table.Column<Guid>(type: "TEXT", nullable: false),
                    ProdutoCodigo = table.Column<string>(type: "TEXT", maxLength: 30, nullable: false),
                    ProdutoDescricao = table.Column<string>(type: "TEXT", maxLength: 160, nullable: false),
                    Quantidade = table.Column<int>(type: "INTEGER", nullable: false),
                    SaldoAnterior = table.Column<int>(type: "INTEGER", nullable: false),
                    SaldoAtual = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovimentoEstoqueItens", x => x.Id);
                    table.ForeignKey(
                        name: "FK_MovimentoEstoqueItens_MovimentosEstoque_MovimentoEstoqueId",
                        column: x => x.MovimentoEstoqueId,
                        principalTable: "MovimentosEstoque",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoEstoqueItens_MovimentoEstoqueId",
                table: "MovimentoEstoqueItens",
                column: "MovimentoEstoqueId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentoEstoqueItens_ProdutoId",
                table: "MovimentoEstoqueItens",
                column: "ProdutoId");

            migrationBuilder.CreateIndex(
                name: "IX_MovimentosEstoque_ChaveIdempotencia",
                table: "MovimentosEstoque",
                column: "ChaveIdempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Produtos_Codigo",
                table: "Produtos",
                column: "Codigo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_Produtos_Descricao",
                table: "Produtos",
                column: "Descricao");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovimentoEstoqueItens");

            migrationBuilder.DropTable(
                name: "Produtos");

            migrationBuilder.DropTable(
                name: "MovimentosEstoque");
        }
    }
}
