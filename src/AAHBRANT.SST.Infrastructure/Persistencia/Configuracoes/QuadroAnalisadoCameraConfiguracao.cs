using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

public class QuadroAnalisadoCameraConfiguracao : IEntityTypeConfiguration<QuadroAnalisadoCamera>
{
    public void Configure(EntityTypeBuilder<QuadroAnalisadoCamera> builder)
    {
        builder.ToTable("QuadrosAnalisadosCamera");
        builder.Property(q => q.ResultadoJson).HasMaxLength(2000);
        // Além do RowVersion: quem retoma uma análise presa troca IniciadoEmUtc, e a gravação de quem perdeu a linha (resultado ou
        // exclusão) conflita. Vale também onde o banco não gera rowversion (SQLite dos testes).
        builder.Property(q => q.IniciadoEmUtc).IsConcurrencyToken();
        // Sem FK para Obra/Camera: registro transitório (48 h), consultado pela rota anônima do agente sem JOIN.
        // Um quadro por (câmera, captura): é este índice que barra a segunda análise do mesmo quadro em qualquer réplica.
        builder.HasIndex(q => new { q.CameraId, q.CapturadaEmUtc }).IsUnique()
            .HasDatabaseName("IX_QuadrosAnalisadosCamera_CameraId_CapturadaEmUtc");
        builder.HasIndex(q => q.IniciadoEmUtc);
    }
}
