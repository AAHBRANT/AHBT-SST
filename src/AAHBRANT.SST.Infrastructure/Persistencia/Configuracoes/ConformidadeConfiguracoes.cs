using AAHBRANT.SST.Domain.Entidades;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Configuracoes;

public class AsoConfiguracao : IEntityTypeConfiguration<Aso>
{
    public void Configure(EntityTypeBuilder<Aso> builder)
    {
        builder.HasOne(a => a.Trabalhador).WithMany(t => t.Asos)
            .HasForeignKey(a => a.TrabalhadorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.TrabalhadorId, a.DataValidade });
        builder.Property(a => a.GrhAsoId).HasMaxLength(100);
        builder.HasIndex(a => a.GrhAsoId).IsUnique().HasFilter("[GrhAsoId] IS NOT NULL");
        builder.HasQueryFilter(a => a.Ativo);

        // Mesmo bug já corrigido para Acidentes (ver migration CorrigirRowVersionAcidentes): sem
        // IsRowVersion() o EF tenta INSERT com valor explícito na coluna RowVersion, e o SQL Server
        // rejeita. A migration seguinte recria a coluna física como "rowversion" de fato.
        builder.Property(a => a.RowVersion).IsRowVersion();
    }
}

public class AsoRestricaoConfiguracao : IEntityTypeConfiguration<AsoRestricao>
{
    public void Configure(EntityTypeBuilder<AsoRestricao> builder)
    {
        builder.Property(r => r.Descricao).IsRequired().HasMaxLength(300);
        builder.HasOne(r => r.Aso).WithMany(a => a.Restricoes)
            .HasForeignKey(r => r.AsoId).OnDelete(DeleteBehavior.Cascade);
        builder.HasQueryFilter(r => r.Ativo);
    }
}

public class CursoTreinamentoConfiguracao : IEntityTypeConfiguration<CursoTreinamento>
{
    public void Configure(EntityTypeBuilder<CursoTreinamento> builder)
    {
        builder.Property(c => c.Nome).IsRequired().HasMaxLength(150);
        builder.HasQueryFilter(c => c.Ativo);

        // Mesmo bug já corrigido para Acidentes (ver migration CorrigirRowVersionAcidentes): sem
        // IsRowVersion() o EF tenta INSERT com valor explícito na coluna RowVersion, e o SQL Server
        // rejeita. A migration seguinte recria a coluna física como "rowversion" de fato.
        builder.Property(c => c.RowVersion).IsRowVersion();
    }
}

public class TreinamentoConfiguracao : IEntityTypeConfiguration<Treinamento>
{
    public void Configure(EntityTypeBuilder<Treinamento> builder)
    {
        builder.HasOne(t => t.Trabalhador).WithMany(tr => tr.Treinamentos)
            .HasForeignKey(t => t.TrabalhadorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.CursoTreinamento).WithMany(c => c.Realizacoes)
            .HasForeignKey(t => t.CursoTreinamentoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => new { t.TrabalhadorId, t.DataValidade });
        builder.HasQueryFilter(t => t.Ativo);

        // Mesmo bug já corrigido para Acidentes (ver migration CorrigirRowVersionAcidentes): sem
        // IsRowVersion() o EF tenta INSERT com valor explícito na coluna RowVersion, e o SQL Server
        // rejeita. A migration seguinte recria a coluna física como "rowversion" de fato.
        builder.Property(t => t.RowVersion).IsRowVersion();
    }
}

public class ArquivoCertificadoTreinamentoConfiguracao : IEntityTypeConfiguration<ArquivoCertificadoTreinamento>
{
    public void Configure(EntityTypeBuilder<ArquivoCertificadoTreinamento> builder)
    {
        builder.Property(a => a.NomeArquivo).IsRequired().HasMaxLength(260);
        builder.Property(a => a.ContentType).IsRequired().HasMaxLength(150);

        // Um arquivo por treinamento (decisão do usuário, 22/09: um anexo só, PDF ou foto). Cascade
        // porque o arquivo não tem vida própria — excluído o treinamento, o certificado vai junto.
        builder.HasOne(a => a.Treinamento).WithOne(t => t.ArquivoCertificado)
            .HasForeignKey<ArquivoCertificadoTreinamento>(a => a.TreinamentoId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => a.TreinamentoId).IsUnique();
        builder.HasQueryFilter(a => a.Ativo);
    }
}

// Releitura com IA do nº do certificado (18/12/2026): uma leitura por treinamento, apagada junto com ele.
public class LeituraNumeroCertificadoConfiguracao : IEntityTypeConfiguration<LeituraNumeroCertificado>
{
    public void Configure(EntityTypeBuilder<LeituraNumeroCertificado> builder)
    {
        builder.Property(l => l.NumeroLido).HasMaxLength(100);
        builder.Property(l => l.NumeroConfirmado).HasMaxLength(100);
        builder.Property(l => l.NomeLido).HasMaxLength(200);
        builder.Property(l => l.CursoLido).HasMaxLength(200);
        builder.Property(l => l.Mensagem).HasMaxLength(500);
        builder.HasOne(l => l.Treinamento).WithMany()
            .HasForeignKey(l => l.TreinamentoId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(l => l.TreinamentoId).IsUnique();
        builder.HasQueryFilter(l => l.Ativo);
    }
}

public class ArquivoAsoConfiguracao : IEntityTypeConfiguration<ArquivoAso>
{
    public void Configure(EntityTypeBuilder<ArquivoAso> builder)
    {
        builder.Property(a => a.NomeArquivo).IsRequired().HasMaxLength(260);
        builder.Property(a => a.ContentType).IsRequired().HasMaxLength(150);
        builder.HasOne(a => a.Aso).WithOne(a => a.Arquivo)
            .HasForeignKey<ArquivoAso>(a => a.AsoId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(a => a.AsoId).IsUnique();
        builder.HasQueryFilter(a => a.Ativo);
    }
}

public class CatalogoEpiConfiguracao : IEntityTypeConfiguration<CatalogoEpi>
{
    public void Configure(EntityTypeBuilder<CatalogoEpi> builder)
    {
        builder.Property(c => c.Nome).IsRequired().HasMaxLength(150);
        builder.Property(c => c.Fabricante).HasMaxLength(150);
        builder.Property(c => c.CertificadoAprovacaoNumero).HasMaxLength(20);
        builder.HasOne(c => c.Obra).WithMany()
            .HasForeignKey(c => c.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(c => c.ObraId);
        builder.HasQueryFilter(c => c.Ativo);

        // Mesmo bug já corrigido para Acidentes (ver migration CorrigirRowVersionAcidentes): sem
        // IsRowVersion() o EF tenta INSERT com valor explícito na coluna RowVersion, e o SQL Server
        // rejeita. A migration seguinte recria a coluna física como "rowversion" de fato.
        builder.Property(c => c.RowVersion).IsRowVersion();
    }
}

public class EntregaEpiConfiguracao : IEntityTypeConfiguration<EntregaEpi>
{
    public void Configure(EntityTypeBuilder<EntregaEpi> builder)
    {
        builder.Property(e => e.VistoConsorcioResponsavel).HasMaxLength(150);
        builder.Property(e => e.Motivo).HasMaxLength(200);
        builder.Property(e => e.NumeroListaPresencaNr6).HasMaxLength(50);
        builder.HasOne(e => e.Trabalhador).WithMany(t => t.EntregasEpi)
            .HasForeignKey(e => e.TrabalhadorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.CatalogoEpi).WithMany(c => c.Entregas)
            .HasForeignKey(e => e.CatalogoEpiId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.TrabalhadorId, e.DataValidade });
        builder.HasQueryFilter(e => e.Ativo);

        // Mesmo bug já corrigido para Acidentes (ver migration CorrigirRowVersionAcidentes): sem
        // IsRowVersion() o EF tenta INSERT com valor explícito na coluna RowVersion, e o SQL Server
        // rejeita. A migration seguinte recria a coluna física como "rowversion" de fato.
        builder.Property(e => e.RowVersion).IsRowVersion();
    }
}

public class AlertaConfiguracao : IEntityTypeConfiguration<Alerta>
{
    public void Configure(EntityTypeBuilder<Alerta> builder)
    {
        builder.Property(a => a.Titulo).IsRequired().HasMaxLength(200);
        builder.Property(a => a.EntidadeOrigemTipo).IsRequired().HasMaxLength(60);
        builder.HasOne(a => a.Trabalhador).WithMany()
            .HasForeignKey(a => a.TrabalhadorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Obra).WithMany()
            .HasForeignKey(a => a.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.DestinatarioUsuario).WithMany()
            .HasForeignKey(a => a.DestinatarioUsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.EscalonadoParaUsuario).WithMany()
            .HasForeignKey(a => a.EscalonadoParaUsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.Status, a.Severidade });
        builder.HasQueryFilter(a => a.Ativo);
    }
}

public class AlertaHistoricoEnvioConfiguracao : IEntityTypeConfiguration<AlertaHistoricoEnvio>
{
    public void Configure(EntityTypeBuilder<AlertaHistoricoEnvio> builder)
    {
        builder.Property(h => h.Canal).IsRequired().HasMaxLength(30);
        builder.HasOne(h => h.Alerta).WithMany(a => a.HistoricoEnvios)
            .HasForeignKey(h => h.AlertaId).OnDelete(DeleteBehavior.Cascade);
        builder.HasQueryFilter(h => h.Ativo);
    }
}

public class EvidenciaConfiguracao : IEntityTypeConfiguration<Evidencia>
{
    public void Configure(EntityTypeBuilder<Evidencia> builder)
    {
        builder.Property(e => e.EntidadeTipo).IsRequired().HasMaxLength(60);
        builder.Property(e => e.BlobUrl).IsRequired().HasMaxLength(500);
        builder.Property(e => e.NomeArquivo).IsRequired().HasMaxLength(260);
        builder.Property(e => e.HashSha256).IsRequired().HasMaxLength(64);
        builder.HasOne(e => e.AutorUsuario).WithMany()
            .HasForeignKey(e => e.AutorUsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.EntidadeTipo, e.EntidadeId });
        builder.HasQueryFilter(e => e.Ativo);
    }
}

// Append-only por convenção de aplicação: nenhum repositório deve expor Update/Delete para esta entidade.
public class TrilhaAuditoriaConfiguracao : IEntityTypeConfiguration<TrilhaAuditoria>
{
    public void Configure(EntityTypeBuilder<TrilhaAuditoria> builder)
    {
        builder.Property(t => t.Acao).IsRequired().HasMaxLength(100);
        builder.Property(t => t.EntidadeTipo).IsRequired().HasMaxLength(60);
        builder.Property(t => t.HashRegistroAnterior).IsRequired().HasMaxLength(64);
        builder.Property(t => t.HashRegistroAtual).IsRequired().HasMaxLength(64);
        builder.HasOne(t => t.Usuario).WithMany()
            .HasForeignKey(t => t.UsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(t => t.Trabalhador).WithMany()
            .HasForeignKey(t => t.TrabalhadorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(t => new { t.EntidadeTipo, t.EntidadeId, t.Timestamp });
    }
}

public class MatrizEpiFuncaoConfiguracao : IEntityTypeConfiguration<MatrizEpiFuncao>
{
    public void Configure(EntityTypeBuilder<MatrizEpiFuncao> builder)
    {
        builder.HasOne(m => m.Funcao).WithMany()
            .HasForeignKey(m => m.FuncaoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.CatalogoEpi).WithMany()
            .HasForeignKey(m => m.CatalogoEpiId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.Obra).WithMany()
            .HasForeignKey(m => m.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.FuncaoId, m.CatalogoEpiId, m.ObraId }).IsUnique();
        // Matriz antiga (sem obra): o índice acima não a cobre, porque o SQL Server só o aplica a ObraId preenchido.
        builder.HasIndex(m => new { m.FuncaoId, m.CatalogoEpiId }).IsUnique()
            .HasFilter("[ObraId] IS NULL").HasDatabaseName("IX_MatrizEpiFuncoes_FuncaoId_CatalogoEpiId_SemObra");
        builder.HasQueryFilter(m => m.Ativo);

        // Entidade nova, sem coluna varbinary legada — diferente do resto do arquivo (que corrige
        // um bug retroativo), IsRowVersion() aqui já deve gerar coluna "rowversion" na primeira
        // migration (ver verificação no Passo 6 abaixo).
        builder.Property(m => m.RowVersion).IsRowVersion();
    }
}

public class VinculoCapaceteFuncaoConfiguracao : IEntityTypeConfiguration<VinculoCapaceteFuncao>
{
    public void Configure(EntityTypeBuilder<VinculoCapaceteFuncao> builder)
    {
        builder.HasOne(v => v.Obra).WithMany()
            .HasForeignKey(v => v.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.Funcao).WithMany()
            .HasForeignKey(v => v.FuncaoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(v => v.CatalogoEpi).WithMany()
            .HasForeignKey(v => v.CatalogoEpiId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(v => new { v.ObraId, v.FuncaoId, v.CatalogoEpiId }).IsUnique();
        builder.HasQueryFilter(v => v.Ativo);
        builder.Property(v => v.RowVersion).IsRowVersion();
    }
}

public class EstoqueEpiConfiguracao : IEntityTypeConfiguration<EstoqueEpi>
{
    public void Configure(EntityTypeBuilder<EstoqueEpi> builder)
    {
        builder.HasOne(e => e.CatalogoEpi).WithMany(c => c.Estoques)
            .HasForeignKey(e => e.CatalogoEpiId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Obra).WithMany()
            .HasForeignKey(e => e.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.CatalogoEpiId, e.ObraId }).IsUnique();
        builder.HasOne(e => e.EstoqueMinimoDefinidoPorUsuario).WithMany()
            .HasForeignKey(e => e.EstoqueMinimoDefinidoPorUsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasQueryFilter(e => e.Ativo);

        // Entidade nova — mesmo padrão de MatrizEpiFuncaoConfiguracao acima: sem coluna varbinary
        // legada, então IsRowVersion() já gera a coluna "rowversion" corretamente na primeira migration.
        builder.Property(e => e.RowVersion).IsRowVersion();
    }
}

public class ReservaEpiConfiguracao : IEntityTypeConfiguration<ReservaEpi>
{
    public void Configure(EntityTypeBuilder<ReservaEpi> builder)
    {
        builder.Property(r => r.Tamanho).HasMaxLength(20);
        builder.Property(r => r.MotivoCancelamento).HasMaxLength(300);
        builder.HasOne(r => r.Trabalhador).WithMany()
            .HasForeignKey(r => r.TrabalhadorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.CatalogoEpi).WithMany()
            .HasForeignKey(r => r.CatalogoEpiId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.Obra).WithMany()
            .HasForeignKey(r => r.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(r => r.EntregaEpi).WithMany()
            .HasForeignKey(r => r.EntregaEpiId).OnDelete(DeleteBehavior.Restrict);
        // Fila de separação: (obra, EPI, status) na ordem de criação.
        builder.HasIndex(r => new { r.ObraId, r.CatalogoEpiId, r.Status, r.CreatedAtUtc });
        builder.HasIndex(r => new { r.TrabalhadorId, r.Status });
        builder.HasQueryFilter(r => r.Ativo);
    }
}

public class SolicitacaoReposicaoEpiConfiguracao : IEntityTypeConfiguration<SolicitacaoReposicaoEpi>
{
    public void Configure(EntityTypeBuilder<SolicitacaoReposicaoEpi> builder)
    {
        builder.Property(s => s.NumeroDocumento).IsRequired().HasMaxLength(40);
        builder.Property(s => s.SolicitanteNome).IsRequired().HasMaxLength(200);
        builder.Property(s => s.Observacao).HasMaxLength(500);
        builder.HasOne(s => s.Obra).WithMany()
            .HasForeignKey(s => s.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.SolicitanteUsuario).WithMany()
            .HasForeignKey(s => s.SolicitanteUsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(s => s.Itens).WithOne(i => i.SolicitacaoReposicaoEpi)
            .HasForeignKey(i => i.SolicitacaoReposicaoEpiId).OnDelete(DeleteBehavior.Cascade);
        builder.HasIndex(s => new { s.ObraId, s.CreatedAtUtc });
        // Filtro (Ativo + escopo por obra) registrado em SstDbContext, camada 3 do RBAC.
    }
}

public class SolicitacaoReposicaoEpiItemConfiguracao : IEntityTypeConfiguration<SolicitacaoReposicaoEpiItem>
{
    public void Configure(EntityTypeBuilder<SolicitacaoReposicaoEpiItem> builder)
    {
        builder.ToTable("SolicitacoesReposicaoEpiItens");
        builder.Property(i => i.EpiNome).IsRequired().HasMaxLength(200);
        builder.Property(i => i.CertificadoAprovacaoNumero).HasMaxLength(50);
        builder.Property(i => i.TamanhosEmFalta).HasMaxLength(200);
        builder.HasQueryFilter(i => i.Ativo);
    }
}

public class PlanoIntegracaoConfiguracao : IEntityTypeConfiguration<PlanoIntegracao>
{
    public void Configure(EntityTypeBuilder<PlanoIntegracao> builder)
    {
        builder.HasOne(p => p.Trabalhador).WithMany()
            .HasForeignKey(p => p.TrabalhadorId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Obra).WithMany()
            .HasForeignKey(p => p.ObraId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.Funcao).WithMany()
            .HasForeignKey(p => p.FuncaoId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(p => p.ResponsavelUsuario).WithMany()
            .HasForeignKey(p => p.ResponsavelUsuarioId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.ObraId, p.Status });
        builder.HasIndex(p => new { p.TrabalhadorId, p.Status });
        // Filtro (Ativo + escopo por obra) registrado em SstDbContext, camada 3 do RBAC.
    }
}

public class MovimentacaoEstoqueEpiConfiguracao : IEntityTypeConfiguration<MovimentacaoEstoqueEpi>
{
    public void Configure(EntityTypeBuilder<MovimentacaoEstoqueEpi> builder)
    {
        builder.Property(m => m.Observacao).HasMaxLength(300);
        builder.HasOne(m => m.EstoqueEpi).WithMany(e => e.Movimentacoes)
            .HasForeignKey(m => m.EstoqueEpiId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(m => m.EntregaEpi).WithMany()
            .HasForeignKey(m => m.EntregaEpiId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(m => new { m.EstoqueEpiId, m.CreatedAtUtc });
        builder.HasQueryFilter(m => m.Ativo);

        // Entidade nova — mesmo padrão de MatrizEpiFuncaoConfiguracao acima: sem coluna varbinary
        // legada, então IsRowVersion() já gera a coluna "rowversion" corretamente na primeira migration.
        builder.Property(m => m.RowVersion).IsRowVersion();
    }
}
