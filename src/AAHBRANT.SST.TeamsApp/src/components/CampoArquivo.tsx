import { useRef, useState } from 'react';
import { makeStyles, mergeClasses, tokens } from '@fluentui/react-components';
import { ArrowUpload24Regular, Dismiss20Regular, DocumentCheckmark24Regular } from '@fluentui/react-icons';
import { Button, Field } from '@ui';

const LIMITE = 20 * 1024 * 1024;
const EXTENSOES = ['.pdf', '.jpg', '.jpeg', '.png', '.docx', '.xlsx'];

const useStyles = makeStyles({
  caixa: {
    display: 'flex', alignItems: 'center', gap: '14px', width: '100%', boxSizing: 'border-box', padding: '14px 16px',
    borderRadius: tokens.borderRadiusLarge, border: `1.5px dashed ${tokens.colorNeutralStroke1}`,
    backgroundColor: tokens.colorNeutralBackground2, color: tokens.colorNeutralForeground1,
  },
  area: {
    font: 'inherit', textAlign: 'left', cursor: 'pointer',
    ':hover': { border: `1.5px dashed ${tokens.colorBrandStroke1}` },
    ':focus-visible': { outline: `2px solid ${tokens.colorBrandStroke1}`, outlineOffset: '2px' },
  },
  arrastando: { border: `1.5px dashed ${tokens.colorBrandStroke1}`, backgroundColor: tokens.colorBrandBackground2 },
  escolhido: { border: `1.5px solid ${tokens.colorNeutralStroke1}`, backgroundColor: tokens.colorNeutralBackground1 },
  icone: { display: 'flex', color: tokens.colorBrandForeground1, flexShrink: 0 },
  texto: { display: 'flex', flexDirection: 'column', gap: '2px', minWidth: 0, flex: 1 },
  titulo: { fontWeight: tokens.fontWeightSemibold, overflowWrap: 'anywhere' },
  detalhe: { fontSize: tokens.fontSizeBase200, color: tokens.colorNeutralForeground3 },
});

const tamanho = (b: number) => (b < 1024 * 1024 ? `${Math.max(1, Math.round(b / 1024))} KB` : `${(b / 1024 / 1024).toFixed(1).replace('.', ',')} MB`);

// Anexo único de formulário: arrastar ou clicar, no visual do sistema. O servidor confere o conteúdo de novo.
export function CampoArquivo({ rotulo, arquivo, nomeAtual, aoMudar, soExcel = false }: {
  rotulo: string; arquivo: File | null; nomeAtual?: string; aoMudar: (arquivo: File | null) => void; soExcel?: boolean;
}) {
  const s = useStyles();
  const limite = soExcel ? 5 * 1024 * 1024 : LIMITE;
  const extensoes = soExcel ? ['.xlsx'] : EXTENSOES;
  const entrada = useRef<HTMLInputElement>(null);
  const [arrastando, setArrastando] = useState(false);
  const [erro, setErro] = useState<string | null>(null);

  function escolher(f: File | undefined) {
    if (!f) return;
    if (!extensoes.some((e) => f.name.toLowerCase().endsWith(e))) { setErro(soExcel ? 'Use a planilha em Excel (.xlsx).' : 'Use PDF, JPG, PNG, Word (.docx) ou Excel (.xlsx).'); return; }
    if (f.size > limite) { setErro(`O arquivo passa de ${limite / 1024 / 1024} MB.`); return; }
    if (f.size === 0) { setErro('O arquivo está vazio.'); return; }
    setErro(null);
    aoMudar(f);
  }

  return (
    <Field label={rotulo} validationState={erro ? 'error' : 'none'} validationMessage={erro ?? undefined}>
      <div>
        <input ref={entrada} type="file" hidden accept={extensoes.join(',')} onChange={(e) => { escolher(e.target.files?.[0]); e.target.value = ''; }} />
        {arquivo ? (
          <div className={mergeClasses(s.caixa, s.escolhido)}>
            <span className={s.icone}><DocumentCheckmark24Regular /></span>
            <span className={s.texto}>
              <span className={s.titulo}>{arquivo.name}</span>
              <span className={s.detalhe}>{tamanho(arquivo.size)} · será enviado ao salvar</span>
            </span>
            <Button size="small" onClick={() => entrada.current?.click()}>Trocar</Button>
            <Button size="small" appearance="subtle" icon={<Dismiss20Regular />} aria-label="Remover arquivo escolhido" onClick={() => aoMudar(null)} />
          </div>
        ) : (
          <button
            type="button"
            className={mergeClasses(s.caixa, s.area, arrastando && s.arrastando)}
            aria-label={`${rotulo}: escolher arquivo`}
            onClick={() => entrada.current?.click()}
            onDragOver={(e) => { e.preventDefault(); setArrastando(true); }}
            onDragLeave={() => setArrastando(false)}
            onDrop={(e) => { e.preventDefault(); setArrastando(false); escolher(e.dataTransfer.files?.[0]); }}
          >
            <span className={s.icone}><ArrowUpload24Regular /></span>
            <span className={s.texto}>
              <span className={s.titulo}>{nomeAtual || 'Arraste o arquivo ou clique para escolher'}</span>
              <span className={s.detalhe}>{nomeAtual ? 'Arquivo salvo. Clique ou arraste outro para substituir.' : (soExcel ? 'Excel (.xlsx), até 5 MB' : 'PDF, imagem, Word ou Excel, até 20 MB')}</span>
            </span>
          </button>
        )}
      </div>
    </Field>
  );
}
