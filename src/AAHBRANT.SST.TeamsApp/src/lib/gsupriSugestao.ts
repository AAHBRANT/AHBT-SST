// Sugestão de destino ao vincular um material do G-SUPRI/G-NESIS, a partir da descrição.
// É só ajuda de preenchimento: quem confirma e salva o vínculo (permanente) é a administração.
export type DestinoSugerido = { categoria: 'EPI' | 'EPC' | 'UNIFORME'; catalogoId: string | null; palavra: string };

const palavrasPorCategoria: Record<DestinoSugerido['categoria'], string[]> = {
  UNIFORME: ['uniforme', 'camisa', 'camiseta', 'calca', 'jaleco', 'bermuda'],
  EPC: ['extintor', 'cone', 'fita zebrada', 'guarda-corpo', 'guarda corpo', 'linha de vida', 'placa de sinalizacao', 'rede de protecao'],
  EPI: ['capacete', 'luva', 'botina', 'bota', 'oculos', 'protetor', 'colete', 'cinto de seguranca', 'mascara', 'respirador',
    'avental', 'perneira', 'mangote', 'abafador', 'talabarte', 'trava-quedas', 'trava quedas'],
};

export function normalizar(texto: string): string {
  return texto.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().replace(/\s+/g, ' ').trim();
}

// Palavra inteira, com plural simples (luva/luvas), como no servidor.
function contemPalavra(texto: string, palavra: string): boolean {
  const escapada = palavra.replace(/[.*+?^${}()|[\]\\]/g, '\\$&');
  return new RegExp(`(^|[^\\p{L}\\p{N}])${escapada}(es|s)?($|[^\\p{L}\\p{N}])`, 'u').test(texto);
}

export function sugerirDestino(
  descricao: string,
  catalogos: Record<string, { id: string; nome: string }[]>,
): DestinoSugerido | null {
  const texto = normalizar(descricao);
  for (const categoria of ['UNIFORME', 'EPC', 'EPI'] as const) {
    const palavra = palavrasPorCategoria[categoria].find(p => contemPalavra(texto, p));
    if (!palavra) continue;
    // Só pré-seleciona o produto do catálogo quando há exatamente um com essa palavra no nome.
    const candidatos = (catalogos[categoria] ?? []).filter(c => contemPalavra(normalizar(c.nome), palavra));
    return { categoria, catalogoId: candidatos.length === 1 ? candidatos[0].id : null, palavra };
  }
  return null;
}
