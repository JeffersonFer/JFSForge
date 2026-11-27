import styles from "./Abas.module.css";

export type Aba<T extends string> = { valor: T; rotulo: string };

/** Abas sublinhadas para alternar o conteúdo logo abaixo (ex.: linha 14 / 19). */
export function Abas<T extends string>(props: { abas: Aba<T>[]; atual: T; aoEscolher: (valor: T) => void; rotuloAcessivel: string }) {
  return (
    <div className={styles.abas} role="tablist" aria-label={props.rotuloAcessivel}>
      {props.abas.map((aba) => (
        <button
          key={aba.valor}
          type="button"
          role="tab"
          aria-selected={props.atual === aba.valor}
          className={`${styles.aba} ${props.atual === aba.valor ? styles.ativa : ""}`}
          onClick={() => props.aoEscolher(aba.valor)}
        >
          {aba.rotulo}
        </button>
      ))}
    </div>
  );
}
