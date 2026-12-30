import { test, expect, type Page } from '@playwright/test';

const ATIVIDADES = [
  ['ANDAIME', 'Trabalhos em altura com montagem, desmontagem e uso de andaimes.'],
  ['ICAMENTO', 'Içamento e movimentação de cargas com uso de equipamento de guindar (guindaste) com necessidade de plano de rigging.'],
  ['ESCAVACAO', 'Escavação/remoção de materiais, quando ocorre diferença de nível maior que 1,20 m.'],
];
const quem = () => ({ nome: '', cargo: '' });
const conteudoInicial = () => ({
  empresaContratada: 'AAHBRANT', atividadesCriticas: [] as string[], participantes: [], escopo: '', turnos: '', recursosHumanos: [], responsaveis: [],
  semTerceiros: false, terceiros: [], premissas: 'Garantir inspeção elétrica e liberação identificada', riscosPremissas: [], etapas: [],
  ferramentasManuais: '', ferramentasEletricas: '', equipamentosEspeciais: '', equipamentosResgate: '', epcs: '', epis: '', normas: '', planoEmergencia: '',
  liderancas: [{ momento: 'Liberação das documentações', nomes: '', frequencia: 'Diária' }, { momento: 'Execução das atividades (Andamento)', nomes: '', frequencia: 'Integral' }],
  comentarios: '', elaborador: quem(), aprovador: quem(), aprovadorSst: quem(), cienciaArea: quem(), cienciaSst: quem(), executantes: [],
});

// Servidor de mentira que guarda o que a tela salva e recusa versão antiga, como o de verdade.
async function preparar(page: Page, admin = true) {
  const estado = {
    pfacs: { id: 'p1', obraId: 'o1', obraNome: 'Caxitu', numero: 'PFACS-2026-0001', revisao: 0, atividadeId: null, atividadeNome: 'Escavação da vala de drenagem',
      area: '', equipamento: '', rotineira: false, dataElaboracao: '2026-12-30T00:00:00', dataVencimento: null, conteudo: conteudoInicial() },
    versao: 1, salvos: 0, recusas: 0, atraso: 0, anexos: [] as { id: string; tipo: number; arquivoNome: string }[],
  };
  const dto = () => {
    const c = estado.pfacs.conteudo;
    const exigidos = [...(c.atividadesCriticas.includes('ICAMENTO') ? [{ tipo: 3, rotulo: 'Plano de rigging ou plano de içamento' }] : [])]
      .map((x) => ({ ...x, enviado: estado.anexos.some((a) => a.tipo === x.tipo) }));
    return { ...estado.pfacs, versao: String(estado.versao), anexos: estado.anexos, anexosExigidos: exigidos,
      atividades: ATIVIDADES.map(([codigo, texto]) => ({ codigo, texto, marcada: c.atividadesCriticas.includes(codigo) })),
      pendencias: [...(estado.pfacs.area ? [] : [{ passo: 1, texto: 'Informe a UGB / área.' }]), ...exigidos.filter((x) => !x.enviado).map((x) => ({ passo: 1, texto: `Anexe: ${x.rotulo}.` })),
        ...(c.escopo ? [] : [{ passo: 2, texto: 'Item 1: descreva o escopo da atividade.' }]), ...(c.etapas.length ? [] : [{ passo: 3, texto: 'Item 5: cadastre as etapas da atividade.' }])] };
  };
  await page.addInitScript(() => localStorage.setItem('sst.modoTema', 'light'));
  await page.route('**/api/**', async (route) => {
    const path = new URL(route.request().url()).pathname;
    const metodo = route.request().method();
    if (path === '/api/usuarios/eu') return route.fulfill({ json: { nome: 'Pessoa Teste', ehAdministrador: admin, permissoes: ['apr:ver'] } });
    if (path === '/api/novidades/pendente') return route.fulfill({ json: null });
    if (path === '/api/obras') return route.fulfill({ json: [{ id: 'o1', nome: 'Caxitu', codigo: '072', exigenciasInterCementDesde: '2026-12-21' }] });
    if (path === '/api/pfacs/obras/o1') return route.fulfill({ json: metodo === 'POST' ? { id: 'p1' }
      : [{ ...dto(), atividadesCriticas: [], pendencias: dto().pendencias.length }] });
    if (path === '/api/pfacs/p1/anexos') { estado.anexos.push({ id: `a${estado.anexos.length}`, tipo: 3, arquivoNome: 'rigging.pdf' }); return route.fulfill({ json: { id: 'a' } }); }
    if (path === '/api/pfacs/p1/sugestao') return route.fulfill({ json: { avisos: ['Os riscos do PGR vieram em uma etapa só. Divida na ordem real do serviço.'],
      conteudo: { ...conteudoInicial(), escopo: 'Escopo do PGR', epis: 'Botina\nCapacete', etapas: [{ titulo: 'Escavação', passos: '', nota: '', riscos: [{ perigo: 'Soterramento', medidas: 'Escorar a vala' }] }] } } });
    if (path === '/api/pfacs/p1' && metodo === 'PUT') {
      const { versao, ...dados } = route.request().postDataJSON();
      if (estado.atraso) await new Promise((r) => setTimeout(r, estado.atraso));
      if (versao !== String(estado.versao)) { estado.recusas++; return route.fulfill({ status: 400, json: { erro: 'Outra pessoa salvou este PFACS.' } }); }
      Object.assign(estado.pfacs, dados); estado.versao++; estado.salvos++;
      return route.fulfill({ status: 204 });
    }
    if (path === '/api/pfacs/p1') return route.fulfill({ json: dto() });
    return route.fulfill({ json: [] });
  });
  return estado;
}
const foto = (page: Page, nome: string) => (process.env.PFACS_FOTOS ? page.screenshot({ path: `${process.env.PFACS_FOTOS}/${nome}.png`, fullPage: true }) : null);

test('cria pela lista, marca atividade, anexa e troca de passo salvando', async ({ page }) => {
  const estado = await preparar(page);
  await page.goto('/#/gestao-sst?secao=exigencias-cliente&aba=pfacs');
  await expect(page.getByText('Escavação da vala de drenagem')).toBeVisible();
  await foto(page, '1-lista');
  await page.getByRole('button', { name: 'Novo PFACS' }).click();
  await page.getByLabel('Atividade', { exact: true }).fill('Escavação da vala');
  await page.getByRole('button', { name: 'Criar e preencher' }).click();
  await expect(page.getByRole('heading', { name: /PFACS-2026-0001/ })).toBeVisible();

  await page.getByLabel('UGB / área').fill('Expedição');
  await page.getByRole('checkbox', { name: /Içamento/ }).check();
  await page.getByRole('checkbox', { name: /Escavação/ }).check();
  await page.getByRole('button', { name: 'Salvar', exact: true }).click();
  await expect(page.getByText('Anexe: Plano de rigging ou plano de içamento.')).toBeVisible();
  await foto(page, '2-atividade');
  await page.locator('input[type=file]').first().setInputFiles({ name: 'rigging.pdf', mimeType: 'application/pdf', buffer: Buffer.from('%PDF-1.4') });
  await expect(page.getByText('rigging.pdf')).toBeVisible();
  await expect(page.getByText('Anexe: Plano de rigging ou plano de içamento.')).toHaveCount(0);

  await page.getByRole('tab', { name: /2\. Pessoas/ }).click();
  await page.getByLabel('A atividade consiste em').fill('Escopo escrito por mim');
  await page.getByRole('tab', { name: /5\. Lideranças/ }).click();
  await expect.poll(() => estado.pfacs.conteudo.escopo).toBe('Escopo escrito por mim');
  expect(estado.recusas).toBe(0);
});

test('completar campos não troca o que a pessoa escreveu', async ({ page }) => {
  const estado = await preparar(page);
  await page.goto('/#/gestao-sst/pfacs/p1');
  await page.getByRole('tab', { name: /2\. Pessoas/ }).click();
  await page.getByLabel('A atividade consiste em').fill('Escopo escrito por mim');
  await page.getByRole('button', { name: 'Completar campos' }).click();
  await expect(page.getByText(/Preenchido: etapas e riscos, EPI/)).toBeVisible();
  expect(estado.pfacs.conteudo.escopo).toBe('Escopo escrito por mim');
  expect(estado.pfacs.conteudo.epis).toContain('Botina');
  await foto(page, '3-pessoas');
  await page.getByRole('tab', { name: /3\. Etapas/ }).click();
  await expect(page.getByLabel('Nome da etapa')).toHaveValue('Escavação');
  await foto(page, '4-etapas');
});

test('digitar durante o salvamento e trocar rápido de passo não perde texto', async ({ page }) => {
  const estado = await preparar(page);
  estado.atraso = 500;
  await page.goto('/#/gestao-sst/pfacs/p1');
  await page.getByLabel('UGB / área').fill('Área 1');
  await page.getByRole('tab', { name: /2\. Pessoas/ }).click();
  await page.getByLabel('A atividade consiste em').fill('Digitado durante o salvamento');
  await page.getByRole('tab', { name: /5\. Lideranças/ }).click();
  await page.getByLabel('Particularidades da atividade').fill('Comentário final');
  await page.getByRole('button', { name: 'Voltar aos PFACS' }).click();
  await expect.poll(() => estado.pfacs.conteudo.comentarios).toBe('Comentário final');
  expect(estado.pfacs.conteudo.escopo).toBe('Digitado durante o salvamento');
  expect(estado.recusas).toBe(0);
});

test('quem só consulta não edita; tablet e celular sem rolagem lateral', async ({ page }) => {
  await preparar(page, false);
  await page.goto('/#/gestao-sst/pfacs/p1');
  await expect(page.getByLabel('UGB / área')).toBeDisabled();
  await expect(page.getByRole('button', { name: 'Completar campos' })).toHaveCount(0);
  for (const [nome, width, height] of [['5-tablet', 1280, 800], ['6-celular', 390, 844]] as const) {
    await page.setViewportSize({ width, height });
    expect(await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)).toBeLessThanOrEqual(1);
    await foto(page, nome);
  }
});
