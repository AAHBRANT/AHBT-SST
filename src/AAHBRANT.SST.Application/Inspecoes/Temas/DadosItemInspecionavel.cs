using AAHBRANT.SST.Application.Common;
using AAHBRANT.SST.Application.Common.Interfaces;
using AAHBRANT.SST.Domain.Entidades;
using FluentValidation;
using Microsoft.EntityFrameworkCore;

namespace AAHBRANT.SST.Application.Inspecoes.Temas;

// Localização de qualquer item e controle do extintor (23/12/2026).
public record DadosItemInspecionavel(
    string? Setor = null, string? Local = null, string? NumeroCilindro = null, string? TipoExtintor = null,
    string? Capacidade = null, DateTime? ValidadeCarga = null, DateTime? ValidadeTesteHidrostatico = null)
{
    // O setor digitado com outra caixa ("almoxarifado") vira o já usado na obra, para não abrir dois grupos.
    public async Task AplicarAsync(IAppDbContext db, ItemInspecionavel item, string temaNome, CancellationToken ct)
    {
        var usados = await db.ItensInspecionaveis.Where(i => i.ObraId == item.ObraId && i.Setor != null)
            .Select(i => i.Setor!).Distinct().ToListAsync(ct);
        Aplicar(item, temaNome, usados);
    }

    public void Aplicar(ItemInspecionavel item, string temaNome, IEnumerable<string> setoresUsados)
    {
        var setor = Limpo(Setor);
        item.Setor = setor is null ? null
            : setoresUsados.FirstOrDefault(s => FuncaoSstClassifier.Normalizar(s) == FuncaoSstClassifier.Normalizar(setor)) ?? setor;
        item.Local = Limpo(Local);
        if (!TemaExtintor.Eh(temaNome)) return;
        item.NumeroCilindro = Limpo(NumeroCilindro);
        item.TipoExtintor = Limpo(TipoExtintor);
        item.Capacidade = Limpo(Capacidade);
        item.ValidadeCarga = ValidadeCarga?.Date;
        item.ValidadeTesteHidrostatico = ValidadeTesteHidrostatico?.Date;
    }

    private static string? Limpo(string? t) => string.IsNullOrWhiteSpace(t) ? null : t.Trim();
}

public class DadosItemInspecionavelValidator : AbstractValidator<DadosItemInspecionavel>
{
    public DadosItemInspecionavelValidator()
    {
        RuleFor(x => x.Setor).MaximumLength(100).WithMessage("O setor deve ter até 100 caracteres.");
        RuleFor(x => x.Local).MaximumLength(100).WithMessage("A sala ou local deve ter até 100 caracteres.");
        RuleFor(x => x.NumeroCilindro).MaximumLength(50).WithMessage("O número do cilindro deve ter até 50 caracteres.");
        RuleFor(x => x.TipoExtintor).MaximumLength(50).WithMessage("O tipo do extintor deve ter até 50 caracteres.");
        RuleFor(x => x.Capacidade).MaximumLength(30).WithMessage("A capacidade deve ter até 30 caracteres.");
        RuleFor(x => x.ValidadeCarga).Must(AnoValido).WithMessage("Confira o ano da validade da carga.");
        RuleFor(x => x.ValidadeTesteHidrostatico).Must(AnoValido).WithMessage("Confira o ano da validade do teste hidrostático.");
    }

    private static bool AnoValido(DateTime? d) => d is null || d.Value.Year is >= 2000 and <= 2100;
}

// Os temas não têm tipo: o de extintor é reconhecido pelo nome ("Extintores", "Extintor da obra").
public static class TemaExtintor
{
    public static bool Eh(string? temaNome) => FuncaoSstClassifier.Normalizar(temaNome ?? string.Empty).Contains("extintor");
}

public static class LocalItem
{
    // "EXT-014 — Almoxarifado · Sala 2"
    public static string Rotulo(string identificacao, string? setor, string? local)
    {
        var onde = string.Join(" · ", new[] { setor, local }.Where(x => !string.IsNullOrWhiteSpace(x)));
        return onde.Length == 0 ? identificacao : $"{identificacao} — {onde}";
    }
}
