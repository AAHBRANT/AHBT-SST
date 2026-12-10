using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

// Filtros de query (escopo por obra) ficam no SstDbContext.
public class ContatoObraConfiguracao : IEntityTypeConfiguration<ContatoObra>
{
    public void Configure(EntityTypeBuilder<ContatoObra> builder)
    {
        builder.ToTable("ContatosObra");
        builder.Property(c => c.Nome).IsRequired().HasMaxLength(150);
        builder.Property(c => c.Cargo).HasMaxLength(100);
        builder.Property(c => c.WhatsApp).HasMaxLength(20);
        builder.Property(c => c.Email).HasMaxLength(200);
        builder.Property(c => c.SubstitutoNome).HasMaxLength(150);
        builder.Property(c => c.SubstitutoWhatsApp).HasMaxLength(20);
        builder.Property(c => c.SubstitutoEmail).HasMaxLength(200);
        builder.Property(c => c.ConsentimentoWhatsAppRegistradoPor).HasMaxLength(200);
        builder.HasOne(c => c.Obra).WithMany().HasForeignKey(c => c.ObraId).OnDelete(DeleteBehavior.Restrict);
        // Um contato ativo por papel em cada obra.
        builder.HasIndex(c => new { c.ObraId, c.Papel }).IsUnique().HasFilter("[Ativo] = 1");
    }
}

public class EnvioDocumentoConfiguracao : IEntityTypeConfiguration<EnvioDocumento>
{
    public void Configure(EntityTypeBuilder<EnvioDocumento> builder)
    {
        builder.ToTable("EnviosDocumento");
        builder.Property(e => e.DestinatarioNome).IsRequired().HasMaxLength(150);
        builder.Property(e => e.Destino).IsRequired().HasMaxLength(200);
        builder.Property(e => e.Erro).HasMaxLength(1000);
        builder.Property(e => e.EnviadoPorNome).IsRequired().HasMaxLength(200);
        builder.HasOne(e => e.Obra).WithMany().HasForeignKey(e => e.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.ContatoObra).WithMany().HasForeignKey(e => e.ContatoObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TipoDocumento, e.DocumentoId });
    }
}

public class RastreioEnvioWhatsAppConfiguracao : IEntityTypeConfiguration<RastreioEnvioWhatsApp>
{
    public void Configure(EntityTypeBuilder<RastreioEnvioWhatsApp> builder)
    {
        builder.ToTable("RastreiosEnvioWhatsApp");
        builder.Property(r => r.EntidadeTipo).IsRequired().HasMaxLength(60);
        builder.Property(r => r.Documento).IsRequired().HasMaxLength(200);
        builder.Property(r => r.CaminhoBotao).IsRequired().HasMaxLength(200);
        builder.Property(r => r.DestinatarioNome).IsRequired().HasMaxLength(150);
        builder.Property(r => r.DestinatarioPapel).HasMaxLength(60);
        builder.Property(r => r.DestinatarioEmail).HasMaxLength(200);
        builder.Property(r => r.TelefoneFinal).IsRequired().HasMaxLength(4);
        builder.Property(r => r.MensagemId).HasMaxLength(128);
        builder.Property(r => r.Token).IsRequired().HasMaxLength(32);
        builder.Property(r => r.Erro).HasMaxLength(300);
        builder.HasIndex(r => new { r.EntidadeTipo, r.EntidadeId });
        builder.HasIndex(r => r.MensagemId).IsUnique().HasFilter("[MensagemId] IS NOT NULL");
        builder.HasIndex(r => r.Token).IsUnique();
    }
}
