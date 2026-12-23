using System.Security.Cryptography;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using AAHBRANT.SST.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Adesivo;

// Um QR Code por objeto, o mesmo na etiqueta e no selo da inspeção (23/12/2026). Reaproveita a tag já vinculada,
// para o que foi impresso antes continuar apontando para o objeto, e só cria se não existir.
public static class TagQrDoObjeto
{
    public static async Task<Dictionary<Guid, string>> GarantirAsync(IAppDbContext db, TipoEntidadeVinculada tipo, IReadOnlyList<Guid> objetos, CancellationToken ct)
    {
        // Tag Perdida não abre a página pública, por isso não serve para imprimir de novo.
        var existentes = await db.TagsIdentificacao
            .Where(t => t.Tipo == TipoTag.QrCode && t.Status != StatusTag.Desativada && t.Status != StatusTag.Perdida
                && t.EntidadeVinculadaTipo == tipo && t.EntidadeVinculadaId != null && objetos.Contains(t.EntidadeVinculadaId.Value))
            .ToListAsync(ct);
        var uids = existentes.GroupBy(t => t.EntidadeVinculadaId!.Value).ToDictionary(g => g.Key,
            g => g.OrderByDescending(t => t.Status == StatusTag.Vinculada).ThenBy(t => t.Uid, StringComparer.Ordinal).First().Uid);

        var faltam = objetos.Distinct().Where(id => !uids.ContainsKey(id)).ToList();
        if (faltam.Count == 0) return uids;
        foreach (var id in faltam)
        {
            // 128 bits aleatórios: não há como adivinhar o endereço de outro objeto.
            var uid = $"{Prefixo(tipo)}-{Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant()}";
            db.TagsIdentificacao.Add(new TagIdentificacao
            {
                Uid = uid, Tipo = TipoTag.QrCode, Status = StatusTag.Vinculada, EntidadeVinculadaTipo = tipo, EntidadeVinculadaId = id,
            });
            uids[id] = uid;
        }
        await db.SaveChangesAsync(ct);
        return uids;
    }

    private static string Prefixo(TipoEntidadeVinculada tipo) => tipo switch
    {
        TipoEntidadeVinculada.Veiculo => "VEI",
        TipoEntidadeVinculada.Alojamento => "ALO",
        TipoEntidadeVinculada.Inspecao => "INS",
        _ => "ITM",
    };
}
