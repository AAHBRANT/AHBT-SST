using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    /// <inheritdoc />
    public partial class AdicionarFacialTetoEIdempotenciaCameras : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<int>(
                name: "IntervaloEnvioSegundos",
                table: "Cameras",
                type: "int",
                nullable: false,
                defaultValue: 10,
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 3);

            // ALTERA DADO EXISTENTE (decisão do usuário, Fase 0 das câmeras): as câmeras que ainda estão no padrão herdado de 3 s,
            // que a tela nunca expôs, passam para o novo padrão de 10 s (custo da IA). Quem tiver outro valor fica como está.
            migrationBuilder.Sql("UPDATE Cameras SET IntervaloEnvioSegundos = 10 WHERE IntervaloEnvioSegundos = 3");

            // Câmeras já cadastradas ficam com o reconhecimento facial DESLIGADO (decisão do usuário): default 0 só para as linhas
            // existentes; o modelo não tem default, então o INSERT do EF sempre leva o valor (como ModoSombra).
            migrationBuilder.AddColumn<bool>(
                name: "ReconhecimentoFacial",
                table: "Cameras",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "TetoAnalisesDia",
                table: "Cameras",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "TetoDiarioAtingidoEmUtc",
                table: "Cameras",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "QuadrosAnalisadosCamera",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ObraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CameraId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CapturadaEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Estado = table.Column<int>(type: "int", nullable: false),
                    IniciadoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ConcluidoEmUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ResultadoJson = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    CreatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    CreatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    UpdatedAtUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    UpdatedBy = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Origem = table.Column<int>(type: "int", nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    RowVersion = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_QuadrosAnalisadosCamera", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_QuadrosAnalisadosCamera_CameraId_CapturadaEmUtc",
                table: "QuadrosAnalisadosCamera",
                columns: new[] { "CameraId", "CapturadaEmUtc" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_QuadrosAnalisadosCamera_IniciadoEmUtc",
                table: "QuadrosAnalisadosCamera",
                column: "IniciadoEmUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "QuadrosAnalisadosCamera");

            migrationBuilder.DropColumn(
                name: "ReconhecimentoFacial",
                table: "Cameras");

            migrationBuilder.DropColumn(
                name: "TetoAnalisesDia",
                table: "Cameras");

            migrationBuilder.DropColumn(
                name: "TetoDiarioAtingidoEmUtc",
                table: "Cameras");

            // O UPDATE do Up (3 -> 10 s) NÃO é revertido de propósito: depois da migration, uma câmera em 10 s pode ter sido
            // ajustada para 10 pelo usuário, e não há como distingui-la das que vieram de 3. Volta só o default da coluna.
            migrationBuilder.AlterColumn<int>(
                name: "IntervaloEnvioSegundos",
                table: "Cameras",
                type: "int",
                nullable: false,
                defaultValue: 3,
                oldClrType: typeof(int),
                oldType: "int",
                oldDefaultValue: 10);
        }
    }
}
