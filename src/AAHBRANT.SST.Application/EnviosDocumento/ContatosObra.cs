using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.EnviosDocumento;

// Formato do destinatário no painel "Enviar ocorrência". Desde 10/12/2026 não existe mais cadastro de contato da
// obra: a lista sai dos usuários (EquipeOcorrencia), com WhatsApp e e-mail do perfil. A tabela antiga fica no banco.

public record ContatoObraDto(
    Guid Id,
    Guid ObraId,
    PapelContatoObra Papel,
    string Nome,
    string? Cargo,
    string? WhatsApp,
    string? Email,
    bool RecebeOcorrencias,
    bool RecebeRelatorios,
    bool RecebeDds,
    bool RecebeInspecoes,
    CanalPreferidoContato CanalPreferido,
    string? SubstitutoNome,
    string? SubstitutoWhatsApp,
    string? SubstitutoEmail,
    DateTime? ConsentimentoWhatsAppEm,
    string? ConsentimentoWhatsAppRegistradoPor);

internal static class ContatoObraMapeamento
{
    public static ContatoObraDto ParaDto(ContatoObra c) => new(c.Id, c.ObraId, c.Papel, c.Nome, c.Cargo, c.WhatsApp, c.Email,
        c.RecebeOcorrencias, c.RecebeRelatorios, c.RecebeDds, c.RecebeInspecoes, c.CanalPreferido,
        c.SubstitutoNome, c.SubstitutoWhatsApp, c.SubstitutoEmail, c.ConsentimentoWhatsAppEm, c.ConsentimentoWhatsAppRegistradoPor);
}
