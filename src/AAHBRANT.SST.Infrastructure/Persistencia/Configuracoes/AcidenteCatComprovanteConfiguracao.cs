using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

public class AcidenteCatComprovanteConfiguracao : IEntityTypeConfiguration<AcidenteCatComprovante>
{
    public void Configure(EntityTypeBuilder<AcidenteCatComprovante> builder)
    {
        builder.Property(c => c.ContentType).HasMaxLength(100);
        builder.Property(c => c.NomeArquivo).HasMaxLength(200);
        builder.HasOne(c => c.Acidente).WithMany().HasForeignKey(c => c.AcidenteId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.AcidenteId);
    }
}
