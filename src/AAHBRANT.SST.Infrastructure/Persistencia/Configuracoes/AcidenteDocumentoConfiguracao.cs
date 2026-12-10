using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

public class AcidenteDocumentoConfiguracao : IEntityTypeConfiguration<AcidenteDocumento>
{
    public void Configure(EntityTypeBuilder<AcidenteDocumento> builder)
    {
        builder.ToTable("AcidentesDocumentos");
        builder.Property(d => d.NomeArquivo).HasMaxLength(255);
        builder.Property(d => d.ContentType).HasMaxLength(150);
        builder.Property(d => d.HashSha256).HasMaxLength(64);
        builder.Property(d => d.Descricao).HasMaxLength(500);
        builder.Property(d => d.MotivoAposAssinatura).HasMaxLength(500);
        builder.HasOne(d => d.Acidente).WithMany().HasForeignKey(d => d.AcidenteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(d => d.AcidenteId);
    }
}
