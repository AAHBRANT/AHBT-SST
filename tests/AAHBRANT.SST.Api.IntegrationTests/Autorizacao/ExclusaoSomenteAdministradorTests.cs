using System.Reflection;
using AAHBRANT.SST.Api.Autorizacao;
using AAHBRANT.SST.Api.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace AAHBRANT.SST.Api.IntegrationTests.Autorizacao;

// Exclusão de registro é só do Administrador (decisão do dono do produto). Teste estrutural, no mesmo estilo de
// ExclusaoTurmaSomenteAdministradorTests: todo [HttpDelete] da API exige a policy SomenteAdministrador (ou a do piloto de
// Câmeras, que já exige Administrador), salvo os DELETEs operacionais listados abaixo — que não apagam o registro de
// negócio (foto/anexo de rascunho, participante de lista em edição, revogação lógica etc.). Um DELETE novo que não
// entre em nenhum dos dois grupos quebra este teste de propósito: decidir antes de publicar.
public class ExclusaoSomenteAdministradorTests
{
    // "Controller.Ação" dos DELETEs mantidos com a policy de rotina. Motivo de cada um no PR fix/exclusao-somente-admin.
    private static readonly HashSet<string> DeletesOperacionais =
    [
        "AcidentesController.RemoverFoto",                       // foto da ocorrência, só antes de concluir; exclusão lógica
        "AcidentesController.RemoverDocumento",                  // anexo, só antes da assinatura; exclusão lógica
        "AlojamentosController.RemoverMorador",                  // registra DataSaida, não apaga
        "AprEtapasController.ExcluirRisco",                      // linha da APR em edição (registro principal já é só Admin)
        "AprEtapasController.Excluir",                           // etapa da APR em edição
        "DdsController.RemoverFotoEvidencia",                    // foto de evidência do DDS em andamento
        "DispositivosAgenteController.Revogar",                  // revogação lógica (Ativo = false) com auditoria
        "InspecoesController.RemoverFotoAdicional",              // 2ª foto do item, só com inspeção em andamento
        "InspecoesController.RemoverContatoEmail",               // contato salvo do próprio usuário para envio
        "IntegracoesAtendimentoController.RetirarParticipante",  // tira da lista em edição
        "IntegracoesAtendimentoController.DesfazerNaoAssinou",   // desfaz marcação
        "PermissoesTrabalhoController.ExcluirRiscoCritico",      // linha da PT em edição
        "SessoesTreinamentoController.RemoverFotoEvidencia",     // foto de evidência da turma
        "TreinamentosController.RemoverArquivoCertificado",      // troca de arquivo ilegível
        // Dúvidas levadas ao dono do produto — mantidas até decisão:
        "MembrosCipaController.EncerrarMandato",
        "EmpresasController.RemoverDocumento",
        "UsuariosController.RemoverPerfilObra",
    ];

    private static readonly string[] PoliciesDeAdministrador =
        [PoliticasAutorizacao.SomenteAdministrador, PoliticasAutorizacao.CamerasPiloto];

    private static IEnumerable<(Type Controller, MethodInfo Acao)> AcoesDelete() =>
        typeof(ObrasController).Assembly.GetTypes()
            .Where(t => typeof(ControllerBase).IsAssignableFrom(t) && !t.IsAbstract)
            .SelectMany(t => t.GetMethods(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly)
                .Where(m => m.GetCustomAttributes<HttpDeleteAttribute>().Any())
                .Select(m => (t, m)));

    private static List<string?> Policies(Type controller, MethodInfo acao) =>
        controller.GetCustomAttributes<AuthorizeAttribute>(inherit: true)
            .Concat(acao.GetCustomAttributes<AuthorizeAttribute>())
            .Select(a => a.Policy)
            .ToList();

    [Fact]
    public void TodoDeleteDeRegistroExigeAdministrador()
    {
        var acoes = AcoesDelete().ToList();
        Assert.NotEmpty(acoes);

        var semTrava = acoes
            .Where(x => !DeletesOperacionais.Contains($"{x.Controller.Name}.{x.Acao.Name}"))
            .Where(x => !Policies(x.Controller, x.Acao).Any(p => PoliciesDeAdministrador.Contains(p)))
            .Select(x => $"{x.Controller.Name}.{x.Acao.Name}")
            .ToList();

        Assert.True(semTrava.Count == 0,
            "DELETE sem a policy SomenteAdministrador e fora da lista de operacionais: " + string.Join(", ", semTrava));
    }

    [Fact]
    public void ListaDeOperacionaisNaoTemNomeVelho()
    {
        var existentes = AcoesDelete().Select(x => $"{x.Controller.Name}.{x.Acao.Name}").ToHashSet();
        var orfaos = DeletesOperacionais.Where(n => !existentes.Contains(n)).ToList();
        Assert.True(orfaos.Count == 0, "Itens da lista que não são mais DELETE: " + string.Join(", ", orfaos));
    }

    [Fact]
    public void NenhumDeleteEhAnonimo()
    {
        foreach (var (controller, acao) in AcoesDelete())
        {
            Assert.Empty(acao.GetCustomAttributes<AllowAnonymousAttribute>());
            Assert.Empty(controller.GetCustomAttributes<AllowAnonymousAttribute>());
        }
    }

    // Amostra dos endpoints que passaram a ser só do Administrador neste PR: a policy de rotina saiu e ficou só a de Admin.
    [Theory]
    [InlineData(typeof(PgrsController), nameof(PgrsController.Excluir), "{id:guid}")]
    [InlineData(typeof(PcmsosController), nameof(PcmsosController.Excluir), "{id:guid}")]
    [InlineData(typeof(AsosController), nameof(AsosController.Excluir), "{id:guid}")]
    [InlineData(typeof(ObrasController), nameof(ObrasController.Excluir), "{id:guid}")]
    [InlineData(typeof(PerfisAcessoController), nameof(PerfisAcessoController.Excluir), "{id:guid}")]
    [InlineData(typeof(TrabalhadoresController), nameof(TrabalhadoresController.Excluir), "{id:guid}")]
    [InlineData(typeof(AcidentesController), nameof(AcidentesController.Excluir), "{id:guid}")]
    [InlineData(typeof(RiscosController), nameof(RiscosController.LimparPorObra), "obra/{obraId:guid}")]
    [InlineData(typeof(UsuariosController), nameof(UsuariosController.Excluir), "{id:guid}")]
    public void EndpointsNovosSaoSomenteAdministrador(Type controller, string nome, string rota)
    {
        var acao = controller.GetMethod(nome, BindingFlags.Public | BindingFlags.Instance)!;

        var autorizacoes = acao.GetCustomAttributes<AuthorizeAttribute>().Select(a => a.Policy).ToList();
        Assert.True(autorizacoes.SequenceEqual([PoliticasAutorizacao.SomenteAdministrador]),
            $"{controller.Name}.{nome} deveria ter só a policy {PoliticasAutorizacao.SomenteAdministrador}.");

        var http = acao.GetCustomAttributes<HttpDeleteAttribute>().Single();
        Assert.Equal(rota, http.Template);
    }

    // Novidades: a classe libera qualquer autenticado (ler, marcar como lida); a exclusão soma a policy de Administrador.
    [Fact]
    public void ExcluirNovidadeExigeAdministradorAlemDaPolicyDaClasse()
    {
        var acao = typeof(NovidadesController).GetMethod(nameof(NovidadesController.Excluir))!;
        Assert.Contains(PoliticasAutorizacao.SomenteAdministrador, Policies(typeof(NovidadesController), acao));
    }
}
