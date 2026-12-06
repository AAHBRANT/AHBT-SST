using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

public class PedidoGNesisItemConfiguracao : IEntityTypeConfiguration<PedidoGNesisItem>
{
    public void Configure(EntityTypeBuilder<PedidoGNesisItem> b)
    {
        b.ToTable("PedidosGNesisItens"); b.HasKey(x => x.Id);
        b.Property(x => x.PedidoCodigo).IsRequired().HasMaxLength(100).UseCollation("Latin1_General_100_BIN2");
        b.Property(x => x.ItemExternoId).IsRequired().HasMaxLength(50).UseCollation("Latin1_General_100_BIN2");
        b.HasIndex(x => new { x.PedidoCodigo, x.ItemExternoId }).IsUnique();
        b.Property(x => x.ObraCodigo).IsRequired().HasMaxLength(100);
        b.Property(x => x.ProdutoCodigo).IsRequired().HasMaxLength(100);
        b.Property(x => x.Unidade).IsRequired().HasMaxLength(10);
        b.Property(x => x.Descricao).IsRequired().HasMaxLength(500);
        b.Property(x => x.StatusPedido).IsRequired().HasMaxLength(40);
        b.Property(x => x.FornecedorNome).HasMaxLength(200);
        b.Property(x => x.QuantidadePedida).HasPrecision(18, 6);
        b.Property(x => x.QuantidadeRecebida).HasPrecision(18, 6);
        b.Property(x => x.QuantidadePendente).HasPrecision(18, 6);
        b.HasIndex(x => new { x.ObraId, x.EmAberto });
        b.HasOne<Obra>().WithMany().HasForeignKey(x => x.ObraId).OnDelete(DeleteBehavior.Restrict);
    }
}
