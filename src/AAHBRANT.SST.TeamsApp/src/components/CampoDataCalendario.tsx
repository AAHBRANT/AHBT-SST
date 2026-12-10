import { Input, type InputProps } from '@fluentui/react-components';

interface Props extends Omit<InputProps, 'value' | 'onChange' | 'type'> {
  /** Data em ISO (yyyy-MM-dd) ou ''. */
  value: string;
  onChange: (iso: string) => void;
}

// Data escolhida no mini calendário, sem digitar (pedido do usuário, 10/12/2026): clicar em qualquer ponto do
// campo abre o calendário do navegador. Para datas digitadas de cabeça (nascimento, admissão), use CampoData.
export function CampoDataCalendario({ value, onChange, ...resto }: Props) {
  return (
    <Input
      {...resto}
      type="date"
      value={value}
      onClick={(e) => {
        const el = e.currentTarget.querySelector('input') ?? (e.target as HTMLInputElement);
        try {
          (el as HTMLInputElement).showPicker?.();
        } catch {
          /* navegador sem showPicker: o ícone de calendário continua funcionando */
        }
      }}
      onChange={(_, d) => onChange(d.value)}
      style={{ cursor: 'pointer', ...resto.style }}
    />
  );
}
