import { useEffect, useState } from "react";
import styles from "../EntradaDeTexto/Entrada.module.css";

type Props = {
  /** Valor atual (NaN = vazio ou inválido). */
  valor: number;
  aoMudar: (valor: number) => void;
  unidade?: string;
  /** Aceita só inteiros (setas mudam de 1 em 1). */
  inteiro?: boolean;
  /** Versão estreita, para tabelas. */
  compacta?: boolean;
  /** Marca de erro (borda vermelha). */
  invalida?: boolean;
  /** Fundo destacado (ex.: diferente do padrão), usado nas tabelas. */
  destacada?: boolean;
  id?: string;
  rotuloAcessivel?: string;
  /** Dica ao passar o mouse (ex.: a mensagem de erro numa célula de tabela). */
  dica?: string;
};

/** Texto digitado → número (vírgula ou ponto como decimal). Vazio ou inválido → NaN. */
export function lerNumero(texto: string): number {
  const normalizado = texto.trim().replace(",", ".");
  if (normalizado === "" || normalizado === "-") return Number.NaN;
  return Number(normalizado);
}

function paraTexto(valor: number): string {
  if (Number.isNaN(valor)) return "";
  return valor.toLocaleString("pt-BR", { maximumFractionDigits: 3, useGrouping: false });
}

/**
 * Entrada numérica com unidade. Guarda o texto enquanto o usuário digita (permite "0," no meio da digitação) e avisa o
 * número a cada tecla. Setas ↑/↓ mudam o valor num passo proporcional ao tamanho dele.
 */
export function EntradaNumerica(props: Props) {
  const [texto, setTexto] = useState(paraTexto(props.valor));
  const [editando, setEditando] = useState(false);

  useEffect(() => {
    if (!editando) setTexto(paraTexto(props.valor));
  }, [props.valor, editando]);

  const passo = props.inteiro ? 1 : Math.abs(props.valor) >= 100 ? 10 : Math.abs(props.valor) >= 10 ? 1 : 0.1;

  return (
    <span
      className={[
        styles.entrada,
        props.compacta ? styles.compacta : "",
        props.invalida ? styles.invalida : "",
        props.destacada ? styles.destacada : "",
      ].join(" ")}
    >
      <input
        id={props.id}
        aria-label={props.rotuloAcessivel}
        aria-invalid={props.invalida || undefined}
        title={props.dica}
        inputMode={props.inteiro ? "numeric" : "decimal"}
        value={texto}
        onFocus={(evento) => { setEditando(true); evento.target.select(); }}
        onBlur={() => { setEditando(false); setTexto(paraTexto(props.valor)); }}
        onChange={(evento) => { setTexto(evento.target.value); props.aoMudar(lerNumero(evento.target.value)); }}
        onKeyDown={(evento) => {
          if (evento.key !== "ArrowUp" && evento.key !== "ArrowDown") return;
          evento.preventDefault();
          const atual = Number.isNaN(props.valor) ? 0 : props.valor;
          const novo = Math.round((atual + (evento.key === "ArrowUp" ? passo : -passo)) * 1000) / 1000;
          props.aoMudar(novo);
          setTexto(paraTexto(novo));
        }}
      />
      {props.unidade && <span className={styles.unidade}>{props.unidade}</span>}
    </span>
  );
}
