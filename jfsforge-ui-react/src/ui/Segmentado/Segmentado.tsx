import styles from "./Segmentado.module.css";

export type OpcaoDoSegmentado<T extends string> = { valor: T; rotulo: string; recomendada?: boolean };

type Props<T extends string> = {
  opcoes: OpcaoDoSegmentado<T>[];
  valor: T;
  aoMudar: (valor: T) => void;
  rotuloAcessivel: string;
};

/** Escolha entre poucas opções, todas visíveis (até ~4). Para mais opções, use uma lista. */
export function Segmentado<T extends string>(props: Props<T>) {
  return (
    <div className={styles.segmentado} role="radiogroup" aria-label={props.rotuloAcessivel}>
      {props.opcoes.map((opcao) => (
        <button
          key={opcao.valor}
          type="button"
          role="radio"
          aria-checked={props.valor === opcao.valor}
          className={`${styles.segmento} ${props.valor === opcao.valor ? styles.ativo : ""}`}
          onClick={() => props.aoMudar(opcao.valor)}
        >
          {opcao.rotulo}
          {opcao.recomendada && <span className={styles.selo}>recomendado</span>}
        </button>
      ))}
    </div>
  );
}
