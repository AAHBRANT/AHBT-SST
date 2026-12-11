import { TrilhaNavegacao } from './TrilhaNavegacao';
import { localizarNaNavegacao, rotaDaSecao } from './mapaNavegacao';
import type { ComponentType, ReactElement, ReactNode, SVGProps } from 'react';
import { useEffect, useRef, useState } from 'react';
import { NavLink, useLocation, useNavigate } from 'react-router-dom';
import {
  makeStyles,
  mergeClasses,
  Text,
  Badge,
  Button,
  Toast,
  ToastTitle,
  Toaster,
  Tooltip,
  Dialog,
  DialogSurface,
  DialogTitle,
  DialogBody,
  DialogActions,
  Input,
  Menu,
  MenuTrigger,
  MenuPopover,
  MenuList,
  MenuItem,
  useToastController,
} from '@fluentui/react-components';
import {
  Add24Regular,
  ClipboardTaskListLtr24Regular,
  Alert24Regular,
  BriefcaseMedical24Regular,
  ChevronLeft24Regular,
  ChevronRight24Regular,
  WeatherSunny24Regular,
  WeatherMoon24Regular,
  Checkmark20Regular,
  Fingerprint24Regular,
  PersonAvailable24Regular,
  Camera20Regular,
  ChatMultiple24Regular,
  HatGraduation24Regular,
  ShieldCheckmark24Regular,
} from '@fluentui/react-icons';
import { designTokens } from '@ui';
import { useThemeMode } from '../theme/ThemeModeContext';
import { useTeamsContext } from '../teams/useTeamsContext';
import { useUsuarioLogado } from '../lib/UsuarioLogadoContext';
import { obterContaNavegadorAtiva } from '../lib/browserAuth';
import { useAcessoCameras, useObras } from '../lib/consultas';
import {
  api,
  FrequenciaPendenciaAutomatica,
  StatusAlerta,
  type NovidadeVersao,
  type Obra,
  type PendenciaAutomatica,
  type PlanoIntegracao,
} from '../lib/api';
import { LogoAahbrant } from './MarcaAahbrant';
import { SyncStatusBadge } from '../components/SyncStatusBadge';
import { NovidadesModal } from '../components/novidades/NovidadesModal';
import { FuncionarioNovoModal } from '../components/planos-integracao/FuncionarioNovoModal';
import { PendenciasAutomaticasModal } from '../components/pendencias/PendenciasAutomaticasModal';
import { MaterialRecebidoModal } from '../components/material-recebido/MaterialRecebidoModal';
import { confirmacaoMaterial, type ConfirmacoesMaterial } from '../lib/confirmacaoMaterial';
import { ID_TOASTER_GLOBAL } from '../lib/toaster';
import { AvisoErroModal } from '../components/avisos/AvisoErroModal';
import { BotaoSstIa } from '../components/sst-ia/BotaoSstIa';
import {
  IconeAdministracao,
  IconeCalendario,
  IconeItensRegularizar,
  IconeCamera,
  IconeCapacete,
  IconeCracha,
  IconeGestaoSst,
  IconeIaBrilho,
  IconeInicio,
  IconeOcorrencia,
  IconePessoas,
} from './IconesRail';
import { SubitensRail } from './SubitensRail';
import { CLASSE_ITEM_ATIVO, CLASSE_ITEM_DESTAQUE, usePilulaRail } from './usePilulaRail';

// Rail de navegação (Hub Gênesis SST — design decidido em sessão anterior): faixa fina só com
// ícones + tooltip ao passar o mouse/focar, no lugar do menu largo com texto. O botão de
// expandir/recolher (removido na reformulação Hub Gênesis, pedido de volta pelo usuário em 31/08)
// alterna entre essa faixa fina e uma versão larga com rótulos visíveis, sem o overlay flutuante
// de mobile da versão antiga (app roda majoritariamente dentro do Teams desktop/browser).
const LARGURA_RAIL_COLAPSADO = '64px';
const LARGURA_RAIL_EXPANDIDO = '240px';
const CHAVE_RAIL_EXPANDIDO = 'sst.railExpandido';
const VERSAO_APP = '5.183.0';
const TAMANHO_MAXIMO_FOTO_PERFIL_BYTES = 8 * 1024 * 1024;
const DIMENSAO_MAXIMA_FOTO_PERFIL = 256;

// Fotos de celular (vários MB, resolução alta) não cabem cruas no localStorage (quota ~5-10MB por
// origem) e travavam o perfil quando o setItem estourava a quota. Redimensiona para um avatar
// pequeno e recomprime em JPEG antes de persistir.
function redimensionarFotoPerfil(dataUrlOriginal: string, dimensaoMaxima: number): Promise<string> {
  return new Promise((resolve, reject) => {
    const imagem = new Image();
    imagem.onload = () => {
      const escala = Math.min(1, dimensaoMaxima / Math.max(imagem.width, imagem.height));
      const largura = Math.max(1, Math.round(imagem.width * escala));
      const altura = Math.max(1, Math.round(imagem.height * escala));
      const canvas = document.createElement('canvas');
      canvas.width = largura;
      canvas.height = altura;
      const contexto = canvas.getContext('2d');
      if (!contexto) {
        reject(new Error('Não foi possível processar a imagem.'));
        return;
      }
      contexto.drawImage(imagem, 0, 0, largura, altura);
      resolve(canvas.toDataURL('image/jpeg', 0.82));
    };
    imagem.onerror = () => reject(new Error('Arquivo de imagem inválido.'));
    imagem.src = dataUrlOriginal;
  });
}

const useStyles = makeStyles({
  root: {
    display: 'grid',
    gridTemplateRows: '56px 1fr',
    height: '100vh',
    width: '100%',
    transition: 'grid-template-columns 0.15s ease',
  },
  // Abaixo de 680px a sidebar sai do fluxo do grid (vira overlay position:fixed, ver `rail`) — sem
  // isso o conteúdo nunca recebia de fato uma viewport estreita, então nenhuma media query de
  // página (Dashboard, DetailPageLayout etc.) chegava a disparar (achado ao testar no celular, 20/09).
  rootColapsado: {
    gridTemplateColumns: `${LARGURA_RAIL_COLAPSADO} 1fr`,
    '@media (max-width: 680px)': { gridTemplateColumns: '1fr' },
  },
  rootExpandido: {
    gridTemplateColumns: `${LARGURA_RAIL_EXPANDIDO} 1fr`,
    '@media (max-width: 680px)': { gridTemplateColumns: '1fr' },
  },
  rail: {
    gridRow: '2',
    gridColumn: '1',
    background: designTokens.colorRailBackground,
    borderRight: `1px solid ${designTokens.colorRailBorder}`,
    color: designTokens.colorRailInk,
    display: 'flex',
    flexDirection: 'column',
    alignItems: 'stretch',
    padding: '8px 0',
    gap: '4px',
    position: 'relative',
    overflowY: 'auto',
    overflowX: 'hidden',
    '@media (max-width: 680px)': {
      position: 'fixed',
      top: '56px',
      left: 0,
      bottom: 0,
      width: LARGURA_RAIL_EXPANDIDO,
      zIndex: 25,
      boxShadow: '0 16px 36px rgba(0, 0, 0, 0.28)',
      transform: 'translateX(-100%)',
      transition: 'transform 0.2s ease',
    },
  },
  railAberto: {
    '@media (max-width: 680px)': { transform: 'translateX(0)' },
  },
  fundoRailMobile: {
    display: 'none',
    '@media (max-width: 680px)': {
      display: 'block',
      position: 'fixed',
      inset: '56px 0 0 0',
      backgroundColor: 'rgba(0, 0, 0, 0.35)',
      zIndex: 24,
    },
  },
  cabecalhoRail: {
    display: 'none',
  },
  cabecalhoRailColapsado: {
    display: 'none',
  },
  marca: {
    width: '34px',
    height: '34px',
    borderRadius: '8px',
    flexShrink: 0,
  },
  marcaTopo: {
    width: '36px',
    height: '36px',
    borderRadius: '8px',
    flexShrink: 0,
  },
  topoEsquerda: {
    display: 'flex',
    alignItems: 'center',
    gap: '12px',
    minWidth: '300px',
    '@media (max-width: 640px)': { minWidth: 'auto' },
    '@media (max-width: 560px)': {
      gap: '4px',
      '& .gs-logo, & .gs-marca-divisor': { display: 'none' },
    },
  },
  botoesTopoInicio: {
    display: 'flex',
    alignItems: 'center',
    gap: '4px',
  },
  marcaBloco: {
    display: 'flex',
    alignItems: 'center',
    gap: '8px',
  },
  marcaTexto: {
    display: 'flex',
    flexDirection: 'column',
    lineHeight: 1,
  },
  marcaNome: {
    fontFamily: '"Anta", "Roboto", sans-serif',
    fontSize: '20px',
    lineHeight: '20px',
    fontWeight: 700,
    color: designTokens.colorNeutralDark,
  },
  marcaSubtitulo: {
    fontSize: '12px',
    lineHeight: '14px',
    color: designTokens.colorNeutralMedium,
    textTransform: 'uppercase',
    whiteSpace: 'nowrap',
    '@media (max-width: 480px)': { display: 'none' },
  },
  botaoAlternarRail: {
    color: designTokens.colorRailInkMuted,
    minWidth: 'auto',
    flexShrink: 0,
  },
  navItem: {
    position: 'relative',
    width: '40px',
    height: '40px',
    marginLeft: '12px',
    borderRadius: '8px',
    color: designTokens.colorRailInkMuted,
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'center',
    textDecoration: 'none',
    transition: 'background-color 0.15s ease, color 0.15s ease',
    flexShrink: 0,
    // Fica acima da pílula verde (usePilulaRail), que corre por trás dos itens.
    zIndex: 1,
    '& .gs-rail-icone': { flexShrink: 0, transformOrigin: 'center' },
    '& .gs-rail-icone .f': { fill: 'currentColor', fillOpacity: 0, transition: 'fill-opacity 0.2s ease' },
  },
  navItemExpandido: {
    width: 'calc(100% - 16px)',
    marginLeft: '8px',
    justifyContent: 'flex-start',
    gap: '12px',
    padding: '0 12px',
    whiteSpace: 'nowrap',
  },
  navItemHover: {
    ':hover': {
      color: designTokens.colorRailInk,
      backgroundColor: 'color-mix(in srgb, var(--sst-color-primary) 10%, transparent)',
    },
  },
  // O fundo verde do item ativo é a pílula elástica (`pilulaRail` + usePilulaRail), que desliza de
  // um item para o outro — por isso o próprio item fica transparente.
  navItemActive: {
    color: designTokens.colorRailActiveInk,
    backgroundColor: 'transparent',
    fontWeight: 600,
    '& .gs-rail-icone .f': { fillOpacity: 0.2 },
  },
  pilulaRail: {
    position: 'absolute',
    top: 0,
    left: 0,
    width: '40px',
    height: '40px',
    borderRadius: '8px',
    backgroundColor: designTokens.colorRailActiveBackground,
    boxShadow: '0 1px 0 rgba(255, 255, 255, 0.12) inset, 0 4px 14px -6px rgba(22, 163, 74, 0.55)',
    zIndex: 0,
    opacity: 0,
    pointerEvents: 'none',
    transition: 'opacity 0.15s ease',
    willChange: 'transform, height',
  },
  // Rótulo de grupo ("Módulos", "Ferramentas") — só com o rail aberto; recolhido vira linha fina.
  grupoRail: {
    fontSize: '10px',
    fontWeight: 700,
    letterSpacing: '0.1em',
    textTransform: 'uppercase',
    color: designTokens.colorRailInkMuted,
    opacity: 0.6,
    padding: '10px 20px 2px',
    flexShrink: 0,
    whiteSpace: 'nowrap',
  },
  // SST IA: fundo verde clarinho (tokens --sst-acao-marca-*, já existentes) e um brilho que passa a
  // cada 4 s. Sem brilho com prefers-reduced-motion.
  itemIa: {
    overflow: 'hidden',
    color: 'var(--sst-acao-marca-tinta)',
    backgroundColor: 'var(--sst-acao-marca-wash)',
    fontWeight: 600,
    '& .gs-rail-icone .f': { fillOpacity: 0.2 },
    '::after': {
      content: '""',
      position: 'absolute',
      inset: 0,
      pointerEvents: 'none',
      backgroundImage: 'linear-gradient(110deg, transparent 30%, rgba(255, 255, 255, 0.7) 50%, transparent 70%)',
      transform: 'translateX(-120%)',
      animationName: {
        '0%': { transform: 'translateX(-120%)' },
        '27%': { transform: 'translateX(120%)' },
        '100%': { transform: 'translateX(120%)' },
      },
      animationDuration: '4s',
      animationIterationCount: 'infinite',
      animationTimingFunction: 'linear',
    },
    ':global([data-theme="dark"]) &::after': {
      backgroundImage: 'linear-gradient(110deg, transparent 30%, rgba(255, 255, 255, 0.12) 50%, transparent 70%)',
    },
    '@media (prefers-reduced-motion: reduce)': {
      '::after': { display: 'none' },
    },
  },
  itemIaInativo: {
    ':hover': {
      backgroundColor: 'color-mix(in srgb, var(--sst-acao-marca-tinta) 18%, transparent)',
    },
  },
  navRotulo: {
    fontSize: '15px',
    fontWeight: 500,
    flex: 1,
  },
  navSeparador: {
    width: '28px',
    borderTop: `1px solid ${designTokens.colorRailBorder}`,
    margin: '6px 0 6px 12px',
    flexShrink: 0,
  },
  railRodape: {
    marginTop: 'auto',
  },
  // Administração vem como botão sólido no rodapé, não mais um item de lista igual aos outros —
  // pedido do usuário (02/09) pra destacar como ação, não como mais um destino de navegação.
  itemAdministracaoBotao: {
    width: '100%',
    height: '48px',
    borderRadius: '8px',
    backgroundColor: designTokens.colorAdminButtonBackground,
    color: designTokens.colorAdminButtonInk,
    boxShadow: 'none',
    ':hover': {
      backgroundColor: designTokens.colorAdminButtonBackgroundHover,
      color: designTokens.colorAdminButtonInk,
    },
  },
  sinoAlertas: {
    position: 'relative',
  },
  sinoContador: {
    position: 'absolute',
    top: '-4px',
    right: '-4px',
  },
  divisorTopbar: {
    width: '1px',
    height: '26px',
    backgroundColor: designTokens.colorCardBorder,
    '@media (max-width: 560px)': { display: 'none' },
  },
  usuarioChip: {
    display: 'flex',
    alignItems: 'center',
    gap: '10px',
    backgroundColor: 'transparent',
    border: 'none',
    padding: '4px',
    borderRadius: '999px',
    cursor: 'pointer',
    ':hover': {
      backgroundColor: designTokens.colorNeutralLight,
    },
  },
  usuarioNome: {
    fontSize: '14px',
    fontWeight: 700,
    color: designTokens.colorNeutralDark,
    whiteSpace: 'nowrap',
    maxWidth: '240px',
    overflow: 'hidden',
    textOverflow: 'ellipsis',
  },
  usuarioResumo: {
    display: 'flex',
    flexDirection: 'column',
    alignItems: 'flex-end',
    gap: '1px',
    minWidth: 0,
    '@media (max-width: 560px)': { display: 'none' },
  },
  badgeModo: {
    '@media (max-width: 560px)': { display: 'none' },
  },
  acoesTopoCompactas: {
    display: 'none',
    alignItems: 'center',
    gap: '4px',
    '@media (max-width: 920px)': { display: 'flex' },
  },
  acoesMobileOcultas: {
    '@media (max-width: 560px)': { display: 'none' },
  },
  topoDireita: {
    display: 'flex',
    alignItems: 'center',
    gap: '12px',
    marginLeft: 'auto',
    minWidth: 0,
    '@media (max-width: 560px)': { gap: '4px' },
  },
  usuarioEmailTopo: {
    fontSize: '12px',
    lineHeight: '16px',
    color: designTokens.colorNeutralMedium,
    maxWidth: '260px',
    overflow: 'hidden',
    textOverflow: 'ellipsis',
    whiteSpace: 'nowrap',
  },
  usuarioAvatar: {
    width: '36px',
    height: '36px',
    borderRadius: '14px',
    flexShrink: 0,
    backgroundColor: '#00c853',
    border: 'none',
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'center',
    color: '#ffffff',
    fontWeight: 800,
  },
  usuarioAvatarMenu: {
    width: '74px',
    height: '74px',
    borderRadius: '50%',
    backgroundColor: '#7d87d4',
    border: 'none',
    color: '#ffffff',
    fontSize: '24px',
    fontWeight: 700,
  },
  usuarioAvatarImagem: {
    width: '100%',
    height: '100%',
    objectFit: 'cover',
    borderRadius: '50%',
  },
  fotoPerfilLinha: {
    display: 'flex',
    alignItems: 'center',
    gap: '14px',
    padding: '12px',
    marginBottom: '16px',
    backgroundColor: designTokens.colorNeutralLight,
    borderRadius: '6px',
  },
  fotoPerfilGrande: {
    width: '64px',
    height: '64px',
    borderRadius: '50%',
    flexShrink: 0,
    backgroundColor: '#7d87d4',
    color: '#ffffff',
    display: 'grid',
    placeItems: 'center',
    fontSize: '22px',
    fontWeight: 800,
    overflow: 'hidden',
  },
  fotoPerfilTexto: {
    display: 'grid',
    gap: '4px',
    minWidth: 0,
  },
  fotoPerfilAjuda: {
    color: designTokens.colorNeutralMedium,
    fontSize: '12px',
    lineHeight: '16px',
  },
  usuarioArea: {
    position: 'relative',
  },
  menuPerfil: {
    position: 'absolute',
    top: '42px',
    right: 0,
    width: '260px',
    backgroundColor: designTokens.colorSurface,
    border: `1px solid ${designTokens.colorCardBorder}`,
    borderRadius: '6px',
    boxShadow: '0 14px 30px rgba(0, 0, 0, 0.20)',
    zIndex: 20,
    overflow: 'hidden',
  },
  menuPerfilTopo: {
    display: 'flex',
    flexDirection: 'column',
    alignItems: 'center',
    padding: '18px 16px 14px',
    gap: '6px',
    textAlign: 'center',
  },
  menuNome: {
    fontSize: '15px',
    lineHeight: '20px',
    fontWeight: 700,
    color: designTokens.colorNeutralDark,
    maxWidth: '100%',
    overflow: 'hidden',
    textOverflow: 'ellipsis',
    whiteSpace: 'nowrap',
  },
  menuEmail: {
    fontSize: '12px',
    lineHeight: '16px',
    color: designTokens.colorNeutralMedium,
    maxWidth: '100%',
    overflow: 'hidden',
    textOverflow: 'ellipsis',
    whiteSpace: 'nowrap',
  },
  menuPerfilTipo: {
    fontSize: '12px',
    lineHeight: '16px',
    color: designTokens.colorNeutralMedium,
  },
  menuVersao: {
    marginTop: '4px',
    fontSize: '10px',
    lineHeight: '14px',
    color: designTokens.colorNeutralMedium,
  },
  menuItem: {
    width: '100%',
    height: '44px',
    border: 'none',
    borderTop: `1px solid ${designTokens.colorCardBorder}`,
    backgroundColor: 'transparent',
    color: designTokens.colorNeutralDark,
    font: 'inherit',
    cursor: 'pointer',
    textAlign: 'center',
    ':hover': {
      backgroundColor: designTokens.colorNeutralLight,
    },
  },
  menuItemSair: {
    color: '#d70000',
  },
  header: {
    gridRow: '1',
    gridColumn: '1 / -1',
    backgroundColor: designTokens.colorSurface,
    borderBottom: `1px solid ${designTokens.colorCardBorder}`,
    display: 'flex',
    alignItems: 'center',
    justifyContent: 'space-between',
    padding: '0 16px',
    gap: '16px',
    '@media (max-width: 560px)': { padding: '0 6px', gap: '4px' },
  },
  acoesTopo: {
    position: 'absolute',
    left: '50%',
    transform: 'translateX(-50%)',
    top: '8px',
    display: 'flex',
    alignItems: 'center',
    gap: '8px',
    height: '40px',
    padding: '4px',
    borderRadius: '12px',
    backgroundColor: 'color-mix(in srgb, var(--sst-color-page-background) 92%, #ffffff)',
    // Com o seletor de obra no grupo (28/10/2026), centralizado ele encostava nos itens da direita
    // em telas até ~1500px e cortava o selo "Sincronizado": abaixo disso, o grupo segue o fluxo.
    '@media (max-width: 1500px)': {
      position: 'static',
      transform: 'none',
      marginLeft: 'auto',
    },
    '@media (max-width: 920px)': {
      display: 'none',
    },
  },
  // Altura e pílula vêm do padrão de botão (size="small" = 34 px); aqui só o que é próprio do topo.
  botaoAcaoTopo: {
    fontWeight: 700,
  },
  botaoCriarTopo: {
    backgroundColor: '#16a34a',
    color: '#ffffff',
    fontWeight: 800,
    ':hover': {
      backgroundColor: '#15803d',
      color: '#ffffff',
    },
  },
  content: {
    gridRow: '2',
    gridColumn: '2',
    backgroundColor: designTokens.colorPageBackground,
    backgroundImage:
      'linear-gradient(var(--sst-grid-line) 1px, transparent 1px), linear-gradient(90deg, var(--sst-grid-line) 1px, transparent 1px)',
    backgroundSize: '80px 80px',
    overflowY: 'auto',
    padding: '16px',
    // Espaço livre no fim de toda tela para o botão SST IA nunca cobrir o último item (18/11/2026).
    paddingBottom: 'calc(88px + var(--sst-ia-rodape, 0px))',
    '@media (max-width: 680px)': { gridColumn: '1', padding: '12px', paddingBottom: 'calc(80px + var(--sst-ia-rodape, 0px))' },
  },
  cardGrid: {
    display: 'grid',
    gridTemplateColumns: 'repeat(auto-fill, minmax(280px, 1fr))',
    gap: '16px',
  },
  perfilSurface: {
    width: 'min(1080px, calc(100vw - 48px))',
    maxWidth: '1080px',
  },
  perfilGrid: {
    display: 'grid',
    gridTemplateColumns: 'minmax(360px, 1fr) minmax(320px, 1fr)',
    gap: '20px',
    marginTop: '16px',
  },
  perfilCard: {
    backgroundColor: designTokens.colorSurface,
    border: `1px solid ${designTokens.colorCardBorder}`,
    borderRadius: '6px',
    overflow: 'hidden',
  },
  perfilCardTitulo: {
    padding: '14px 16px',
    borderBottom: `1px solid ${designTokens.colorCardBorder}`,
    color: designTokens.colorPrimary,
    fontWeight: 800,
  },
  perfilCardCorpo: {
    padding: '16px',
  },
  perfilCampos: {
    display: 'grid',
    gap: '14px',
  },
  perfilRotulo: {
    display: 'grid',
    gap: '6px',
    fontSize: '12px',
    fontWeight: 700,
    color: designTokens.colorNeutralDark,
  },
  obrigatorio: {
    color: designTokens.colorPrimary,
  },
  biometriaTexto: {
    color: designTokens.colorNeutralMedium,
    marginBottom: '14px',
  },
  biometriaGrade: {
    display: 'grid',
    gridTemplateColumns: 'repeat(2, minmax(0, 1fr))',
    gap: '12px',
  },
  biometriaMetodo: {
    border: `1px solid ${designTokens.colorCardBorder}`,
    borderRadius: '6px',
    padding: '12px',
    display: 'grid',
    gap: '8px',
    backgroundColor: designTokens.colorNeutralLight,
  },
  biometriaMetodoTopo: {
    display: 'flex',
    alignItems: 'center',
    gap: '8px',
    fontWeight: 800,
    color: designTokens.colorNeutralDark,
  },
  biometriaStatus: {
    fontSize: '12px',
    lineHeight: '16px',
    color: designTokens.colorNeutralMedium,
  },
  empresasLista: {
    margin: 0,
    padding: 0,
    listStyle: 'none',
    display: 'grid',
    gap: '8px',
  },
});

interface ItemNav {
  rota: string;
  rotulo: string;
}

type IconeNav = ComponentType<SVGProps<SVGSVGElement>>;

// Item solto no topo, fora de qualquer módulo — Início (antes "Dashboard") não pertence a nenhum
// pilar. O Calendário voltou à sidebar (pedido do usuário, 04/10): o mini calendário saiu da tela
// inicial e a página completa /calendario é aberta direto por este item.
// Redesenho 27/11/2026: ícones próprios em grade 24×24 (IconesRail) e grupos "Módulos" e
// "Ferramentas" — mesmas cores de antes, muda só desenho, organização e movimento.
const itensAvulsos: Array<ItemNav & { icone: IconeNav }> = [
  { rota: '/', rotulo: 'Início', icone: IconeInicio },
];

// Reformulação de navegação (pedido do usuário, 02/09, réplica de mockup dark-mode): a gaveta
// expansível de cada módulo (Gestão de SST/Operação/Pessoas/Ocorrências) virou um item único e
// direto — os itens que antes ficavam dentro da gaveta viraram abas da página de destino (ver
// GestaoSstPage/OperacaoPage/PessoasPillarPage/OcorrenciasPage), e as abas que essas páginas de
// destino já tinham viram sub-abas. A sidebar fica só com os 5 módulos (4 pilares + Administração,
// fixa no rodapé) e o Dashboard solto no topo.
const itensPilares: Array<ItemNav & { icone: IconeNav }> = [
  { rota: '/gestao-sst', rotulo: 'Gestão de SST', icone: IconeGestaoSst },
  { rota: '/operacao', rotulo: 'Operação', icone: IconeCapacete },
  { rota: '/pessoas', rotulo: 'Pessoas', icone: IconePessoas },
  { rota: '/ocorrencias', rotulo: 'Ocorrências', icone: IconeOcorrencia },
  { rota: '/terceirizados', rotulo: 'Terceirizado', icone: IconeCracha },
  // Relatórios oculto da sidebar (pedido do usuário, 17/10) — rota /relatorios segue ativa no App.tsx.
];

// Grupo "Ferramentas": Calendário (e Câmeras, quando o perfil tem acesso — ver AppShell).
const itensFerramentas: Array<ItemNav & { icone: IconeNav }> = [
  { rota: '/calendario', rotulo: 'Calendário', icone: IconeCalendario },
  // Lista do aviso diário de itens a regularizar das obras da pessoa (11/12/2026).
  { rota: '/itens-a-regularizar', rotulo: 'Itens a regularizar', icone: IconeItensRegularizar },
];

// Administração fica fixa no rodapé do rail (mesmo padrão do mockup Hub Gênesis SST) — item único,
// não módulo: Obras/Controle de Acesso/Configurações/Trilha de Auditoria/Assinaturas são abas
// internas de AdministracaoPage em vez de destinos separados na sidebar (pedido do usuário, 01/09).
const itemAdministracao: ItemNav & { icone: IconeNav } = {
  rota: '/administracao',
  rotulo: 'Administração',
  icone: IconeAdministracao,
};

// Menu "Atalhos" (pedido do usuário, 24/09): substituiu o antigo "Criar" (PGR/APR/funcionário/
// ocorrência/treinamento) pelos atalhos do dia a dia de campo, nesta ordem. Mesmo menu na barra de
// ações (desktop) e na versão compacta de telas estreitas (abaixo de 920px, ver `acoesTopoCompactas`).
function MenuAtalhos({ botao }: { botao: ReactElement }) {
  const navigate = useNavigate();
  return (
    <Menu>
      <MenuTrigger disableButtonEnhancement>{botao}</MenuTrigger>
      <MenuPopover>
        <MenuList>
          <MenuItem icon={<ChatMultiple24Regular />} onClick={() => navigate('/operacao?secao=dds')}>
            DDS
          </MenuItem>
          <MenuItem icon={<ShieldCheckmark24Regular />} onClick={() => navigate('/operacao?secao=epi')}>
            EPI
          </MenuItem>
          <MenuItem icon={<HatGraduation24Regular />} onClick={() => navigate('/gestao-sst?secao=treinamentos')}>
            Treinamento
          </MenuItem>
          <MenuItem icon={<ClipboardTaskListLtr24Regular />} onClick={() => navigate('/operacao?secao=inspecoes')}>
            Inspeção
          </MenuItem>
          <MenuItem icon={<BriefcaseMedical24Regular />} onClick={() => navigate('/ocorrencias')}>
            Ocorrência
          </MenuItem>
        </MenuList>
      </MenuPopover>
    </Menu>
  );
}

function ItemRail({
  rota,
  rotulo,
  icone: Icone,
  expandido,
  destaque,
  ia,
  aoNavegar,
}: {
  rota: string;
  rotulo: string;
  icone: IconeNav;
  expandido: boolean;
  destaque?: boolean;
  /** SST IA: fundo verde clarinho e brilho suave (mockup 27/11/2026). */
  ia?: boolean;
  aoNavegar?: () => void;
}) {
  const estilos = useStyles();
  const location = useLocation();
  // Seção ativa no rail (melhoria 3 da proposta de navegação, 03/11/2026): telas de detalhe fora da
  // rota do módulo (/prevencao/inspecoes/:id, /acidentes/:id) também acendem o módulo dono, e o
  // módulo aberto mostra suas seções `?secao=` com a atual em destaque.
  const local = localizarNaNavegacao(location.pathname, location.search);
  const moduloAtual = local?.modulo.rota === rota ? local : null;
  const fecharGavetaMobile = () => {
    // Abaixo de 680px o rail é a gaveta mobile (ver `rail`/`fundoRailMobile`) — navegar deve
    // fechá-la, senão ela continua cobrindo a página seguinte até o usuário tocar no fundo.
    if (window.innerWidth <= 680) aoNavegar?.();
  };
  const link = (
    <NavLink
      to={rota}
      end={rota === '/'}
      aria-label={rotulo}
      onClick={fecharGavetaMobile}
      className={({ isActive }) => {
        const ativo = isActive || !!moduloAtual;
        return mergeClasses(
          estilos.navItem,
          expandido && estilos.navItemExpandido,
          !ativo && !ia && estilos.navItemHover,
          ia && estilos.itemIa,
          ia && !ativo && estilos.itemIaInativo,
          ativo && !destaque && estilos.navItemActive,
          destaque && estilos.itemAdministracaoBotao,
          // Classes globais lidas por usePilulaRail (posiciona o indicador verde no item ativo).
          ativo && CLASSE_ITEM_ATIVO,
          destaque && CLASSE_ITEM_DESTAQUE,
        );
      }}
    >
      <Icone />
      {expandido && <span className={estilos.navRotulo}>{rotulo}</span>}
    </NavLink>
  );
  if (expandido) {
    const secoes = moduloAtual?.modulo.secoes;
    if (!moduloAtual || !secoes) return link;
    return (
      <>
        {link}
        <SubitensRail
          secoes={secoes.map((secao) => ({ ...secao, rota: rotaDaSecao(moduloAtual.modulo, secao) }))}
          valorAtivo={moduloAtual.secao?.valor}
          rotuloModulo={rotulo}
          aoClicar={fecharGavetaMobile}
        />
      </>
    );
  }
  // Tooltip só é útil quando colapsado (ícone sem rótulo visível) — expandido já mostra o texto.
  // No módulo aberto ele diz também a seção ("Operação · DDS"), já que os subitens não cabem no ícone.
  const dica = moduloAtual?.secao ? `${rotulo} · ${moduloAtual.secao.rotulo}` : rotulo;
  return (
    <Tooltip content={dica} relationship="label" positioning="after">
      {link}
    </Tooltip>
  );
}

export function AppShell({ children }: { children: ReactNode }) {
  const estilos = useStyles();
  const localizacaoRail = useLocation();
  const navRailRef = useRef<HTMLElement>(null);
  const pilulaRef = useRef<HTMLDivElement>(null);
  const acessoCameras = useAcessoCameras();
  const { data: obrasAcessiveis = [] } = useObras();
  const location = useLocation();
  const navigate = useNavigate();
  const { carregando, dentroDoTeams, contexto } = useTeamsContext();
  const { usuario: usuarioLogado } = useUsuarioLogado();
  const { modo, alternarModo } = useThemeMode();
  const contaMsal = obterContaNavegadorAtiva();
  const nomeApi = usuarioLogado?.nome?.trim();
  const nomeTeams = contexto?.user?.displayName?.trim();
  const nomeMsal = contaMsal?.nome?.trim();
  const nomeUsuario =
    (nomeApi && nomeApi !== 'Usuário' ? nomeApi : null) ||
    nomeTeams ||
    nomeMsal ||
    nomeApi ||
    'Usuário';
  const emailUsuario =
    usuarioLogado?.email?.trim() ||
    contexto?.user?.userPrincipalName ||
    contexto?.user?.loginHint ||
    contaMsal?.email ||
    '';
  const identidadeUsuario = emailUsuario || nomeUsuario;
  const chaveFotoUsuario = `sst.fotoPerfil.${identidadeUsuario}`;
  const chaveNomeUsuario = `sst.nomePerfil.${identidadeUsuario}`;
  const [fotoPerfil, setFotoPerfil] = useState<string | null>(() => localStorage.getItem(chaveFotoUsuario));
  const [nomePerfil, setNomePerfil] = useState(() => {
    const salvo = localStorage.getItem(chaveNomeUsuario)?.trim();
    return salvo && salvo !== 'Usuário' ? salvo : nomeUsuario;
  });
  const [menuPerfilAberto, setMenuPerfilAberto] = useState(false);
  const [perfilAberto, setPerfilAberto] = useState(false);
  const [alertasAbertos, setAlertasAbertos] = useState<number | null>(null);
  const [railExpandido, setRailExpandido] = useState<boolean>(
    () => localStorage.getItem(CHAVE_RAIL_EXPANDIDO) === '1',
  );
  usePilulaRail(navRailRef, pilulaRef, [localizacaoRail.pathname, localizacaoRail.search, railExpandido]);
  const dataTopo = new Date().toLocaleDateString('pt-BR', {
    weekday: 'long',
    day: 'numeric',
    month: 'long',
    year: 'numeric',
  });

  useEffect(() => {
    localStorage.setItem(CHAVE_RAIL_EXPANDIDO, railExpandido ? '1' : '0');
  }, [railExpandido]);

  useEffect(() => {
    setFotoPerfil(localStorage.getItem(chaveFotoUsuario));
    const salvo = localStorage.getItem(chaveNomeUsuario)?.trim();
    setNomePerfil(salvo && salvo !== 'Usuário' ? salvo : nomeUsuario);
  }, [chaveFotoUsuario, chaveNomeUsuario, nomeUsuario]);

  const iniciaisPerfil = obterIniciais(nomePerfil);
  const { dispatchToast } = useToastController(ID_TOASTER_GLOBAL);

  function avisarErroFoto(mensagem: string) {
    dispatchToast(
      <Toast>
        <ToastTitle>{mensagem}</ToastTitle>
      </Toast>,
      { intent: 'error', timeout: 5000 },
    );
  }

  function selecionarFotoPerfil(evento: React.ChangeEvent<HTMLInputElement>) {
    const arquivo = evento.target.files?.[0];
    evento.target.value = '';
    if (!arquivo || !arquivo.type.startsWith('image/')) return;
    if (arquivo.size > TAMANHO_MAXIMO_FOTO_PERFIL_BYTES) {
      avisarErroFoto('Imagem muito grande (máximo 8 MB). Escolha outra foto.');
      return;
    }
    const leitor = new FileReader();
    leitor.onload = () => {
      const fotoOriginal = typeof leitor.result === 'string' ? leitor.result : null;
      if (!fotoOriginal) return;
      redimensionarFotoPerfil(fotoOriginal, DIMENSAO_MAXIMA_FOTO_PERFIL)
        .then((foto) => {
          try {
            localStorage.setItem(chaveFotoUsuario, foto);
            setFotoPerfil(foto);
          } catch {
            avisarErroFoto('Não foi possível salvar a foto neste dispositivo (armazenamento cheio).');
          }
        })
        .catch(() => avisarErroFoto('Não foi possível processar essa imagem.'));
    };
    leitor.onerror = () => avisarErroFoto('Não foi possível ler o arquivo selecionado.');
    leitor.readAsDataURL(arquivo);
  }

  function abrirMeuPerfil() {
    setMenuPerfilAberto(false);
    setPerfilAberto(true);
  }

  function salvarMeuPerfil() {
    localStorage.setItem(chaveNomeUsuario, nomePerfil.trim() || nomeUsuario);
    setNomePerfil(nomePerfil.trim() || nomeUsuario);
    setPerfilAberto(false);
  }

  function abrirAtualizacoes() {
    setMenuPerfilAberto(false);
    navigate('/administracao?aba=novidades');
  }

  useEffect(() => {
    let cancelado = false;
    api.alertas
      .listar({ status: StatusAlerta.Aberto })
      .then((lista) => {
        if (!cancelado) setAlertasAbertos(lista.length);
      })
      .catch(() => {
        if (!cancelado) setAlertasAbertos(null);
      });
    return () => {
      cancelado = true;
    };
  }, [location.pathname]);

  // Pop-up de novidades da versão (requisito do usuário, 18/09) — busca uma única vez, ao montar o
  // shell autenticado, e só mostra se o backend confirmar que há algo ainda não visto por este
  // usuário (204 sem corpo quando não há pendência, ver ObterNovidadePendenteQuery).
  const [novidadePendente, setNovidadePendente] = useState<NovidadeVersao | null>(null);
  // O pop-up de funcionário novo só entra depois que o de novidades saiu de cena (resolvido = não
  // havia novidade, a busca falhou ou o usuário fechou).
  const [novidadesResolvidas, setNovidadesResolvidas] = useState(false);
  useEffect(() => {
    if (carregando) return;
    let cancelado = false;
    api.novidades
      .obterPendente()
      .then((novidade) => {
        if (cancelado) return;
        if (novidade) setNovidadePendente(novidade);
        else setNovidadesResolvidas(true);
      })
      .catch(() => {
        // Falha ao buscar novidades não deve incomodar o usuário — mesmo princípio de "nice to
        // have" já aplicado a outras integrações opcionais do AppShell.
        if (!cancelado) setNovidadesResolvidas(true);
      });
    return () => {
      cancelado = true;
    };
  }, [carregando]);

  function fecharNovidades() {
    if (!novidadePendente) return;
    const id = novidadePendente.id;
    setNovidadePendente(null);
    setNovidadesResolvidas(true);
    api.novidades.marcarVisto(id).catch(() => {
      // Idem: se a marcação falhar, o pop-up pode reaparecer no próximo login — inofensivo.
    });
  }

  // Pop-up "Funcionário novo" (especificação 21/10/2026): o servidor só devolve planos para Técnico de
  // Segurança e Administrador. Reaparece enquanto houver passo pendente, no máximo uma vez por dia por
  // funcionário — o "visto hoje" fica neste navegador (conveniência de quem vê, não dado do sistema).
  const [planosIntegracao, setPlanosIntegracao] = useState<PlanoIntegracao[]>([]);
  useEffect(() => {
    if (!novidadesResolvidas) return;
    let cancelado = false;
    api.planosIntegracao
      .pendentes()
      .then((planos) => {
        if (cancelado) return;
        const vistos = lerPlanosVistosHoje();
        setPlanosIntegracao(planos.filter((p) => !vistos.includes(p.id)));
      })
      .catch(() => {
        // Opcional como as novidades: sem o pop-up, o técnico ainda tem o alerta e o aviso no Teams.
      });
    return () => {
      cancelado = true;
    };
  }, [novidadesResolvidas]);

  function fecharPlanosIntegracao() {
    marcarPlanosVistosHoje(planosIntegracao.map((p) => p.id));
    setPlanosIntegracao([]);
  }

  // Pop-up de pendências automáticas por obra (03/11): recadastro facial e digitais. Vem depois das
  // Novidades e um tipo por vez. "Toda vez que entrar" volta a cada abertura do sistema; "1 vez por
  // dia" guarda o dia neste navegador. Abrir um cadastro tira o pop-up de cena até a próxima entrada.
  const [pendencias, setPendencias] = useState<PendenciaAutomatica[]>([]);
  useEffect(() => {
    if (!novidadesResolvidas) return;
    let cancelado = false;
    api.pendenciasAutomaticas
      .listar()
      .then((lista) => {
        if (cancelado) return;
        const vistos = lerPendenciasVistasHoje();
        setPendencias(
          lista.filter(
            (p) => p.configuracao.frequencia !== FrequenciaPendenciaAutomatica.UmaVezPorDia || !vistos.includes(p.configuracao.tipo),
          ),
        );
      })
      .catch(() => {
        // Opcional como os demais pop-ups: a pendência continua visível no perfil de cada funcionário.
      });
    return () => {
      cancelado = true;
    };
  }, [novidadesResolvidas]);

  // Pop-up "Material recebido para confirmar": vem depois das pendências de biometria. A lista já chega filtrada pelas
  // obras do usuário (técnico) ou só com o que está parado há 2 dias ou mais (administração). Falha não bloqueia o uso.
  const [materiaisParaConfirmar, setMateriaisParaConfirmar] = useState<ConfirmacoesMaterial | null>(null);
  useEffect(() => {
    if (!novidadesResolvidas) return;
    let cancelado = false;
    confirmacaoMaterial
      .listar()
      .then((lista) => {
        if (!cancelado && lista.obras.some((o) => o.itens.length > 0)) setMateriaisParaConfirmar(lista);
      })
      .catch(() => {
        // Opcional como os demais pop-ups: o material continua pendente e aparece de novo na próxima entrada.
      });
    return () => {
      cancelado = true;
    };
  }, [novidadesResolvidas]);

  function fecharPendenciaAtual() {
    const atual = pendencias[0];
    if (!atual) return;
    marcarPendenciaVistaHoje(atual.configuracao.tipo);
    setPendencias((lista) => lista.slice(1));
  }

  function abrirCadastroPendencia() {
    const atual = pendencias[0];
    if (atual) marcarPendenciaVistaHoje(atual.configuracao.tipo);
    setPendencias([]);
  }

  return (
    <div className={mergeClasses(estilos.root, railExpandido ? estilos.rootExpandido : estilos.rootColapsado)}>
      {railExpandido && (
        <div
          className={estilos.fundoRailMobile}
          onClick={() => setRailExpandido(false)}
          aria-hidden="true"
        />
      )}
      <nav
        ref={navRailRef}
        className={mergeClasses(estilos.rail, railExpandido && estilos.railAberto)}
        aria-label="Navegação principal"
      >
        <div ref={pilulaRef} className={estilos.pilulaRail} aria-hidden="true" />
        {itensAvulsos.map((item) => (
          <ItemRail key={item.rota} {...item} expandido={railExpandido} aoNavegar={() => setRailExpandido(false)} />
        ))}
        {railExpandido ? (
          <div className={estilos.grupoRail}>Módulos</div>
        ) : (
          <div className={estilos.navSeparador} />
        )}
        {itensPilares.map((item) => (
          <ItemRail key={item.rota} {...item} expandido={railExpandido} aoNavegar={() => setRailExpandido(false)} />
        ))}
        {railExpandido ? (
          <div className={estilos.grupoRail}>Ferramentas</div>
        ) : (
          <div className={estilos.navSeparador} />
        )}
        {itensFerramentas.map((item) => (
          <ItemRail key={item.rota} {...item} expandido={railExpandido} aoNavegar={() => setRailExpandido(false)} />
        ))}
        {acessoCameras && (
          <ItemRail
            rota="/cameras"
            rotulo="Câmeras"
            icone={IconeCamera}
            expandido={railExpandido}
            aoNavegar={() => setRailExpandido(false)}
          />
        )}
        <div className={estilos.railRodape}>
          <ItemRail
            rota="/suporte-ia"
            rotulo="SST IA"
            icone={IconeIaBrilho}
            ia
            expandido={railExpandido}
            aoNavegar={() => setRailExpandido(false)}
          />
          <ItemRail {...itemAdministracao} expandido={railExpandido} destaque aoNavegar={() => setRailExpandido(false)} />
        </div>
      </nav>

      <header className={estilos.header}>
        <div className={estilos.topoEsquerda}>
          <div className={estilos.botoesTopoInicio}>
            <Button
              appearance="subtle"
              className={estilos.botaoAlternarRail}
              icon={railExpandido ? <ChevronLeft24Regular /> : <ChevronRight24Regular />}
              aria-label={railExpandido ? 'Recolher menu lateral' : 'Expandir menu lateral'}
              title={railExpandido ? 'Recolher menu lateral' : 'Expandir menu lateral'}
              onClick={() => setRailExpandido((atual) => !atual)}
            />
          </div>
          <NavLink to="/" end className="gs-marca-link" aria-label="AAHBRANT · G-SST — ir para o Início">
            <LogoAahbrant altura={30} />
            <span className="gs-marca-divisor" aria-hidden />
            <span className={estilos.marcaTexto}>
              <span className={estilos.marcaNome}>G-SST</span>
              <span className={estilos.marcaSubtitulo}>AAHBRANT · SST</span>
            </span>
          </NavLink>
        </div>

        <div className={estilos.acoesTopo} aria-label="Ações globais">
          <MenuAtalhos
            botao={
              <Button className={estilos.botaoCriarTopo} appearance="primary" size="small" icon={<Add24Regular />}>
                Atalhos
              </Button>
            }
          />
          <SyncStatusBadge />
        </div>

        <div className={estilos.topoDireita}>
          <div className={estilos.acoesTopoCompactas} aria-label="Ações globais (compacto)">
            <SyncStatusBadge />
            <MenuAtalhos
              botao={
                <Button
                  className={estilos.botaoAcaoTopo}
                  appearance="primary"
                  size="small"
                  icon={<Add24Regular />}
                  aria-label="Atalhos"
                  title="Atalhos"
                />
              }
            />
          </div>
          {!carregando && (
            <Badge className={estilos.badgeModo} color={dentroDoTeams ? 'success' : 'informative'} appearance="tint">
              {dentroDoTeams ? 'Executando no Teams' : 'Modo standalone (dev)'}
            </Badge>
          )}
          <Button
            className={estilos.acoesMobileOcultas}
            appearance="subtle"
            icon={modo === 'dark' ? <WeatherSunny24Regular /> : <WeatherMoon24Regular />}
            aria-label={modo === 'dark' ? 'Mudar para modo claro' : 'Mudar para modo escuro'}
            title={modo === 'dark' ? 'Modo claro' : 'Modo escuro'}
            onClick={alternarModo}
          />
          {/* Sininho fica visível também no celular (pedido do usuário, 19/10/2026): é o único caminho para Alertas. */}
          <div className={estilos.sinoAlertas}>
            <Button
              appearance="subtle"
              // Balança uma vez quando o número de alertas muda (chegou aviso novo) — Microanimações, 10/12/2026.
              icon={<span key={alertasAbertos ?? 0} className={alertasAbertos ? 'sst-sino-balanca' : undefined} style={{ display: 'inline-flex' }}><Alert24Regular /></span>}
              aria-label="Alertas"
              title="Alertas"
              onClick={() => navigate('/alertas')}
            />
            {!!alertasAbertos && (
              <Badge className={estilos.sinoContador} color="danger" size="small" shape="circular">
                {alertasAbertos > 99 ? '99+' : alertasAbertos}
              </Badge>
            )}
          </div>
          <div className={estilos.divisorTopbar} />
          <div className={estilos.usuarioArea}>
            <button
              className={estilos.usuarioChip}
              title="Abrir menu do usuário"
              aria-label={`Abrir menu do usuário de ${nomePerfil}`}
              aria-expanded={menuPerfilAberto}
              onClick={() => setMenuPerfilAberto((aberto) => !aberto)}
            >
              <div className={estilos.usuarioResumo}>
                <Text className={estilos.usuarioNome}>{nomePerfil}</Text>
                <span className={estilos.usuarioEmailTopo}>{dataTopo}</span>
              </div>
              <div className={estilos.usuarioAvatar}>
                {fotoPerfil ? (
                  <img src={fotoPerfil} alt="" className={estilos.usuarioAvatarImagem} />
                ) : (
                  <span>{iniciaisPerfil}</span>
                )}
              </div>
            </button>
            {menuPerfilAberto && (
              <div className={estilos.menuPerfil} role="menu">
                <div className={estilos.menuPerfilTopo}>
                  <div className={mergeClasses(estilos.usuarioAvatar, estilos.usuarioAvatarMenu)}>
                    {fotoPerfil ? (
                      <img src={fotoPerfil} alt="" className={estilos.usuarioAvatarImagem} />
                    ) : (
                      <span>{iniciaisPerfil}</span>
                    )}
                  </div>
                  <div className={estilos.menuNome}>{nomePerfil}</div>
                  <div className={estilos.menuEmail}>{emailUsuario || 'Conta Microsoft'}</div>
                  <div className={estilos.menuPerfilTipo}>Personalizado</div>
                  <div className={estilos.menuVersao}>VERSÃO: {VERSAO_APP}</div>
                </div>
                <button className={estilos.menuItem} type="button" role="menuitem" onClick={abrirMeuPerfil}>
                  Meu perfil
                </button>
                <button className={estilos.menuItem} type="button" role="menuitem" onClick={abrirAtualizacoes}>
                  Novidades da versão
                </button>
              </div>
            )}
          </div>
        </div>
      </header>

      <Dialog open={perfilAberto} onOpenChange={(_, data) => setPerfilAberto(data.open)}>
        <DialogSurface className={estilos.perfilSurface}>
          <DialogBody>
            <DialogTitle>Meu perfil</DialogTitle>
            <div className={estilos.perfilGrid}>
              <section className={estilos.perfilCard}>
                <div className={estilos.perfilCardTitulo}>Informações do usuário</div>
                <div className={estilos.perfilCardCorpo}>
                  <div className={estilos.fotoPerfilLinha}>
                    <div className={estilos.fotoPerfilGrande}>
                      {fotoPerfil ? (
                        <img src={fotoPerfil} alt="Foto do perfil" className={estilos.usuarioAvatarImagem} />
                      ) : (
                        <span>{iniciaisPerfil}</span>
                      )}
                    </div>
                    <div className={estilos.fotoPerfilTexto}>
                      <Text weight="semibold">Foto do perfil</Text>
                      <span className={estilos.fotoPerfilAjuda}>Usada no menu do usuário deste navegador.</span>
                      <Button
                        appearance="secondary"
                        icon={<Camera20Regular />}
                        onClick={() => document.getElementById('upload-foto-perfil')?.click()}
                      >
                        Alterar foto
                      </Button>
                    </div>
                  </div>
                  <div className={estilos.perfilCampos}>
                    <label className={estilos.perfilRotulo}>
                      <span>Nome <span className={estilos.obrigatorio}>*</span></span>
                      <Input value={nomePerfil} onChange={(_, data) => setNomePerfil(data.value)} />
                    </label>
                    <label className={estilos.perfilRotulo}>
                      <span>E-mail de acesso <span className={estilos.obrigatorio}>*</span></span>
                      <Input value={emailUsuario || 'Conta Microsoft'} disabled />
                    </label>
                  </div>
                  <input
                    id="upload-foto-perfil"
                    type="file"
                    accept="image/png,image/jpeg,image/webp"
                    hidden
                    onChange={selecionarFotoPerfil}
                  />
                </div>
              </section>

              <div style={{ display: 'grid', gap: 20, alignContent: 'start' }}>
                <section className={estilos.perfilCard}>
                  <div className={estilos.perfilCardTitulo}>Minha assinatura biométrica</div>
                  <div className={estilos.perfilCardCorpo}>
                    <Text size={200} className={estilos.biometriaTexto}>
                      Cada usuário assina documentos com a própria biometria cadastrada na ficha do trabalhador:
                      reconhecimento facial ou digital do indicador.
                    </Text>
                    <div className={estilos.biometriaGrade}>
                      <div className={estilos.biometriaMetodo}>
                        <div className={estilos.biometriaMetodoTopo}>
                          <PersonAvailable24Regular />
                          <span>Facial</span>
                        </div>
                        <div className={estilos.biometriaStatus}>Vinculada ao perfil do trabalhador.</div>
                      </div>
                      <div className={estilos.biometriaMetodo}>
                        <div className={estilos.biometriaMetodoTopo}>
                          <Fingerprint24Regular />
                          <span>Indicador</span>
                        </div>
                        <div className={estilos.biometriaStatus}>Vinculada ao perfil do trabalhador.</div>
                      </div>
                    </div>
                  </div>
                </section>

                <section className={estilos.perfilCard}>
                  <div className={estilos.perfilCardTitulo}>Obras que tenho acesso</div>
                  <div className={estilos.perfilCardCorpo}>
                    {obrasAcessiveis.length === 0 ? (
                      <Text size={200} className={estilos.biometriaStatus}>Nenhuma obra vinculada no momento.</Text>
                    ) : (
                      <ul className={estilos.empresasLista}>
                        {obrasAcessiveis.map((obra: Obra) => (
                          <li key={obra.id}>{obra.nome}</li>
                        ))}
                      </ul>
                    )}
                  </div>
                </section>
              </div>
            </div>
          </DialogBody>
          <DialogActions>
            <Button appearance="secondary" onClick={() => setPerfilAberto(false)}>Cancelar</Button>
            <Button appearance="primary" icon={<Checkmark20Regular />} onClick={salvarMeuPerfil}>Salvar</Button>
          </DialogActions>
        </DialogSurface>
      </Dialog>

      {novidadePendente && (
        <NovidadesModal
          novidade={novidadePendente}
          nomeUsuario={novidadePendente.nomeUsuario || nomePerfil}
          aberto={Boolean(novidadePendente)}
          aoFechar={fecharNovidades}
        />
      )}

      {!novidadePendente && planosIntegracao.length > 0 && (
        <FuncionarioNovoModal planos={planosIntegracao} aoFechar={fecharPlanosIntegracao} />
      )}

      {!novidadePendente && planosIntegracao.length === 0 && pendencias.length > 0 && (
        <PendenciasAutomaticasModal
          key={pendencias[0].configuracao.tipo}
          pendencia={pendencias[0]}
          aoFechar={fecharPendenciaAtual}
          aoAbrirCadastro={abrirCadastroPendencia}
        />
      )}

      {!novidadePendente && planosIntegracao.length === 0 && pendencias.length === 0 && materiaisParaConfirmar && (
        <MaterialRecebidoModal dados={materiaisParaConfirmar} aoFechar={() => setMateriaisParaConfirmar(null)} />
      )}

      <main className={estilos.content}>
        {(acessoCameras || !location.pathname.startsWith('/cameras/')) && <TrilhaNavegacao />}
        {children}
      </main>
      <BotaoSstIa menuMobileAberto={railExpandido} />
      <Toaster toasterId={ID_TOASTER_GLOBAL} />
      <AvisoErroModal />
    </div>
  );
}

export function CardGrid({ children }: { children: ReactNode }) {
  const estilos = useStyles();
  return <div className={estilos.cardGrid}>{children}</div>;
}

const CHAVE_PLANOS_VISTOS = 'sst.planosIntegracao.vistos';

function hojeLocal() {
  const d = new Date();
  return `${d.getFullYear()}-${d.getMonth() + 1}-${d.getDate()}`;
}

function lerPlanosVistosHoje(): string[] {
  try {
    const salvo = JSON.parse(localStorage.getItem(CHAVE_PLANOS_VISTOS) ?? 'null') as { dia?: string; ids?: string[] } | null;
    return salvo?.dia === hojeLocal() && Array.isArray(salvo.ids) ? salvo.ids : [];
  } catch {
    return [];
  }
}

function marcarPlanosVistosHoje(ids: string[]) {
  try {
    const atuais = lerPlanosVistosHoje();
    localStorage.setItem(CHAVE_PLANOS_VISTOS, JSON.stringify({ dia: hojeLocal(), ids: [...new Set([...atuais, ...ids])] }));
  } catch {
    // Sem armazenamento (janela anônima, Teams com dados bloqueados): o pop-up volta na próxima abertura.
  }
}

const CHAVE_PENDENCIAS_VISTAS = 'sst.pendenciasAutomaticas.vistas';

function lerPendenciasVistasHoje(): number[] {
  try {
    const salvo = JSON.parse(localStorage.getItem(CHAVE_PENDENCIAS_VISTAS) ?? 'null') as { dia?: string; tipos?: number[] } | null;
    return salvo?.dia === hojeLocal() && Array.isArray(salvo.tipos) ? salvo.tipos : [];
  } catch {
    return [];
  }
}

function marcarPendenciaVistaHoje(tipo: number) {
  try {
    const atuais = lerPendenciasVistasHoje();
    localStorage.setItem(CHAVE_PENDENCIAS_VISTAS, JSON.stringify({ dia: hojeLocal(), tipos: [...new Set([...atuais, tipo])] }));
  } catch {
    // Sem armazenamento: o pop-up volta na próxima abertura, o que só é mais insistente.
  }
}

function obterIniciais(nome: string) {
  const partes = nome.trim().split(/\s+/).filter(Boolean);
  if (partes.length === 0) return 'US';
  const primeira = partes[0]?.[0] ?? '';
  const segunda = partes.length > 1 ? partes[partes.length - 1]?.[0] ?? '' : partes[0]?.[1] ?? '';
  return `${primeira}${segunda}`.toUpperCase();
}
