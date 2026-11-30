import styles from "./Entrada.module.css";

type Props = {
  valor: string;
  aoMudar: (valor: string) => void;
  id?: string;
  rotuloAcessivel?: string;
  invalida?: boolean;
};

/** Entrada de texto no mesmo visual da entrada numérica. */
export function EntradaDeTexto(props: Props) {
  return (
    <span className={`${styles.entrada} ${props.invalida ? styles.invalida : ""}`}>
      <input
        id={props.id}
        aria-label={props.rotuloAcessivel}
        aria-invalid={props.invalida || undefined}
        value={props.valor}
        spellCheck={false}
        onChange={(evento) => props.aoMudar(evento.target.value)}
      />
    </span>
  );
}
