// CBO da pessoa (08/12/2026): a função é padrão do PGR ("Motorista") e o CBO do cargo no G-RH diz o tipo real.
// Pílula bege com texto vinho, igual ao mockup docs/mockups/cbo-por-colaborador-2026-12-08.html.
export function EtiquetaCbo({ cbo, prefixo = false }: { cbo?: string | null; prefixo?: boolean }) {
  if (!cbo) return null;
  return (
    <span
      title="CBO do cargo no G-RH"
      style={{
        display: 'inline-block',
        marginLeft: 8,
        padding: '1px 8px',
        borderRadius: 999,
        background: '#ebe9ad',
        color: '#670000',
        fontSize: 12,
        fontWeight: 600,
        whiteSpace: 'nowrap',
        verticalAlign: 'middle',
      }}
    >
      {prefixo ? `CBO ${cbo}` : cbo}
    </span>
  );
}
