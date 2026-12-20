using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

// Filtro de query (escopo por obra) fica no SstDbContext.
public class ParalisacaoObraConfiguracao : IEntityTypeConfiguration<ParalisacaoObra>
{
    public void Configure(EntityTypeBuilder<ParalisacaoObra> builder)
    {
        builder.ToTable("ParalisacoesObra");
        builder.Property(p => p.DataInicio).HasColumnType("date");
        builder.Property(p => p.DataRetornoPrevista).HasColumnType("date");
        builder.Property(p => p.DataRetorno).HasColumnType("date");
        builder.Property(p => p.Observacao).HasMaxLength(500);
        builder.Property(p => p.RegistradaPorNome).HasMaxLength(200);
        builder.Property(p => p.RetomadaPorNome).HasMaxLength(200);
        builder.HasOne<Obra>().WithMany().HasForeignKey(p => p.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.ObraId, p.DataInicio });
        // No máximo um período aberto (em curso ou agendado) por obra.
        builder.HasIndex(p => p.ObraId).IsUnique()
            .HasFilter("[DataRetorno] IS NULL AND [Ativo] = 1")
            .HasDatabaseName("IX_ParalisacoesObra_ObraId_Aberta");
    }
}
