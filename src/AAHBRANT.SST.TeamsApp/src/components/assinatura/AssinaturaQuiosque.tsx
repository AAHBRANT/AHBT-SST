import { useEffect, useRef, useState } from 'react';
import {
  Badge,
  Button,
  Dialog,
  DialogActions,
  DialogBody,
  DialogContent,
  DialogSurface,
  DialogTitle,
  Table,
  TableBody,
  TableCell,
  TableHeader,
  TableHeaderCell,
  TableRow,
  Text,
  tokens,
} from '@fluentui/react-components';
import { Camera24Regular, Checkmark24Filled, LockClosed24Regular, Warning24Regular } from '@fluentui/react-icons';
import { BotaoBiometriaDigital } from './BotaoBiometriaDigital';
import { AssinaturaConfirmadaTelaCheia } from './AssinaturaConfirmadaTelaCheia';
import { api, metodoAutenticacaoAssinaturaLabel, StatusDocumentoAssinatura, type DocumentoAssinatura } from '../../lib/api';
import { capturarDigitalLocal, credencialLeitura, estaAgenteLocalDisponivel, obterDispositivoLocal, type DispositivoLocal } from '../../lib/agenteBiometricoLocal';
import { tocarBipeAssinaturaAceita } from '../../lib/bipeAssinatura';
import { SeletorFotoCamera } from '../SeletorFotoCamera';
import { formatarAssinaturaDigital } from './assinaturaDigital';
import { MutacaoEnfileiradaOfflineError } from '../../lib/offline/syncEngine';
import { usePageStyles } from '../../pages/pageStyles';
import { ErroFacialDialog } from './ErroFacialDialog';
import { FilaFacialDds, type ResultadoFilaFacial } from '../dds/FilaFacialDds';

function extrairMensagemErro(e: unknown, fallback: string): string {
  if (!(e instanceof Error)) return fallback;
  const trechoJson = e.message.match(/\{.*\}$/);
  if (trechoJson) {
    try {
      const corpo = JSON.parse(trechoJson[0]) as { erro?: string };
      if (typeof corpo.erro === 'string') return corpo.erro;
    } catch {
      // corpo não era JSON — cai no fallback abaixo
    }
  }
  return e.message || fallback;
}

export interface AssinaturaQuiosqueProps {
  entidadeTipo: string;
  entidadeId: string;
  // Obra do trabalhador que vai assinar — necessária só pelo bloco de reconhecimento facial (o
  // Identify busca no PersonGroup da obra). Os demais métodos (Futronic/sessão logada) não usam.
  obraId: string;
  // Chamado quando uma assinatura feita NESTA tela fecha o documento (Finalizado), depois da confirmação em
  // tela cheia. A Inspeção usa para voltar ao detalhe já com o "Imprimir adesivo" aberto (18/11/2026).
  aoFinalizarAssinatura?: () => void;
}

// Bloco de quiosque do Motor de Assinatura Eletrônica (docs/Motor-Assinatura-Eletronica.md §5,
// etapa 14 — extraído de AssinarDdsPage.tsx para permitir reuso em Treinamento/EPI/APR/PT/Inspeções
// sem duplicar a lógica de autenticação). O backend já é genérico desde a etapa 6
// (EntidadeTipo/EntidadeId); esta extração torna o frontend igualmente plugável — para usar em um
// novo módulo, basta renderizar <AssinaturaQuiosque entidadeTipo="..." entidadeId={id} /> dentro da
// página de detalhe do módulo. Crachá/QR+PIN e WebAuthn/FIDO2 foram removidos do sistema em 31/08
// (decisão do usuário: único método de assinatura é a digital via leitor Futronic FS80H, "para não
// dar conflitos" com métodos alternativos) — sem o leitor local disponível não há como assinar aqui.
export function AssinaturaQuiosque({ entidadeTipo, entidadeId, obraId, aoFinalizarAssinatura }: AssinaturaQuiosqueProps) {
  const estilos = usePageStyles();
  const [documento, setDocumento] = useState<DocumentoAssinatura | null>(null);
  const [processando, setProcessando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);
  const [erroFacial, setErroFacial] = useState<string | null>(null);
  const [ultimoAssinante, setUltimoAssinante] = useState<string | null>(null);
  const [agenteLocalDisponivel, setAgenteLocalDisponivel] = useState(false);
  const [dispositivoLocal, setDispositivoLocal] = useState<DispositivoLocal | null>(null);
  const [pendenteFacial, setPendenteFacial] = useState(false);
  const [confirmandoFinalizacao, setConfirmandoFinalizacao] = useState(false);
  const [finalizando, setFinalizando] = useState(false);
  const [filaFacialAberta, setFilaFacialAberta] = useState(false);

  useEffect(() => {
    estaAgenteLocalDisponivel().then(async (disponivel) => {
      setAgenteLocalDisponivel(disponivel);
      if (disponivel) {
        const dispositivo = await obterDispositivoLocal();
        setDispositivoLocal(dispositivo);
      }
    });
  }, []);

  async function carregar() {
    try {
      setErro(null);
      await api.assinatura.criar(entidadeTipo, entidadeId);
      const doc = await api.assinatura.obter(entidadeTipo, entidadeId);
      setDocumento(doc);
    } catch (e) {
      setErro(extrairMensagemErro(e, 'Falha ao carregar a tela de assinatura.'));
    }
  }

  useEffect(() => {
    carregar();
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [entidadeTipo, entidadeId]);

  async function assinarComBiometriaLocal() {
    if (!documento || !dispositivoLocal) return;
    try {
      setProcessando(true);
      setErro(null);
      setUltimoAssinante(null);
      const captura = await capturarDigitalLocal(dispositivoLocal.dispositivoId);
      const signatario = await api.assinatura.autenticarBiometriaLocal(
        documento.id,
        credencialLeitura(dispositivoLocal, captura.leituras[0]),
        captura.trabalhadorId,
        captura.score,
        captura.imagemPng,
      );
      setUltimoAssinante(signatario.trabalhadorNome);
      tocarBipeAssinaturaAceita();
      const doc = await api.assinatura.obter(entidadeTipo, entidadeId);
      setDocumento(doc);
    } catch (e) {
      setErro(extrairMensagemErro(e, 'Falha na autenticação via biometria local.'));
    } finally {
      setProcessando(false);
    }
  }

  // Pedido do usuário (01/09): Patrulha de Segurança/Inspeção aceita só 1 assinatura (o backend já
  // rejeita uma segunda em IRegistradorAssinaturaService — isso aqui é só a UI não deixar tentar de
  // novo). Outros documentos (DDS, PT, EPI) continuam com quantas assinaturas forem necessárias.
  const assinaturaUnicaConcluida = entidadeTipo === 'Inspecao' && (documento?.signatarios.length ?? 0) > 0;

  // Finalizado: não aceita mais assinaturas, o comprovante e o hash ficam congelados (11/10). Inspeção e DDS
  // são finalizados sozinhos (assinatura única / encerramento do DDS) — finalizar um DDS no meio barraria
  // os participantes que ainda vão chegar, por isso o botão não aparece para eles.
  const finalizado = documento?.status === StatusDocumentoAssinatura.Finalizado;
  // Espera a confirmação em tela cheia (2,5 s) antes de sair da tela. Só dispara com assinatura feita aqui
  // (ultimoAssinante): abrir um documento que já estava finalizado não redireciona.
  const aoFinalizarRef = useRef(aoFinalizarAssinatura);
  aoFinalizarRef.current = aoFinalizarAssinatura;
  useEffect(() => {
    if (!finalizado || !ultimoAssinante || !aoFinalizarRef.current) return;
    const t = window.setTimeout(() => aoFinalizarRef.current?.(), 2700);
    return () => window.clearTimeout(t);
  }, [finalizado, ultimoAssinante]);

  const podeFinalizar = !finalizado && entidadeTipo !== 'Inspecao' && entidadeTipo !== 'Dds' && entidadeTipo !== 'OrdemServico' && (documento?.signatarios.length ?? 0) > 0;

  async function finalizar() {
    if (!documento) return;
    try {
      setFinalizando(true);
      setErro(null);
      setDocumento(await api.assinatura.finalizar(documento.id));
      setConfirmandoFinalizacao(false);
    } catch (e) {
      setConfirmandoFinalizacao(false);
      setErro(extrairMensagemErro(e, 'Não foi possível finalizar o documento.'));
    } finally {
      setFinalizando(false);
    }
  }

  async function assinarComFacial(arquivo: File) {
    if (!documento) return;
    try {
      setErro(null);
      setErroFacial(null);
      setPendenteFacial(false);
      setUltimoAssinante(null);
      const signatario = await api.assinatura.autenticarFacial(documento.id, obraId, arquivo);
      setUltimoAssinante(signatario.trabalhadorNome);
      tocarBipeAssinaturaAceita();
      const doc = await api.assinatura.obter(entidadeTipo, entidadeId);
      setDocumento(doc);
    } catch (e) {
      if (e instanceof MutacaoEnfileiradaOfflineError) {
        setPendenteFacial(true);
        return;
      }
      setErroFacial(extrairMensagemErro(e, 'Falha na autenticação facial.'));
    }
  }

  // Só a entrega/termo/devolução de EPI, com um único funcionário assinando, usa a foto avulsa. Nos demais
  // documentos (DDS, APR, PT, inspeção, treinamento...) a assinatura facial é só pela fila facial.
  const facialAvulsa = entidadeTipo === 'EntregaEpi' || entidadeTipo === 'TermoCompromissoEpi' || entidadeTipo === 'DevolucaoEpi';

  // Envio da fila facial: o servidor identifica quem é pela foto e registra a assinatura no documento.
  async function enviarFotoFila(foto: File): Promise<ResultadoFilaFacial> {
    if (!documento) throw new Error('Documento ainda carregando.');
    try {
      const signatario = await api.assinatura.autenticarFacial(documento.id, obraId, foto);
      setDocumento(await api.assinatura.obter(entidadeTipo, entidadeId));
      return { trabalhadorId: signatario.trabalhadorId, trabalhadorNome: signatario.trabalhadorNome, jaConfirmado: false };
    } catch (e) {
      if (e instanceof MutacaoEnfileiradaOfflineError) throw new Error('Sem internet: a foto não pôde ser verificada agora.');
      if (e instanceof Error && /já assinou/i.test(e.message)) return { trabalhadorNome: 'Esta pessoa', jaConfirmado: true };
      throw e;
    }
  }

  return (
    <div>
      <AssinaturaConfirmadaTelaCheia nome={ultimoAssinante} />
      {erro && <Text className={estilos.erro}>{erro}</Text>}

      {finalizado ? (
        <div className={estilos.card} style={{ marginBottom: 16, maxWidth: 480 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
            <LockClosed24Regular style={{ color: tokens.colorPaletteGreenForeground1 }} />
            <Text weight="semibold">Documento finalizado</Text>
          </div>
          <Text style={{ display: 'block', marginTop: 8 }}>
            Não aceita novas assinaturas. O comprovante com o código de verificação e o QR de validação foram gerados.
          </Text>
        </div>
      ) : assinaturaUnicaConcluida ? (
        <div className={estilos.card} style={{ marginBottom: 16, maxWidth: 480 }}>
          <div style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
            <Checkmark24Filled style={{ color: tokens.colorPaletteGreenForeground1 }} />
            <Text weight="semibold">Inspeção assinada</Text>
          </div>
          <Text style={{ display: 'block', marginTop: 8 }}>
            A Patrulha de Segurança aceita apenas uma assinatura, já registrada abaixo.
          </Text>
        </div>
      ) : (
        <div className={estilos.card} style={{ marginBottom: 16, maxWidth: 480 }}>
          <Text weight="semibold" style={{ display: 'block', marginBottom: 12 }}>
            Digital (leitor local — Futronic FS80H)
          </Text>
          <BotaoBiometriaDigital
            onClick={assinarComBiometriaLocal}
            disabled={processando || !documento || !agenteLocalDisponivel || !dispositivoLocal}
          />
          {!(agenteLocalDisponivel && dispositivoLocal) && (
            <div style={{ display: 'flex', alignItems: 'flex-start', gap: 8, marginTop: 12 }}>
              <Warning24Regular />
              <Text>
                Leitor Futronic não encontrado nesta máquina. Verifique se o leitor está conectado e se o Agente
                Biométrico está em execução, depois recarregue esta página — ou use o reconhecimento facial abaixo.
              </Text>
            </div>
          )}
          {ultimoAssinante && (
            <div style={{ display: 'flex', alignItems: 'center', gap: 8, marginTop: 12 }}>
              <Checkmark24Filled style={{ color: tokens.colorPaletteGreenForeground1 }} />
              <Text>Assinatura registrada: {ultimoAssinante}</Text>
            </div>
          )}
        </div>
      )}

      {!assinaturaUnicaConcluida && !finalizado && (
        <div className={estilos.card} style={{ marginBottom: 16, maxWidth: 480 }}>
          <Text weight="semibold" style={{ display: 'block', marginBottom: 12 }}>
            Facial
          </Text>
          {facialAvulsa ? (
            <>
              {pendenteFacial && (
                <Text style={{ display: 'block', marginBottom: 8 }}>
                  Sem internet — a foto foi salva neste dispositivo e será verificada assim que a conexão voltar.
                </Text>
              )}
              <SeletorFotoCamera
                aoSelecionarArquivo={assinarComFacial}
                aoErroValidacao={setErroFacial}
                rotulo="Assinar com facial"
                desabilitado={!documento}
                tamanho="medium"
                variante="facialAzure"
                modoCamera="user"
                modoCaptura="assinatura"
                exigirCamera
              />
            </>
          ) : (
            <Button appearance="primary" size="large" icon={<Camera24Regular />} disabled={!documento} onClick={() => setFilaFacialAberta(true)}>
              Abrir fila facial
            </Button>
          )}
        </div>
      )}

      <div className={estilos.card}>
        <div className={estilos.toolbar}>
          <Text weight="semibold">Assinaturas registradas ({documento?.signatarios.length ?? 0})</Text>
          {podeFinalizar && (
            <Button appearance="secondary" icon={<LockClosed24Regular />} onClick={() => setConfirmandoFinalizacao(true)}>
              Finalizar documento
            </Button>
          )}
        </div>
        <Table noNativeElements>
          <TableHeader>
            <TableRow>
              <TableHeaderCell>Nome</TableHeaderCell>
              <TableHeaderCell>Método</TableHeaderCell>
              <TableHeaderCell>Assinatura</TableHeaderCell>
            </TableRow>
          </TableHeader>
          <TableBody>
            {documento?.signatarios.map((signatario) => (
              <TableRow key={signatario.trabalhadorId}>
                <TableCell>{signatario.trabalhadorNome}</TableCell>
                <TableCell>
                  <Badge appearance="tint">{metodoAutenticacaoAssinaturaLabel[signatario.metodoAutenticacao]}</Badge>
                </TableCell>
                <TableCell>{formatarAssinaturaDigital(signatario.assinadoEm)}</TableCell>
              </TableRow>
            ))}
          </TableBody>
        </Table>
      </div>
      <ErroFacialDialog mensagem={erroFacial} aoFechar={() => setErroFacial(null)} />
      <FilaFacialDds
        enviarFoto={enviarFotoFila}
        titulo="Fila facial"
        subtitulo={`${documento?.signatarios.length ?? 0} assinatura(s) registrada(s)`}
        aberto={filaFacialAberta}
        aoFechar={() => setFilaFacialAberta(false)}
        aoPresencaConfirmada={() => undefined}
      />
      <Dialog open={confirmandoFinalizacao} onOpenChange={(_, d) => { if (!d.open && !finalizando) setConfirmandoFinalizacao(false); }}>
        <DialogSurface>
          <DialogBody>
            <DialogTitle>Finalizar documento?</DialogTitle>
            <DialogContent>
              Depois de finalizado, o documento não aceita mais assinaturas e o comprovante fica congelado como prova,
              com {documento?.signatarios.length ?? 0} assinatura(s). Confira se todos que precisavam assinar já assinaram.
            </DialogContent>
            <DialogActions>
              <Button appearance="secondary" disabled={finalizando} onClick={() => setConfirmandoFinalizacao(false)}>Cancelar</Button>
              <Button appearance="primary" disabled={finalizando} onClick={() => void finalizar()}>
                {finalizando ? 'Finalizando…' : 'Finalizar'}
              </Button>
            </DialogActions>
          </DialogBody>
        </DialogSurface>
      </Dialog>
    </div>
  );
}
