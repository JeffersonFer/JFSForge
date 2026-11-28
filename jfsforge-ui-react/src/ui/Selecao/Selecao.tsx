import styles from "./Selecao.module.css";

export type OpcaoDaSelecao<T extends string | number> = { valor: T; rotulo: string };

type Props<T extends string | number> = {
  opcoes: OpcaoDaSelecao<T>[];
  valor: T;
  aoMudar: (valor: T) => void;
  id?: string;
  rotuloAcessivel?: string;
  invalida?: boolean;
};

/** Lista suspensa (dropdown) para escolher entre muitas opções. Para poucas (até ~4), prefira o Segmentado. */
export function Selecao<T extends string | number>(props: Props<T>) {
  return (
    <span className={`${styles.selecao} ${props.invalida ? styles.invalida : ""}`}>
      <select
        id={props.id}
        aria-label={props.rotuloAcessivel}
        value={String(props.valor)}
        onChange={(evento) => {
          const escolhida = props.opcoes.find((opcao) => String(opcao.valor) === evento.target.value);
          if (escolhida) props.aoMudar(escolhida.valor);
        }}
      >
        {props.opcoes.map((opcao) => (
          <option key={String(opcao.valor)} value={String(opcao.valor)}>{opcao.rotulo}</option>
        ))}
      </select>
      <span className={styles.seta} aria-hidden>▾</span>
    </span>
  );
}
