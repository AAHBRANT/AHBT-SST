import { Link, useNavigate, useParams } from 'react-router-dom';
import { CameraSwitch20Regular, Person16Regular, Play20Regular, Stop20Regular, Video24Regular } from '@fluentui/react-icons';
import {
  Avatar,
  BotaoAcao,
  Button,
  Card,
  Carregando,
  EstadoVazio,
  FeedbackInline,
  KpiCard,
  PageHeader,
  StatusChip,
  useTipografia,
  type Tom,
} from '@ui';
import { tipoCameraLabel, type CameraResumo } from '../../lib/api';
import { useCameras } from '../../lib/consultas';
import { CORES_DETECTOR, QuadradoRosto } from '../../components/camera/QuadradoRosto';
import { useDetectorRosto } from '../../components/camera/useDetectorRosto';
import { rotuloAlertaTelegram } from './aoVivoRegras';
import { useMonitoramentoCamera, type EstadoMonitoramento } from './useMonitoramentoCamera';
import { mergeClasses, useStyles } from './estilos';
import { descreverIrregularidade, formatarHora, resumoCena } from './rotulos';
import { ehSoAvisoDeCor } from './rotulosOcorrencia';
import { mensagemDaSituacao } from './regrasTetoDiario';

const chipPorEstado: Record<EstadoMonitoramento, { tom: Tom; rotulo: string }> = {
  monitorando: { tom: 'ok', rotulo: 'Monitorando' },
  iniciando: { tom: 'info', rotulo: 'Abrindo a câmera…' },
  parado: { tom: 'neutro', rotulo: 'Parado' },
  erro: { tom: 'alerta', rotulo: 'Câmera indisponível' },
};

// Tela de monitoramento de uma câmera: usa a câmera do próprio dispositivo (tablet na obra), detecta
// movimento no navegador e envia quadros para análise de EPI (capacete e colete).
export function MonitorarCameraPage() {
  const { id = '' } = useParams();
  const navigate = useNavigate();
  const consulta = useCameras();
  if (consulta.isLoading) return <Carregando variante="detalhe" linhas={6} />;
  if (consulta.isError) {
    return (
      <FeedbackInline tom="erro" acao={{ rotulo: 'Tentar de novo', aoClicar: () => void consulta.refetch() }}>
        Não foi possível consultar a câmera.
      </FeedbackInline>
    );
  }
  const camera = consulta.data?.find((c) => c.id === id);
  if (!camera) {
    return (
      <EstadoVazio
        variante="sem-resultado"
        titulo="Câmera não encontrada"
        descricao="Ela pode ter sido excluída ou pertencer a outra obra."
        acao={{ rotulo: 'Voltar para Câmeras', aoClicar: () => navigate('/cameras') }}
      />
    );
  }
  return <Monitoramento key={`${camera.id}-${camera.habilitada}`} camera={camera} />;
}

function Monitoramento({ camera }: { camera: CameraResumo }) {
  const estilos = useStyles();
  const tipo = useTipografia();
  const { videoRef, ...m } = useMonitoramentoCamera(camera.id);
  const monitorando = m.estado === 'monitorando';
  const abrindo = m.estado === 'iniciando';
  const chip = chipPorEstado[m.estado];
  const analise = m.ultimaAnalise;
  const ocorrencia = analise?.situacao === 'ocorrencia';
  // Só a cor do capacete fora do padrão: aviso (âmbar), não falta de EPI.
  const soAvisoCor = !!analise && ehSoAvisoDeCor(analise);
  // Mesmo detector de rosto do cadastro e da assinatura facial, em modo "assinatura" (só exige um rosto
  // no quadro). Aqui ele apenas mostra ao operador que o rosto está visível para a identificação.
  const detector = useDetectorRosto(videoRef, monitorando, 'assinatura');

  const aviso = analise ? mensagemDaSituacao(analise.situacao) : null;
  let situacaoRotulo = '';
  let situacaoTom: Tom = 'ok';
  if (analise) {
    // Falha, teto diário e qualquer situação desconhecida: nunca aparecem como "ok".
    if (aviso) {
      situacaoRotulo = aviso.rotulo;
      situacaoTom = aviso.tom;
    } else {
      situacaoRotulo = soAvisoCor
        ? 'Cor do capacete fora do padrão'
        : descreverIrregularidade(analise.semCapacete, analise.semColete, analise.semOculos ?? 0);
      situacaoTom = soAvisoCor ? 'atencao' : ocorrencia ? 'alerta' : 'ok';
    }
  }

  return (
    <div>
      <PageHeader
        voltarPara="/cameras"
        rotuloVoltar="Voltar para Câmeras"
        titulo={`Monitorar — ${camera.nome}`}
        subtitulo={`${camera.obraNome} · ${camera.areaNome ?? 'Sem área definida'} · ${tipoCameraLabel[camera.tipo] ?? 'Sem tipo'}`}
        acoes={<StatusChip tom={m.semAmostraRecente ? 'atencao' : chip.tom}>{m.semAmostraRecente ? 'Sem imagem recente' : chip.rotulo}</StatusChip>}
      />

      {m.erro && <FeedbackInline tom="erro">{m.erro}</FeedbackInline>}
      {m.semAmostraRecente && <FeedbackInline tom="aviso">A câmera parou de enviar imagens. Confira a conexão do dispositivo.</FeedbackInline>}
      {!camera.habilitada && (
        <FeedbackInline tom="aviso">O monitoramento desta câmera está desligado no cadastro.</FeedbackInline>
      )}

      <div className={estilos.colunas}>
        <div className={estilos.colunaVideo}>
          <div className={estilos.caixaVideo}>
            <video
              ref={videoRef}
              className={estilos.video}
              playsInline
              muted
              aria-label={`Imagem ao vivo da câmera do dispositivo para ${camera.nome}`}
            />
            {!monitorando && (
              <div className={estilos.espera}>
                <Video24Regular aria-hidden="true" />
                <div className={tipo.subtitulo}>
                  {abrindo ? 'Abrindo a câmera…' : 'A imagem aparece aqui quando o monitoramento começa'}
                </div>
              </div>
            )}
            {monitorando && !m.semAmostraRecente && (
              <>
                {/* O vídeo do monitoramento não é espelhado, então o quadrado também não. */}
                <QuadradoRosto caixa={detector.caixa} cor={CORES_DETECTOR.ok} espelhado={false} />
                <div className={mergeClasses(estilos.selo, estilos.seloTopo, tipo.legenda)}>
                  {m.enviando ? 'Movimento detectado · analisando' : m.movimento ? 'Movimento detectado' : 'Cena parada'}
                </div>
                {m.segundosParaProxima > 0 && (
                  <div className={mergeClasses(estilos.selo, estilos.seloBase, tipo.legenda)}>
                    Próxima análise liberada em {m.segundosParaProxima} s
                  </div>
                )}
              </>
            )}
          </div>
          <div className={estilos.linhaLado}>
            <span className={mergeClasses(tipo.corpo, estilos.rotuloMedio)}>
              Usando a câmera {m.lado === 'frontal' ? 'frontal' : 'traseira'} do aparelho
            </span>
            <Button
              className={estilos.botaoVirar}
              icon={<CameraSwitch20Regular />}
              disabled={abrindo}
              onClick={m.virarCamera}
            >
              {m.lado === 'frontal' ? 'Usar câmera traseira' : 'Usar câmera frontal'}
            </Button>
          </div>
          <FeedbackInline tom="info">
            Mantenha esta tela aberta e o tablet ligado na tomada. Se a tela bloquear ou a página fechar, o
            monitoramento para. Enquanto houver movimento, as fotos são analisadas uma após a outra, sem
            intervalo.
          </FeedbackInline>
        </div>

        <div className={estilos.colunaPainel}>
          <Card densidade="compacta">
            <div className={estilos.cardInterno}>
              <div className={mergeClasses(tipo.legenda, estilos.rotuloMedio)}>
                {analise ? `Última análise · ${formatarHora(analise.em)}` : 'Última análise'}
              </div>
              {analise ? (
                <>
                  <div className={estilos.linha}>
                    <StatusChip tom={situacaoTom}>{situacaoRotulo}</StatusChip>
                    {!aviso && (
                      <span className={tipo.corpo}>
                        {resumoCena(
                          analise.pessoas,
                          analise.semCapacete,
                          analise.semColete,
                          analise.capaceteNaoAvaliavel ?? 0,
                          analise.coleteNaoAvaliavel ?? 0,
                          analise.semOculos ?? 0,
                          analise.oculosNaoAvaliavel ?? 0,
                        )}
                      </span>
                    )}
                  </div>
                  {ocorrencia && (
                    <div className={tipo.corpo}>
                      {soAvisoCor
                        ? 'Aviso de padrão · sem Telegram'
                        : rotuloAlertaTelegram(analise.alertaEnviado, camera.modoSombra === true ? false : camera.avisarTelegram).texto}
                    </div>
                  )}
                  {ocorrencia &&
                    (analise.trabalhadorNome ? (
                      <div className={estilos.faixaRosto}>
                        <Avatar name={analise.trabalhadorNome} color="brand" size={36} aria-hidden="true" />
                        <div className={estilos.faixaRostoTextos}>
                          <span className={tipo.corpo}>
                            <strong>{analise.trabalhadorNome}</strong>
                          </span>
                          <StatusChip tom="ok" icone={<Person16Regular />}>
                            Identificado pelo rosto
                          </StatusChip>
                        </div>
                      </div>
                    ) : (
                      <div className={mergeClasses(tipo.corpo, estilos.rotuloMedio)}>Trabalhador não identificado</div>
                    ))}
                </>
              ) : (
                <div className={mergeClasses(tipo.corpo, estilos.rotuloMedio)}>
                  {monitorando
                    ? 'Aguardando o primeiro movimento para analisar.'
                    : 'Nenhuma análise nesta sessão ainda.'}
                </div>
              )}
            </div>
          </Card>

          <div className={estilos.indicadores}>
            <KpiCard rotulo="Análises" valor={m.contadores.analises} tom="neutro" />
            <KpiCard
              rotulo="Ocorrências"
              valor={m.contadores.ocorrencias}
              tom={m.contadores.ocorrencias > 0 ? 'alerta' : 'neutro'}
            />
            <KpiCard rotulo="Alertas enviados" valor={m.contadores.alertas} tom="neutro" />
          </div>

          <Card densidade="compacta">
            <div className={estilos.cardInterno}>
              <div className={estilos.topoOcorrencias}>
                <div className={tipo.subtitulo}>Ocorrências desta sessão</div>
                <Link to="/cameras?aba=alertas" className={mergeClasses(estilos.verTodas, tipo.corpo)}>
                  Ver todas
                </Link>
              </div>
              {m.ocorrenciasSessao.length === 0 ? (
                <div className={mergeClasses(tipo.corpo, estilos.rotuloMedio)}>
                  Nenhuma ocorrência registrada nesta sessão.
                </div>
              ) : (
                <ul className={estilos.lista}>
                  {m.ocorrenciasSessao.map((o) => (
                    <li key={o.ocorrenciaId ?? o.em.getTime()} className={estilos.itemOcorrencia}>
                      <div className={tipo.corpo}>
                        {formatarHora(o.em)} · {descreverIrregularidade(o.semCapacete, o.semColete, o.semOculos ?? 0)}
                      </div>
                      <div className={mergeClasses(tipo.legenda, estilos.rotuloMedio)}>
                        {resumoCena(o.pessoas, o.semCapacete, o.semColete, 0, 0, o.semOculos ?? 0)}
                      </div>
                      {o.trabalhadorNome ? (
                        <StatusChip tom="ok" icone={<Person16Regular />}>
                          {o.trabalhadorNome} · pelo rosto
                        </StatusChip>
                      ) : (
                        <div className={mergeClasses(tipo.legenda, estilos.rotuloMedio)}>
                          Trabalhador não identificado
                        </div>
                      )}
                    </li>
                  ))}
                </ul>
              )}
            </div>
          </Card>

          {monitorando || abrindo ? (
            <BotaoAcao
              tom="ver"
              aria-label={abrindo ? 'Cancelar abertura' : 'Parar monitoramento'}
              icon={<Stop20Regular />}
              className={estilos.botao}
              onClick={m.parar}
            >
              {abrindo ? 'Cancelar abertura' : 'Parar monitoramento'}
            </BotaoAcao>
          ) : (
            <BotaoAcao
              tom="baixar"
              aria-label="Iniciar monitoramento"
              icon={<Play20Regular />}
              className={estilos.botao}
              disabled={!camera.habilitada}
              onClick={() => void m.iniciar()}
            >
              Iniciar monitoramento
            </BotaoAcao>
          )}
        </div>
      </div>
    </div>
  );
}
