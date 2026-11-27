import { useEffect, useId, useState, type ReactNode } from "react";
import { formatar, iguais, obter, type Caminho } from "./caminhos";
import { useJanela } from "./contexto";
import styles from "./ConfiguracoesPrimeiraFiada.module.css";

/** Texto digitado → número (aceita vírgula ou ponto como decimal). Vazio ou inválido → NaN. */
function lerNumero(texto: string): number {
  const normalizado = texto.trim().replace(",", ".");
  if (normalizado === "" || normalizado === "-") return Number.NaN;
  return Number(normalizado);
}

function paraTexto(valor: number | null | undefined): string {
  if (valor === null || valor === undefined || Number.isNaN(valor)) return "";
  return valor.toLocaleString("pt-BR", { maximumFractionDigits: 3, useGrouping: false });
}

/** Botão que aparece quando o valor difere do de fábrica. */
export function VoltarAFabrica({ caminho }: { caminho: Caminho }) {
  const { configuracao, fabrica, alterar } = useJanela();
  const valorDeFabrica = obter(fabrica, caminho);
  if (iguais(obter(configuracao, caminho), valorDeFabrica)) return <span className={styles.espacoDoVoltar} aria-hidden />;

  const descricao =
    typeof valorDeFabrica === "number" ? formatar(valorDeFabrica) :
    typeof valorDeFabrica === "boolean" ? (valorDeFabrica ? "ligado" : "desligado") :
    valorDeFabrica === null ? "proibida" : String(valorDeFabrica);

  return (
    <button
      type="button"
      className={styles.voltarAFabrica}
      title={`Voltar ao valor de fábrica: ${descricao}`}
      aria-label={`Voltar ao valor de fábrica: ${descricao}`}
      onClick={() => alterar(caminho, structuredClone(valorDeFabrica))}
    >
      ↺
    </button>
  );
}

/** Linha de formulário: rótulo e explicação à esquerda, controle à direita. */
export function Campo(props: { rotulo: string; ajuda?: ReactNode; caminho: Caminho; erro?: string; dica?: string; children: ReactNode; idDoControle?: string }) {
  const { configuracao, fabrica } = useJanela();
  const alterado = !iguais(obter(configuracao, props.caminho), obter(fabrica, props.caminho));

  return (
    <div className={`${styles.campo} ${props.erro ? styles.campoComErro : ""}`}>
      <div className={styles.campoTexto}>
        <label className={styles.campoRotulo} htmlFor={props.idDoControle}>
          {props.rotulo}
          {alterado && <span className={styles.marcaAlterado} title="Diferente do padrão de fábrica" />}
        </label>
        {props.ajuda && <p className={styles.campoAjuda}>{props.ajuda}</p>}
      </div>
      <div className={styles.campoControle}>
        <div className={styles.campoLinhaDoControle}>
          {props.children}
          <VoltarAFabrica caminho={props.caminho} />
        </div>
        {props.erro ? <p className={styles.campoErro} role="alert">{props.erro}</p> : props.dica && <p className={styles.campoDica}>{props.dica}</p>}
      </div>
    </div>
  );
}

/** Entrada numérica com unidade; guarda o texto enquanto o usuário digita. */
export function EntradaNumerica(props: { caminho: Caminho; unidade?: string; inteiro?: boolean; compacta?: boolean; id?: string; rotuloAcessivel?: string }) {
  const { configuracao, fabrica, erros, alterar } = useJanela();
  const valor = obter(configuracao, props.caminho) as number;
  const [texto, setTexto] = useState(paraTexto(valor));
  const [editando, setEditando] = useState(false);

  useEffect(() => {
    if (!editando) setTexto(paraTexto(valor));
  }, [valor, editando]);

  const erro = erros[props.caminho.join(".")];
  const alterado = !iguais(valor, obter(fabrica, props.caminho));

  return (
    <span className={`${styles.entrada} ${props.compacta ? styles.entradaCompacta : ""} ${erro ? styles.entradaComErro : ""} ${alterado && props.compacta ? styles.entradaAlterada : ""}`}>
      <input
        id={props.id}
        aria-label={props.rotuloAcessivel}
        aria-invalid={Boolean(erro)}
        title={props.compacta ? erro : undefined}
        inputMode={props.inteiro ? "numeric" : "decimal"}
        value={texto}
        onFocus={(evento) => { setEditando(true); evento.target.select(); }}
        onBlur={() => { setEditando(false); setTexto(paraTexto(obter(configuracao, props.caminho) as number)); }}
        onChange={(evento) => { setTexto(evento.target.value); alterar(props.caminho, lerNumero(evento.target.value)); }}
        onKeyDown={(evento) => {
          if (evento.key !== "ArrowUp" && evento.key !== "ArrowDown") return;
          evento.preventDefault();
          const passo = props.inteiro ? 1 : Math.abs(valor) >= 100 ? 10 : Math.abs(valor) >= 10 ? 1 : 0.1;
          const novo = Math.round(((Number.isNaN(valor) ? 0 : valor) + (evento.key === "ArrowUp" ? passo : -passo)) * 1000) / 1000;
          alterar(props.caminho, novo);
          setTexto(paraTexto(novo));
        }}
      />
      {props.unidade && <span className={styles.unidade}>{props.unidade}</span>}
    </span>
  );
}

/** Campo numérico com faixa vinda do Core (quando existe) — rótulo, ajuda, unidade e dica de faixa automáticas. */
export function CampoNumerico(props: { caminho: Caminho; rotulo: string; ajuda?: ReactNode; unidade?: string; inteiro?: boolean }) {
  const { campos, erros, fabrica } = useJanela();
  const id = useId();
  const chave = props.caminho.join(".");
  const descricao = campos[chave];
  const unidade = props.unidade ?? descricao?.Unidade ?? "";
  const valorDeFabrica = obter(fabrica, props.caminho) as number;
  const dica = descricao
    ? `De ${formatar(descricao.Minimo)} a ${formatar(descricao.Maximo)} ${unidade} · fábrica ${formatar(descricao.Fabrica)}`
    : `Fábrica ${formatar(valorDeFabrica)}${unidade ? " " + unidade : ""}`;

  return (
    <Campo rotulo={props.rotulo} ajuda={props.ajuda ?? descricao?.Descricao} caminho={props.caminho} erro={erros[chave]} dica={dica} idDoControle={id}>
      <EntradaNumerica caminho={props.caminho} unidade={unidade} inteiro={props.inteiro} id={id} />
    </Campo>
  );
}

export type Opcao<T extends string> = { valor: T; rotulo: string; detalhe?: string; recomendada?: boolean };

/** Escolha entre poucas opções (controle segmentado). */
export function CampoEscolha<T extends string>(props: { caminho: Caminho; rotulo: string; ajuda?: ReactNode; opcoes: Opcao<T>[] }) {
  const { configuracao, alterar } = useJanela();
  const atual = obter(configuracao, props.caminho) as T;
  const detalheAtual = props.opcoes.find((opcao) => opcao.valor === atual)?.detalhe;

  return (
    <Campo rotulo={props.rotulo} ajuda={props.ajuda} caminho={props.caminho} dica={detalheAtual}>
      <div className={styles.segmentado} role="radiogroup" aria-label={props.rotulo}>
        {props.opcoes.map((opcao) => (
          <button
            key={opcao.valor}
            type="button"
            role="radio"
            aria-checked={atual === opcao.valor}
            className={`${styles.segmento} ${atual === opcao.valor ? styles.segmentoAtivo : ""}`}
            onClick={() => alterar(props.caminho, opcao.valor)}
          >
            {opcao.rotulo}
            {opcao.recomendada && <span className={styles.selo}>recomendado</span>}
          </button>
        ))}
      </div>
    </Campo>
  );
}

/** Interruptor liga/desliga. */
export function Interruptor(props: { caminho: Caminho; rotuloAcessivel: string }) {
  const { configuracao, alterar } = useJanela();
  const ligado = Boolean(obter(configuracao, props.caminho));
  return (
    <button
      type="button"
      role="switch"
      aria-checked={ligado}
      aria-label={props.rotuloAcessivel}
      className={`${styles.interruptor} ${ligado ? styles.interruptorLigado : ""}`}
      onClick={() => alterar(props.caminho, !ligado)}
    >
      <span className={styles.interruptorBolinha} />
    </button>
  );
}

/** Aviso dentro de uma seção. */
export function Aviso(props: { tom: "informacao" | "atencao"; titulo?: string; children: ReactNode }) {
  return (
    <div className={`${styles.aviso} ${props.tom === "atencao" ? styles.avisoAtencao : styles.avisoInformacao}`} role="note">
      <span className={styles.avisoIcone} aria-hidden>{props.tom === "atencao" ? "!" : "i"}</span>
      <div>
        {props.titulo && <strong className={styles.avisoTitulo}>{props.titulo}</strong>}
        <div className={styles.avisoTexto}>{props.children}</div>
      </div>
    </div>
  );
}

/** Seletor de linha de blocos (14 / 19) usado nas seções avançadas. */
export function SeletorDeLinha(props: { linhas: string[]; atual: string; aoEscolher: (linha: string) => void }) {
  return (
    <div className={styles.seletorDeLinha} role="tablist" aria-label="Linha de blocos">
      {props.linhas.map((linha) => (
        <button
          key={linha}
          type="button"
          role="tab"
          aria-selected={props.atual === linha}
          className={`${styles.abaDeLinha} ${props.atual === linha ? styles.abaDeLinhaAtiva : ""}`}
          onClick={() => props.aoEscolher(linha)}
        >
          Linha {linha}
        </button>
      ))}
    </div>
  );
}
