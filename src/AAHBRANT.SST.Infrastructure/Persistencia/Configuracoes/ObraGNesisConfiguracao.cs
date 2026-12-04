using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

public class ObraGNesisConfiguracao : IEntityTypeConfiguration<ObraGNesis>
{
    public void Configure(EntityTypeBuilder<ObraGNesis> b)
    {
        b.ToTable("ObrasGNesis"); b.HasKey(x => x.Id);
        b.Property(x => x.CodigoExterno).HasMaxLength(100).UseCollation("Latin1_General_100_BIN2");
        b.HasIndex(x => x.CodigoExterno).IsUnique();
        b.Property(x => x.Nome).IsRequired().HasMaxLength(200);
        b.Property(x => x.NomeCompleto).HasMaxLength(300);
        b.Property(x => x.StatusGNesis).HasMaxLength(30);
        b.Property(x => x.Cep).HasMaxLength(10);
        b.Property(x => x.Endereco).HasMaxLength(300);
        b.Property(x => x.Cidade).HasMaxLength(100);
        b.Property(x => x.Uf).HasMaxLength(2);
        b.Property(x => x.Decisao).HasConversion<int>();
        b.HasIndex(x => x.Decisao);
        b.HasOne<Obra>().WithMany().HasForeignKey(x => x.ObraId).OnDelete(DeleteBehavior.Restrict);
    }
}
