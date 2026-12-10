using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace AAHBRANT.SST.Infrastructure.Persistencia.Seed;

// Seeder idempotente rodado a cada start da API (checa antes de inserir — não é EF Core
// migration HasData, para não hardcodar GUIDs em código de migração). Duas responsabilidades:
//
// 1. Os 12 perfis de sistema da §44 da Base de Conhecimento (TipoPerfilAcesso), EhSistema=true.
// 2. Catálogo baseline de Permissao (Codigo/Modulo/Acao) — UM código por módulo já implementado
//    no backend hoje. Os códigos/ações abaixo NÃO são citação literal da Base de Conhecimento
//    (que não define um vocabulário de permissão granular) — são proposta própria, alinhada aos
//    módulos que já existem em código, no mesmo espírito de docs/RBAC-Matrix.md (o próprio
//    RBAC-Matrix.md já se declara "rascunho técnico de partida" pendente de validação da
//    Diretoria/Gestor QSMS).
//
// Deliberadamente NÃO semeamos PerfilAcessoPermissao (quais permissões cada perfil recebe, em
// qual escopo): essa é exatamente a decisão de negócio que a tela "Perfis & Matriz de
// Permissões" existe para capturar, e RBAC-Matrix.md é só um rascunho — hardcodar isso no
// seeder equivaleria a tratar um rascunho não validado como regra de produção.
public static class RbacSeeder
{
    private static readonly (TipoPerfilAcesso Tipo, string Nome)[] PerfisDeSistema =
    {
        (TipoPerfilAcesso.Administrador, "Administrador"),
        (TipoPerfilAcesso.Diretor, "Diretor"),
        (TipoPerfilAcesso.GestorQsms, "Gestor QSMS"),
        (TipoPerfilAcesso.EngenheiroSeguranca, "Engenheiro de Segurança"),
        (TipoPerfilAcesso.TecnicoSeguranca, "Técnico de Segurança"),
        (TipoPerfilAcesso.MedicoDoTrabalho, "Médico do Trabalho"),
        (TipoPerfilAcesso.Rh, "RH"),
        (TipoPerfilAcesso.GestorDeObra, "Gestor de Obra"),
        (TipoPerfilAcesso.Encarregado, "Encarregado"),
        (TipoPerfilAcesso.Trabalhador, "Trabalhador"),
        (TipoPerfilAcesso.Auditor, "Auditor"),
        (TipoPerfilAcesso.Terceiro, "Terceiro"),
    };

    private static readonly (string Codigo, string Modulo, string Acao, string Descricao)[] CatalogoPermissoes =
    {
        ("organizacional:ver", "Organizacional", "Ver", "Ver Obra/Setor/Equipe/Função"),
        ("organizacional:criar", "Organizacional", "Criar", "Criar Obra/Setor/Equipe/Função"),
        ("organizacional:editar", "Organizacional", "Editar", "Editar Obra/Setor/Equipe/Função"),
        ("organizacional:excluir", "Organizacional", "Excluir", "Excluir Obra/Setor/Equipe/Função"),

        ("trabalhador:ver", "Trabalhador", "Ver", "Ver cadastro de trabalhador"),
        ("trabalhador:criar", "Trabalhador", "Criar", "Criar cadastro de trabalhador"),
        ("trabalhador:editar", "Trabalhador", "Editar", "Editar cadastro de trabalhador"),
        ("trabalhador:excluir", "Trabalhador", "Excluir", "Excluir cadastro de trabalhador"),
        ("trabalhador:assinatura", "Trabalhador", "Assinatura", "Configurar assinatura eletrônica do trabalhador (PIN, Termo de Aceite, consentimento biométrico)"),

        ("aso:ver_status", "Aso", "VerStatus", "Ver status do ASO (Apto/Inapto/etc.), sem detalhe clínico"),
        ("aso:ver_clinico", "Aso", "VerClinico", "Ver conteúdo clínico completo do ASO"),
        ("aso:criar", "Aso", "Criar", "Criar/agendar ASO"),
        ("aso:editar", "Aso", "Editar", "Editar ASO"),
        ("aso:homologar", "Aso", "Homologar", "Homologar resultado clínico do ASO"),

        // PR-SST-003 — Saúde Ocupacional: PCMSO (documento + campos específicos), exames
        // complementares e aptidões para atividade crítica, além do ASO já existente acima.
        ("pcmso:ver", "Pcmso", "Ver", "Ver PCMSO"),
        ("pcmso:criar", "Pcmso", "Criar", "Criar PCMSO"),
        ("pcmso:editar", "Pcmso", "Editar", "Editar PCMSO"),

        ("examecomplementar:ver", "ExameComplementar", "Ver", "Ver exames complementares (audiometria, acuidade visual etc.)"),
        ("examecomplementar:criar", "ExameComplementar", "Criar", "Registrar exame complementar"),
        ("examecomplementar:editar", "ExameComplementar", "Editar", "Editar exame complementar"),

        ("aptidao:ver", "Aptidao", "Ver", "Ver aptidões para atividade crítica"),
        ("aptidao:criar", "Aptidao", "Criar", "Registrar aptidão para atividade crítica"),
        ("aptidao:editar", "Aptidao", "Editar", "Editar aptidão para atividade crítica"),

        ("treinamento:ver", "Treinamento", "Ver", "Ver treinamentos"),
        ("treinamento:criar", "Treinamento", "Criar", "Criar treinamento/curso"),
        ("treinamento:editar", "Treinamento", "Editar", "Editar treinamento/curso"),

        ("epi:ver", "Epi", "Ver", "Ver catálogo/entregas de EPI"),
        ("epi:criar", "Epi", "Criar", "Criar catálogo/entrega de EPI"),
        ("epi:editar", "Epi", "Editar", "Editar catálogo/entrega de EPI"),

        ("epc:ver", "Epc", "Ver", "Ver catálogo/instalações de EPC"),
        ("epc:criar", "Epc", "Criar", "Criar catálogo/instalação de EPC"),
        ("epc:editar", "Epc", "Editar", "Editar catálogo/instalação de EPC"),

        ("uniforme:ver", "Uniforme", "Ver", "Ver catálogo/entregas de uniforme"),
        ("uniforme:criar", "Uniforme", "Criar", "Criar catálogo/entrega de uniforme"),
        ("uniforme:editar", "Uniforme", "Editar", "Editar catálogo/entrega de uniforme"),


        ("risco:ver", "Risco", "Ver", "Ver atividades/perigos/riscos"),
        ("risco:criar", "Risco", "Criar", "Criar atividade/perigo/risco"),
        ("risco:editar", "Risco", "Editar", "Editar atividade/perigo/risco"),
        ("risco:aprovar_liberacao", "Risco", "AprovarLiberacao", "Aprovar liberação de atividade de risco (§45 — motor de elegibilidade)"),

        ("pgr:ver", "Pgr", "Ver", "Ver PGR/plano de ação/revisões"),
        ("pgr:criar", "Pgr", "Criar", "Criar PGR/plano de ação"),
        ("pgr:editar", "Pgr", "Editar", "Editar PGR/plano de ação"),

        ("identificacao:ver", "Identificacao", "Ver", "Ver áreas/tags NTAG-QR"),
        ("identificacao:criar", "Identificacao", "Criar", "Criar área/tag"),
        ("identificacao:editar", "Identificacao", "Editar", "Editar área/tag"),

        ("apr:ver", "Apr", "Ver", "Ver APR"),
        ("apr:criar", "Apr", "Criar", "Criar/elaborar APR"),
        ("apr:editar", "Apr", "Editar", "Editar etapas/riscos da APR"),
        ("apr:aprovar", "Apr", "Aprovar", "Aprovar/reprovar APR"),

        ("auditoria:ver_trilha", "Auditoria", "VerTrilha", "Ver trilha de auditoria"),
        ("auditoria:ver_evidencias", "Auditoria", "VerEvidencias", "Ver evidências anexadas"),

        ("usuario:ver", "Usuario", "Ver", "Ver usuários"),
        ("usuario:criar", "Usuario", "Criar", "Criar/pré-provisionar usuário"),
        ("usuario:editar", "Usuario", "Editar", "Editar usuário (status, vínculo)"),
        ("usuario:excluir", "Usuario", "Excluir", "Excluir/desativar usuário"),

        ("perfilacesso:ver", "PerfilAcesso", "Ver", "Ver perfis de acesso"),
        ("perfilacesso:criar", "PerfilAcesso", "Criar", "Criar perfil de acesso customizado"),
        ("perfilacesso:editar", "PerfilAcesso", "Editar", "Editar perfil de acesso"),
        ("perfilacesso:excluir", "PerfilAcesso", "Excluir", "Excluir perfil de acesso customizado"),
        ("perfilacesso:gerenciar_permissoes", "PerfilAcesso", "GerenciarPermissoes", "Definir a matriz de permissões de um perfil"),

        // Códigos adicionados quando o enforcement de autorização (PermissaoAuthorizationHandler)
        // foi implementado — mesma natureza de proposta própria dos códigos acima (não citação
        // literal da Base de Conhecimento), cobrindo os módulos implementados depois do catálogo
        // original (PT, Inspeções, NC, Acidentes, Matriz Legal, Gestão Documental, Alertas).
        ("pt:ver", "PermissaoTrabalho", "Ver", "Ver Permissão de Trabalho"),
        ("pt:criar", "PermissaoTrabalho", "Criar", "Elaborar Permissão de Trabalho"),
        ("pt:editar", "PermissaoTrabalho", "Editar", "Editar cabeçalho, pré-requisitos, tipos de trabalho, verificações, EPI/EPC e riscos críticos da PT"),
        ("pt:autorizar", "PermissaoTrabalho", "Autorizar", "Autorizar/liberar a Permissão de Trabalho"),
        ("pt:encerrar", "PermissaoTrabalho", "Encerrar", "Encerrar a Permissão de Trabalho"),

        ("inspecao:ver", "Inspecao", "Ver", "Ver inspeções e modelos de checklist"),
        ("inspecao:criar", "Inspecao", "Criar", "Criar inspeção"),
        ("inspecao:responder", "Inspecao", "Responder", "Responder itens do checklist da inspeção"),
        ("inspecao:encerrar", "Inspecao", "Encerrar", "Encerrar inspeção"),

        ("alojamento:ver", "Alojamento", "Ver", "Ver alojamentos cadastrados e seus moradores"),
        ("alojamento:criar", "Alojamento", "Criar", "Cadastrar alojamento"),
        ("alojamento:gerenciar-moradores", "Alojamento", "GerenciarMoradores", "Adicionar/remover morador de alojamento"),
        ("alojamento:configurar", "Alojamento", "Configurar", "Editar configuração global de Alojamento"),

        ("checklist:ver", "Checklist", "Ver", "Ver modelos de checklist"),
        ("checklist:gerenciar", "Checklist", "Gerenciar", "Criar/versionar modelo de checklist"),

        ("materialapoio:ver", "MaterialApoio", "Ver", "Ver materiais de apoio (sinalização, instruções técnicas)"),
        ("materialapoio:criar", "MaterialApoio", "Criar", "Enviar novo material de apoio"),
        ("materialapoio:excluir", "MaterialApoio", "Excluir", "Excluir material de apoio"),

        ("nc:ver", "NaoConformidade", "Ver", "Ver não conformidades"),
        ("nc:criar", "NaoConformidade", "Criar", "Registrar não conformidade"),
        ("nc:editar", "NaoConformidade", "Editar", "Editar não conformidade"),
        ("nc:enviar", "NaoConformidade", "Enviar", "Encaminhar formalmente a ocorrência ao responsável"),
        ("nc:responder", "NaoConformidade", "Responder", "Responder a ocorrência e registrar/concluir a ação corretiva"),
        ("nc:encerrar", "NaoConformidade", "Encerrar", "Validar, devolver ou encerrar a ocorrência"),

        ("acidente:ver", "Acidente", "Ver", "Ver acidentes/incidentes"),
        ("acidente:criar", "Acidente", "Criar", "Registrar acidente/incidente"),
        ("acidente:editar", "Acidente", "Editar", "Editar registro de acidente/investigação"),
        ("acidente:avancar_status", "Acidente", "AvancarStatus", "Avançar status do acidente"),
        // Dado pessoal (CPF/telefone) de pessoa externa envolvida em ocorrência; cada consulta é auditada.
        // Entra só no catálogo: nenhum perfil recebe por padrão. Proposta (LGPD, necessidade): Administrador,
        // Gestor QSMS, Engenheiro de Segurança e Técnico de Segurança — o Admin libera em Perfis & Matriz.
        ("acidente:ver_dados_pessoais", "Acidente", "VerDadosPessoais", "Ver CPF e telefone de pessoa externa envolvida em ocorrência (cada consulta é auditada)"),

        ("hht:ver", "RegistroHht", "Ver", "Ver registros mensais de HHT por obra"),
        ("hht:criar", "RegistroHht", "Criar", "Lançar registro mensal de HHT"),
        ("hht:editar", "RegistroHht", "Editar", "Editar registro mensal de HHT"),
        ("hht:excluir", "RegistroHht", "Excluir", "Excluir registro mensal de HHT"),

        ("alerta:ver", "Alerta", "Ver", "Ver alertas"),
        ("alerta:criar", "Alerta", "Criar", "Criar alerta manualmente"),
        ("alerta:editar", "Alerta", "Editar", "Editar/excluir registro de alerta"),
        ("alerta:tratar", "Alerta", "Tratar", "Iniciar tratamento/resolver/ignorar alerta"),
        ("alerta:escalonar", "Alerta", "Escalonar", "Escalonar alerta"),

        ("planoacao:ver", "AcaoPlano", "Ver", "Ver ações de plano vinculadas (NC/Acidente)"),
        ("planoacao:criar", "AcaoPlano", "Criar", "Criar ação de plano"),
        ("planoacao:editar", "AcaoPlano", "Editar", "Editar ação de plano"),
        ("planoacao:validar", "AcaoPlano", "Validar", "Validar/concluir ação de plano"),

        ("dds:ver", "Dds", "Ver", "Ver DDS (Diálogo Diário de Segurança)"),
        ("dds:criar", "Dds", "Criar", "Criar DDS a partir das atividades do dia"),
        ("dds:conduzir", "Dds", "Conduzir", "Marcar itens do checklist e registrar participantes durante a condução do DDS"),
        ("dds:encerrar", "Dds", "Encerrar", "Encerrar DDS"),
        ("dds:exportar", "Dds", "Exportar", "Exportar DDS em PDF"),

        // Motor de Assinatura Eletrônica (docs/Motor-Assinatura-Eletronica.md §5, etapa 6) — genérico,
        // usado pela tela de quiosque de qualquer módulo (Dds hoje, Treinamento/EPI/APR/PT/Inspeções
        // depois), por isso módulo próprio em vez de reaproveitar "dds:conduzir".
        ("assinatura:ver", "Assinatura", "Ver", "Ver status e signatários de um documento de assinatura eletrônica"),
        ("assinatura:assinar", "Assinatura", "Assinar", "Assinar um documento no quiosque (crachá/QR + PIN ou biometria)"),
        ("assinatura:finalizar", "Assinatura", "Finalizar", "Fechar um documento de assinatura para novas assinaturas e gerar o hash de integridade (etapa 8)"),


        ("ativo:ver", "Ativo", "Ver", "Ver cadastro de ativos de SST (extintores/equipamentos)"),
        ("ativo:criar", "Ativo", "Criar", "Cadastrar ativo de SST"),
        ("ativo:editar", "Ativo", "Editar", "Editar ativo de SST"),
        ("ativo:excluir", "Ativo", "Excluir", "Excluir ativo de SST"),

        ("regraalerta:ver", "RegraAlerta", "Ver", "Ver limiares de antecedência/severidade do Motor Central de Alertas"),
        ("regraalerta:criar", "RegraAlerta", "Criar", "Cadastrar limiar de antecedência/severidade por módulo"),
        ("regraalerta:editar", "RegraAlerta", "Editar", "Editar limiar de antecedência/severidade por módulo"),
        ("regraalerta:excluir", "RegraAlerta", "Excluir", "Excluir limiar de antecedência/severidade por módulo"),

        // Calendário do Teams dentro do app (requisito do usuário, 2026-08-29) — combina os
        // eventos reais do Outlook/Teams do usuário logado (Graph) com os vencimentos que o Motor
        // de Alertas já gera para ele. Endpoint sempre pessoal (o próprio usuário logado, nunca
        // terceiros), mas ainda assim exige permissão explícita, mesmo padrão de todo módulo aqui.
        ("calendario:ver", "Calendario", "Ver", "Ver a própria agenda dentro do app (Outlook/Teams + vencimentos do SST)"),

        ("suporte-ia:usar", "SuporteIa", "Usar", "Abrir solicitações e consultar o histórico do suporte com IA"),
        ("suporte-ia:administrar", "SuporteIa", "Administrar", "Ver e tratar todas as solicitações abertas na Central de Suporte IA"),

        // Motor de Aplicabilidade Legal (requisito do usuário, 2026-08-29) — cadastro restrito a
        // quem tem competência para validar conteúdo jurídico (QSMS/Diretoria); "responder" o
        // questionário de aplicabilidade por obra é uma ação mais operacional, por isso permissão
        // própria em vez de reaproveitar requisitolegal:editar.
        ("requisitolegal:ver", "RequisitoLegal", "Ver", "Ver requisitos legais e seus critérios de aplicabilidade"),
        ("requisitolegal:criar", "RequisitoLegal", "Criar", "Cadastrar requisito legal e seus critérios de aplicabilidade"),
        ("requisitolegal:editar", "RequisitoLegal", "Editar", "Editar requisito legal e seus critérios de aplicabilidade"),
        ("requisitolegal:excluir", "RequisitoLegal", "Excluir", "Excluir requisito legal"),
        ("questionarioaplicabilidade:gerenciar", "QuestionarioAplicabilidade", "Gerenciar", "Cadastrar/editar/excluir itens do questionário de aplicabilidade"),
        ("questionarioaplicabilidade:responder", "QuestionarioAplicabilidade", "Responder", "Responder o questionário de aplicabilidade de uma obra"),

        // Módulo CIPA (NR-5, requisito do usuário, 2026-08-31) — dimensionamento, processo eleitoral,
        // membros/treinamentos, reuniões, inspeções e SIPAT cobertos por só 2 ações (mesmo espírito
        // de questionarioaplicabilidade:gerenciar) para não pulverizar o catálogo em uma permissão
        // por sub-recurso; exportar (atas em PDF) fica separado por já ser o padrão de outros módulos.
        ("cipa:ver", "Cipa", "Ver", "Ver dimensionamento, processo eleitoral, membros, reuniões, inspeções e SIPAT da CIPA"),
        ("cipa:gerenciar", "Cipa", "Gerenciar", "Cadastrar/editar/excluir dimensionamento, conduzir processo eleitoral, gerenciar membros/treinamentos, reuniões, inspeções e SIPAT da CIPA"),
        ("cipa:exportar", "Cipa", "Exportar", "Exportar atas de eleição e de reunião da CIPA em PDF"),

        ("terceirizado:ver", "Terceirizado", "Ver", "Ver empresas terceirizadas, contratos e pessoas vinculadas"),
        ("terceirizado:criar", "Terceirizado", "Criar", "Cadastrar empresa terceirizada e pessoas em vagas de contrato"),
        ("terceirizado:editar", "Terceirizado", "Editar", "Editar empresa terceirizada"),
        ("terceirizado:excluir", "Terceirizado", "Excluir", "Inativar empresa terceirizada"),
        // Não concedida a nenhum PerfilAcesso humano — existe só para o AppRole do webhook do G-Juri
        // (Task 10) casar contra ela via AppRolesReconhecidas. Separada de "terceirizado:criar" de
        // propósito (revisão técnica durante o planejamento): a permissão de um usuário humano
        // cadastrar empresas pela tela nunca deve, mesmo que indiretamente, autorizar quem pode
        // chamar o webhook.
        ("terceirizado:integracao-gjuri", "Terceirizado", "IntegracaoGJuri", "Receber webhook de contrato validado/encerrado do G-Juri"),
        ("estoque:integracao-gsupri", "Estoque", "IntegracaoGsupri", "Receber eventos de estoque do G-SUPRI (identidade de aplicação)"),
        ("obra:integracao-comunicados", "Obra", "IntegracaoComunicados", "Ler obras e logos pelo app de Comunicados (identidade de aplicação)"),
    };

    public static async Task ExecutarAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<SstDbContext>();

        var tiposExistentes = await db.PerfisAcesso
            .IgnoreQueryFilters()
            .Where(p => p.Tipo != null)
            .Select(p => p.Tipo!.Value)
            .ToListAsync(ct);

        foreach (var (tipo, nome) in PerfisDeSistema)
        {
            if (tiposExistentes.Contains(tipo)) continue;

            db.PerfisAcesso.Add(new PerfilAcesso
            {
                Tipo = tipo,
                Nome = nome,
                EhSistema = true
            });
        }

        var codigosExistentes = await db.Permissoes
            .IgnoreQueryFilters()
            .Select(p => p.Codigo)
            .ToListAsync(ct);

        foreach (var (codigo, modulo, acao, descricao) in CatalogoPermissoes)
        {
            if (codigosExistentes.Contains(codigo)) continue;

            db.Permissoes.Add(new Permissao
            {
                Codigo = codigo,
                Modulo = modulo,
                Acao = acao,
                Descricao = descricao
            });
        }

        await db.SaveChangesAsync(ct);

        await ConcederAsoClinicoQuemJaViaAsync(db, ct);
    }

    // aso:ver_clinico passou a ser checada de verdade em 10/12/2026 (LGPD): antes, quem tinha só
    // aso:ver_status já recebia as observações clínicas e baixava o arquivo do ASO. Para não tirar isso
    // de quem precisa no dia a dia, estes perfis de sistema recebem aso:ver_clinico no MESMO escopo do
    // aso:ver_status que já têm. Exceção pontual à regra do cabeçalho (não semear a matriz), restrita a
    // manter o acesso que esses perfis já tinham. Idempotente e respeita a matriz: só insere se o perfil
    // nunca teve linha de aso:ver_clinico (nem inativa/negada — se o Admin tirou, não volta sozinho).
    // Os demais perfis (Diretor, Gestor QSMS, RH, Gestor de Obra, Encarregado, Auditor, Terceiro,
    // Trabalhador) deixam de ver o clínico; o Admin concede em Perfis & Matriz se precisar.
    private static readonly TipoPerfilAcesso[] PerfisQueMantemAsoClinico =
    {
        TipoPerfilAcesso.Administrador,
        TipoPerfilAcesso.EngenheiroSeguranca,
        TipoPerfilAcesso.TecnicoSeguranca,
        TipoPerfilAcesso.MedicoDoTrabalho,
    };

    private static async Task ConcederAsoClinicoQuemJaViaAsync(SstDbContext db, CancellationToken ct)
    {
        var permissoes = await db.Permissoes
            .Where(p => p.Codigo == "aso:ver_status" || p.Codigo == "aso:ver_clinico")
            .Select(p => new { p.Id, p.Codigo })
            .ToListAsync(ct);
        var verStatusId = permissoes.FirstOrDefault(p => p.Codigo == "aso:ver_status")?.Id;
        var verClinicoId = permissoes.FirstOrDefault(p => p.Codigo == "aso:ver_clinico")?.Id;
        if (verStatusId is null || verClinicoId is null) return;

        var perfis = await db.PerfisAcesso
            .Where(p => p.Tipo != null && PerfisQueMantemAsoClinico.Contains(p.Tipo.Value))
            .Select(p => p.Id)
            .ToListAsync(ct);
        if (perfis.Count == 0) return;

        var linhas = await db.PerfisAcessoPermissoes
            .IgnoreQueryFilters()
            .Where(pp => perfis.Contains(pp.PerfilAcessoId)
                && (pp.PermissaoId == verStatusId || pp.PermissaoId == verClinicoId))
            .Select(pp => new { pp.PerfilAcessoId, pp.PermissaoId, pp.Escopo, pp.Ativo, pp.Permitido })
            .ToListAsync(ct);

        var jaTemLinhaClinico = linhas.Where(l => l.PermissaoId == verClinicoId).Select(l => l.PerfilAcessoId).ToHashSet();
        var novos = linhas
            .Where(l => l.PermissaoId == verStatusId && l.Ativo && l.Permitido && !jaTemLinhaClinico.Contains(l.PerfilAcessoId))
            .Select(l => new { l.PerfilAcessoId, l.Escopo })
            .Distinct()
            .ToList();
        if (novos.Count == 0) return;

        foreach (var n in novos)
        {
            db.PerfisAcessoPermissoes.Add(new PerfilAcessoPermissao
            {
                PerfilAcessoId = n.PerfilAcessoId,
                PermissaoId = verClinicoId.Value,
                Escopo = n.Escopo,
                Permitido = true
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
