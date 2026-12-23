using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

// Filtros de query (escopo por obra) ficam no SstDbContext.
public class DocumentoExigenciaClienteConfiguracao : IEntityTypeConfiguration<DocumentoExigenciaCliente>
{
    public void Configure(EntityTypeBuilder<DocumentoExigenciaCliente> b)
    {
        b.ToTable("DocumentosExigenciaCliente");
        b.Property(x => x.Titulo).HasMaxLength(200).IsRequired();
        b.Property(x => x.Numero).HasMaxLength(60);
        b.Property(x => x.ResponsavelTecnico).HasMaxLength(200);
        b.Property(x => x.DataEmissao).HasColumnType("date");
        b.Property(x => x.DataValidade).HasColumnType("date");
        b.Property(x => x.DataEnvio).HasColumnType("date");
        b.Property(x => x.MotivoReprovacao).HasMaxLength(500);
        b.Property(x => x.Observacoes).HasMaxLength(1000);
        b.Property(x => x.ArquivoNome).HasMaxLength(255);
        b.Property(x => x.ArquivoContentType).HasMaxLength(150);
        b.HasOne(x => x.Obra).WithMany().HasForeignKey(x => x.ObraId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class CompetenciaExigenciaClienteConfiguracao : IEntityTypeConfiguration<CompetenciaExigenciaCliente>
{
    public void Configure(EntityTypeBuilder<CompetenciaExigenciaCliente> b)
    {
        b.ToTable("CompetenciasExigenciaCliente");
        b.Property(x => x.DataEnvio).HasColumnType("date");
        b.Property(x => x.MotivoReprovacao).HasMaxLength(500);
        b.Property(x => x.Observacoes).HasMaxLength(1000);
        b.HasOne(x => x.Obra).WithMany().HasForeignKey(x => x.ObraId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ObraId, x.Ano, x.Mes }).IsUnique().HasFilter("[Ativo] = 1");
    }
}

public class DesvioExigenciaClienteConfiguracao : IEntityTypeConfiguration<DesvioExigenciaCliente>
{
    public void Configure(EntityTypeBuilder<DesvioExigenciaCliente> b)
    {
        b.ToTable("DesviosExigenciaCliente");
        b.Property(x => x.Codigo).HasMaxLength(10).IsRequired();
        b.Property(x => x.DataConstatacao).HasColumnType("date");
        b.Property(x => x.DataNotificacao).HasColumnType("date");
        b.Property(x => x.DataDefesa).HasColumnType("date");
        b.Property(x => x.DataComunicacao).HasColumnType("date");
        b.Property(x => x.Local).HasMaxLength(200);
        b.Property(x => x.Descricao).HasMaxLength(2000).IsRequired();
        b.Property(x => x.MedidaImediata).HasMaxLength(1000);
        b.Property(x => x.Defesa).HasMaxLength(4000);
        b.Property(x => x.ComunicadoA).HasMaxLength(200);
        b.Property(x => x.EvidenciaNome).HasMaxLength(255);
        b.Property(x => x.EvidenciaContentType).HasMaxLength(150);
        b.HasOne(x => x.Obra).WithMany().HasForeignKey(x => x.ObraId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.ObraId, x.Codigo, x.DataConstatacao });
    }
}
