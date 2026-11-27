import { useEffect } from "react";
import styles from "./Notificacao.module.css";

export type DadosDaNotificacao = { tom: "sucesso" | "erro" | "aviso"; titulo: string; detalhes?: string[] };

/** Tempo na tela: com detalhes fica mais, para dar tempo de ler. Erro fica até fechar. */
const DURACAO_SIMPLES_MS = 3500;
const DURACAO_COM_DETALHES_MS = 7000;

/** Aviso flutuante no canto, acima do rodapé. Some sozinho, exceto o de erro. */
export function Notificacao(props: { notificacao: DadosDaNotificacao; aoFechar: () => void }) {
  const { notificacao, aoFechar } = props;

  useEffect(() => {
    if (notificacao.tom === "erro") return;
    const temporizador = window.setTimeout(aoFechar, notificacao.detalhes ? DURACAO_COM_DETALHES_MS : DURACAO_SIMPLES_MS);
    return () => window.clearTimeout(temporizador);
  }, [notificacao, aoFechar]);

  return (
    <div className={`${styles.notificacao} ${styles[notificacao.tom]}`} role="status" aria-live="polite">
      <div className={styles.corpo}>
        <strong>{notificacao.titulo}</strong>
        {notificacao.detalhes && (
          <ul className={styles.detalhes}>{notificacao.detalhes.map((detalhe) => <li key={detalhe}>{detalhe}</li>)}</ul>
        )}
      </div>
      <button type="button" className={styles.fechar} aria-label="Fechar aviso" onClick={aoFechar}>×</button>
    </div>
  );
}
