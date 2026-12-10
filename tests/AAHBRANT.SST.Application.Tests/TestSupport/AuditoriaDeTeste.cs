using AAHBRANT.SST.Application.Common.Interfaces;

namespace AAHBRANT.SST.Application.Tests.TestSupport;

// Dublê de IAuditoriaService: só guarda o que foi registrado, para o teste conferir.
public sealed class AuditoriaDeTeste : IAuditoriaService
{
    public List<(string Acao, string EntidadeTipo, Guid EntidadeId, Guid? UsuarioId)> Registros { get; } = new();

    public Task RegistrarAsync(string acao, string entidadeTipo, Guid entidadeId, Guid? usuarioId,
        Guid? trabalhadorId, object? dadosDepois, CancellationToken ct)
    {
        Registros.Add((acao, entidadeTipo, entidadeId, usuarioId));
        return Task.CompletedTask;
    }
}
