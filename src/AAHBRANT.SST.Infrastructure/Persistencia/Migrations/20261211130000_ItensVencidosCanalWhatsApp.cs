using AAHBRANT.SST.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AAHBRANT.SST.Infrastructure.Persistencia.Migrations
{
    // Itens vencidos das obras (11/12/2026): o envio ganhou o canal WhatsApp e ele já vem marcado. Só muda dado:
    // soma o bit do WhatsApp (1) aos canais já gravados. Só sai depois que a Meta aprovar o modelo itens_a_regularizar.
    [DbContext(typeof(SstDbContext))]
    [Migration("20261211130000_ItensVencidosCanalWhatsApp")]
    public partial class ItensVencidosCanalWhatsApp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE ConfiguracoesEnvioAgendado SET Canais = Canais | 1 WHERE Tipo = 4 AND Canais IS NOT NULL;");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("UPDATE ConfiguracoesEnvioAgendado SET Canais = Canais & ~1 WHERE Tipo = 4 AND Canais IS NOT NULL;");
        }
    }
}
