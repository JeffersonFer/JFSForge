import { useEffect, type ReactNode } from "react";
import { Botao } from "../Botao/Botao";
import styles from "./Dialogo.module.css";

type Props = {
  titulo: string;
  texto: string;
  rotuloDeConfirmar: string;
  aoConfirmar: () => void;
  aoCancelar: () => void;
  /** Conteúdo entre o texto e os botões (ex.: uma lista de escolhas); deixa o diálogo mais largo. */
  children?: ReactNode;
};

/** Confirmação antes de uma ação que descarta trabalho. Esc ou clique fora cancelam; o foco começa em Cancelar. */
export function DialogoDeConfirmacao(props: Props) {
  const { aoCancelar } = props;

  useEffect(() => {
    const aoTeclar = (evento: KeyboardEvent) => { if (evento.key === "Escape") aoCancelar(); };
    window.addEventListener("keydown", aoTeclar);
    return () => window.removeEventListener("keydown", aoTeclar);
  }, [aoCancelar]);

  return (
    <div className={styles.fundo} onClick={props.aoCancelar}>
      <div className={`${styles.dialogo} ${props.children ? styles.largo : ""}`} role="alertdialog" aria-modal="true"
        aria-labelledby="titulo-do-dialogo" onClick={(evento) => evento.stopPropagation()}>
        <h2 id="titulo-do-dialogo" className={styles.titulo}>{props.titulo}</h2>
        <p className={styles.texto}>{props.texto}</p>
        {props.children && <div className={styles.conteudo}>{props.children}</div>}
        <div className={styles.acoes}>
          <Botao variante="texto" onClick={props.aoCancelar} autoFocus>Cancelar</Botao>
          <Botao variante="primario" onClick={props.aoConfirmar}>{props.rotuloDeConfirmar}</Botao>
        </div>
      </div>
    </div>
  );
}
