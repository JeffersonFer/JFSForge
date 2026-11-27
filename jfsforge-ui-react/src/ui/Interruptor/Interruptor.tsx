import styles from "./Interruptor.module.css";

/** Liga/desliga com efeito imediato (para escolhas que precisam de confirmação, use botões). */
export function Interruptor(props: { ligado: boolean; aoMudar: (ligado: boolean) => void; rotuloAcessivel: string }) {
  return (
    <button
      type="button"
      role="switch"
      aria-checked={props.ligado}
      aria-label={props.rotuloAcessivel}
      className={`${styles.interruptor} ${props.ligado ? styles.ligado : ""}`}
      onClick={() => props.aoMudar(!props.ligado)}
    >
      <span className={styles.bolinha} />
    </button>
  );
}
