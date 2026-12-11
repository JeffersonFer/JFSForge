import { useEffect, useState, type Dispatch, type SetStateAction } from "react";
import {
  Aviso, Botao, BotaoIcone, CabecalhoDeSecao, Campo, Celula, EntradaDeTexto, EntradaNumerica, Grupo, Interruptor,
  JanelaCarregando, JanelaDeConfiguracao, Notificacao, Selecao, Selo, Tabela, TituloDeColuna, TituloDeLinha,
  type DadosDaNotificacao, type EstadoDoRodape, type GrupoDeNavegacao,
} from "../../ui";
import styles from "./QuantitativoPilaretes.module.css";

type Secao = "vistas" | "grupos" | "bitolas" | "identificacao";

type Bitola = { d: number; coeficiente: number; transpasse: number; ca: string };
/** Uma faixa de pavimentos do grupo. O "de" é derivado (início do grupo ou fim da faixa anterior + 1). */
type FaixaDeBitola = { ate: number; bitola: number | null };
type GrupoDePilaretes = {
  nome: string;
  tipo: "MINIMO" | "VARIA";
  de: number;
  ate: number;
  cor: string;
  vista: string;
  quantidade: number;
  faixas: FaixaDeBitola[];
};
type Config = {
  grupos: GrupoDePilaretes[];
  bitolas: Bitola[];
  minimo: { simular: boolean; bitola: number };
  identificacao: { comentarioPilarete: string; comentarioBarra: string; parametro: string };
};

const CORES = [
  { valor: "#F2C200", rotulo: "Amarelo" },
  { valor: "#C0392B", rotulo: "Vermelho" },
  { valor: "#2E6FB0", rotulo: "Azul" },
  { valor: "#2E8B57", rotulo: "Verde" },
  { valor: "#E08A1E", rotulo: "Laranja" },
  { valor: "#7D4F9E", rotulo: "Roxo" },
];

const BITOLAS_FABRICA: Bitola[] = [
  { d: 8, coeficiente: 0.395, transpasse: 50, ca: "CA-50" },
  { d: 10, coeficiente: 0.617, transpasse: 50, ca: "CA-50" },
  { d: 12.5, coeficiente: 0.963, transpasse: 60, ca: "CA-50" },
  { d: 16, coeficiente: 1.578, transpasse: 70, ca: "CA-50" },
  { d: 20, coeficiente: 2.466, transpasse: 80, ca: "CA-50" },
];

const IDENTIFICACAO_FABRICA = { comentarioPilarete: "Pilarete", comentarioBarra: "Barra Vertical", parametro: "JFS_Grupo" };

/** Plantas que o backend vai listar (por critério). Exemplo enquanto o front é revisado. */
const VISTAS_DISPONIVEIS = ["Planta de Fôrma — Pav. Tipo", "Planta de Armação A", "Planta de Armação B", "Planta de Pilaretes"];

/** Grupos de exemplo que "Procurar grupos no modelo" devolve (enquanto o Revit não alimenta a tela). */
const GRUPOS_EXEMPLO: GrupoDePilaretes[] = [
  { nome: "MINIMO", tipo: "MINIMO", de: -1, ate: 10, cor: "#F2C200", vista: "", quantidade: 20, faixas: [] },
  { nome: "VARIA_S1_2", tipo: "VARIA", de: -1, ate: 2, cor: "#C0392B", vista: "", quantidade: 5, faixas: [{ ate: 2, bitola: null }] },
  { nome: "VARIA_3_8", tipo: "VARIA", de: 3, ate: 8, cor: "#2E6FB0", vista: "", quantidade: 8, faixas: [{ ate: 5, bitola: null }, { ate: 8, bitola: null }] },
];

const faixaDoGrupo = (g: GrupoDePilaretes) => `pav. ${g.de} a ${g.ate} · (${g.quantidade}x)`;
const bitolasFaltando = (grupos: GrupoDePilaretes[]) =>
  grupos.filter((g) => g.tipo === "VARIA").flatMap((g) => g.faixas).filter((f) => f.bitola == null).length;

export function QuantitativoPilaretes() {
  const [config, setConfig] = useState<Config>({ grupos: [], bitolas: BITOLAS_FABRICA, minimo: { simular: false, bitola: 10 }, identificacao: IDENTIFICACAO_FABRICA });
  const [secao, setSecao] = useState<Secao>("vistas");
  const [procurado, setProcurado] = useState(false);
  const [paramGravado, setParamGravado] = useState(false);
  const [geradoVistas, setGeradoVistas] = useState(false);
  const [entrouEmGrupos, setEntrouEmGrupos] = useState(false);
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  // Janela sem dados iniciais: gate breve só para o abrir ficar igual às outras (some no 1º contato ou após um tempinho).
  const [conectando, setConectando] = useState(true);

  useEffect(() => {
    const aoReceber = () => setConectando(false);
    window.chrome?.webview?.addEventListener("message", aoReceber);
    const fimDoGate = setTimeout(() => setConectando(false), 700);
    return () => {
      window.chrome?.webview?.removeEventListener("message", aoReceber);
      clearTimeout(fimDoGate);
    };
  }, []);

  const grupos = config.grupos;
  const varias = grupos.filter((g) => g.tipo === "VARIA");
  const vistasPreenchidas = varias.length > 0 && varias.every((g) => g.vista.trim() !== "");
  const faltamBitolas = bitolasFaltando(grupos);

  const alterarGrupo = (indice: number, patch: Partial<GrupoDePilaretes>) =>
    setConfig((c) => ({ ...c, grupos: c.grupos.map((g, i) => (i === indice ? { ...g, ...patch } : g)) }));
  const alterarBitola = (indice: number, patch: Partial<Bitola>) =>
    setConfig((c) => ({ ...c, bitolas: c.bitolas.map((b, i) => (i === indice ? { ...b, ...patch } : b)) }));

  const aviso = (titulo: string, texto: string) => setNotificacao({ tom: "aviso", titulo, detalhes: [texto] });
  const emBreve = (o: string) => aviso(`${o}: o cálculo entra depois`, "Esta é a tela (front). A leitura do modelo e a simulação serão ligadas na próxima etapa.");

  const procurar = () => { setConfig((c) => ({ ...c, grupos: GRUPOS_EXEMPLO })); setProcurado(true); };
  const gerarVistas = () => { setGeradoVistas(true); aviso("Vistas e filtros gerados", "Agora vá em Grupos para definir cor e bitolas (próximo passo)."); };
  const escolher = (id: Secao) => { if (id === "grupos") setEntrouEmGrupos(true); setSecao(id); };

  // O que falta para habilitar cada quantitativo (vira dica no botão e texto no rodapé).
  const podeReal = procurado;
  const faltaReal = !procurado ? "Procure os grupos no modelo (em Vistas)." : "";
  const podeSimulado = geradoVistas && faltamBitolas === 0;
  const faltaSimulado = !geradoVistas ? "Gere as vistas e filtros (em Vistas)." : faltamBitolas > 0 ? `Escolha a bitola de ${faltamBitolas} faixa(s) em Grupos.` : "";

  const nav: GrupoDeNavegacao<Secao>[] = [
    { titulo: "Geral", itens: [
      { id: "vistas", titulo: "Vistas", balao: !procurado ? "Comece por aqui" : undefined },
      { id: "grupos", titulo: "Grupos", bloqueado: !geradoVistas, balao: geradoVistas && !entrouEmGrupos ? "Próximo passo" : undefined, marca: geradoVistas && faltamBitolas > 0 ? "erro" : undefined },
    ] },
    { titulo: "Avançado", avancado: true, itens: [
      { id: "bitolas", titulo: "Tabela por bitola" },
      { id: "identificacao", titulo: "Identificação" },
    ] },
  ];

  const estado: EstadoDoRodape =
    !procurado ? { tom: "naoSalvo", texto: "Comece procurando os grupos (em Vistas)" }
    : !geradoVistas ? { tom: "naoSalvo", texto: "Configure as vistas para liberar os Grupos" }
    : faltamBitolas > 0 ? { tom: "naoSalvo", texto: `Faltam ${faltamBitolas} bitola(s) para o quantitativo simulado` }
    : { tom: "salvo", texto: `Pronto · ${grupos.length} grupo(s), ${varias.length} simulado(s)` };

  if (conectando) return <JanelaCarregando texto="Conectando ao Revit…" />;

  return (
    <JanelaDeConfiguracao
      titulo="Quantitativo de Pilaretes"
      subtitulo="JFS Forge · Alvenaria estrutural"
      selo={procurado ? <Selo tom="forte">{grupos.length} grupo(s)</Selo> : undefined}
      grupos={nav}
      itemAtual={secao}
      aoEscolher={escolher}
      estado={estado}
      acoes={<>
        <Botao variante="secundario" disabled={!podeReal} title={faltaReal || undefined} onClick={() => emBreve("Quantificar real")}>Quantificar real</Botao>
        <Botao variante="primario" disabled={!podeSimulado} title={faltaSimulado || undefined} onClick={() => emBreve("Quantificar simulado")}>Quantificar simulado</Botao>
      </>}
      sobreposicao={notificacao && <Notificacao notificacao={notificacao} aoFechar={() => setNotificacao(null)} />}
    >
      {secao === "vistas" && (
        <SecaoVistas
          grupos={grupos} procurado={procurado} paramGravado={paramGravado} geradoVistas={geradoVistas}
          vistasPreenchidas={vistasPreenchidas} procurar={procurar} gravarParam={() => setParamGravado(true)} gerar={gerarVistas}
          alterarGrupo={alterarGrupo}
        />
      )}
      {secao === "grupos" && <SecaoGrupos grupos={grupos} bitolas={config.bitolas} minimo={config.minimo} faltamBitolas={faltamBitolas} alterarGrupo={alterarGrupo} setConfig={setConfig} />}
      {secao === "bitolas" && <SecaoBitolas bitolas={config.bitolas} alterarBitola={alterarBitola} aoRestaurar={() => setConfig((c) => ({ ...c, bitolas: BITOLAS_FABRICA }))} />}
      {secao === "identificacao" && <SecaoIdentificacao config={config} setConfig={setConfig} aoRestaurar={() => setConfig((c) => ({ ...c, identificacao: IDENTIFICACAO_FABRICA }))} />}
    </JanelaDeConfiguracao>
  );
}

/** Paleta de amostras clicáveis (em vez de um dropdown de nomes de cor). */
function PaletaDeCores(props: { valor: string; aoMudar: (cor: string) => void; rotulo: string }) {
  return (
    <span className={styles.paleta} role="radiogroup" aria-label={props.rotulo}>
      {CORES.map((c) => (
        <button
          key={c.valor} type="button" title={c.rotulo} aria-label={c.rotulo} aria-pressed={props.valor === c.valor}
          className={`${styles.amostraBotao} ${props.valor === c.valor ? styles.amostraAtiva : ""}`}
          style={{ background: c.valor }} onClick={() => props.aoMudar(c.valor)}
        />
      ))}
    </span>
  );
}

function SecaoVistas(props: {
  grupos: GrupoDePilaretes[]; procurado: boolean; paramGravado: boolean; geradoVistas: boolean;
  vistasPreenchidas: boolean; procurar: () => void; gravarParam: () => void; gerar: () => void;
  alterarGrupo: (indice: number, patch: Partial<GrupoDePilaretes>) => void;
}) {
  const opcoesDeVista = [{ valor: "", rotulo: "Escolher planta…" }, ...VISTAS_DISPONIVEIS.map((v) => ({ valor: v, rotulo: v }))];
  return (
    <>
      <CabecalhoDeSecao titulo="Vistas" descricao="Comece por aqui. Encontre os grupos do modelo, grave o parâmetro de grupo, escolha a planta de cada VARIA e gere os filtros. Só então os Grupos abrem." />

      <Grupo titulo="1. Encontrar e preparar">
        <Campo rotulo={`${props.procurado ? "✓" : "1."} Procurar grupos no modelo`} ajuda="Lê os grupos MINIMO e VARIA do modelo.">
          <Botao variante="secundario" onClick={props.procurar}>{props.procurado ? "Procurar de novo" : "Procurar grupos"}</Botao>
        </Campo>
        <Campo rotulo={`${props.paramGravado ? "✓" : "2."} Gravar parâmetro de grupo`} ajuda="Grava o nome do grupo em cada pilarete (os filtros usam isso). Depende do passo 1." apagado={!props.procurado}>
          <Botao variante="secundario" disabled={!props.procurado} title={!props.procurado ? "Faça o passo 1 primeiro." : undefined} onClick={props.gravarParam}>Gravar parâmetro</Botao>
        </Campo>
      </Grupo>

      {props.procurado && (
        <Grupo titulo="2. Vincular cada VARIA a uma planta">
          {props.grupos.map((grupo, indice) => grupo.tipo === "VARIA" && (
            <Campo key={grupo.nome} rotulo={grupo.nome} ajuda={faixaDoGrupo(grupo)}>
              <Selecao opcoes={opcoesDeVista} valor={grupo.vista} aoMudar={(vista) => props.alterarGrupo(indice, { vista })} invalida={!grupo.vista} rotuloAcessivel={`Planta do grupo ${grupo.nome}`} />
            </Campo>
          ))}
        </Grupo>
      )}

      <Grupo titulo="3. Gerar">
        <Campo
          rotulo={`${props.geradoVistas ? "✓" : "3."} Gerar / atualizar vistas e filtros`}
          ajuda={!props.procurado ? "Faça o passo 1 primeiro." : !props.paramGravado ? "Grave o parâmetro de grupo (passo 2)." : !props.vistasPreenchidas ? "Escolha a planta de cada VARIA acima." : "Cria as plantas com os filtros de cada grupo. Depois, siga para Grupos."}
        >
          <Botao
            variante="primario" disabled={!props.procurado || !props.paramGravado || !props.vistasPreenchidas}
            title={!props.procurado ? "Faça o passo 1." : !props.paramGravado ? "Grave o parâmetro (passo 2)." : !props.vistasPreenchidas ? "Escolha a planta de cada VARIA." : undefined}
            onClick={props.gerar}
          >
            Gerar / atualizar vistas e filtros
          </Botao>
        </Campo>
      </Grupo>
    </>
  );
}

function SecaoGrupos(props: {
  grupos: GrupoDePilaretes[]; bitolas: Bitola[]; minimo: Config["minimo"]; faltamBitolas: number;
  alterarGrupo: (indice: number, patch: Partial<GrupoDePilaretes>) => void; setConfig: Dispatch<SetStateAction<Config>>;
}) {
  return (
    <>
      <CabecalhoDeSecao titulo="Grupos" descricao="A cor de cada grupo (até onde o pilarete sobrevive) e, nos VARIA, a bitola por faixa de pavimento para o quantitativo simulado." />
      {props.faltamBitolas > 0
        ? <Aviso tom="atencao" titulo={`Faltam ${props.faltamBitolas} bitola(s) por escolher`}>Defina o Ø de cada faixa dos grupos VARIA para habilitar o quantitativo simulado.</Aviso>
        : <Aviso tom="informacao" titulo="Bitolas completas">Todas as faixas têm Ø — já dá para quantificar o simulado.</Aviso>}

      {props.grupos.map((grupo, indice) => (
        <Grupo
          key={grupo.nome} titulo={grupo.nome} descricao={faixaDoGrupo(grupo)}
          selo={<Selo tom={grupo.tipo === "MINIMO" ? "forte" : "destaque"}>{grupo.tipo === "MINIMO" ? "Real" : "Simulado"}</Selo>}
        >
          <Campo rotulo="Cor" ajuda="Representa até onde o pilarete sobrevive; constante entre pavimentos.">
            <PaletaDeCores valor={grupo.cor} aoMudar={(cor) => props.alterarGrupo(indice, { cor })} rotulo={`Cor do grupo ${grupo.nome}`} />
          </Campo>

          {grupo.tipo === "MINIMO" ? (
            <>
              <Campo rotulo="Incluir no simulado" ajuda="Ligado, o MINIMO deixa de ser só real e assume uma bitola no quantitativo simulado.">
                <Interruptor ligado={props.minimo.simular} aoMudar={(simular) => props.setConfig((c) => ({ ...c, minimo: { ...c.minimo, simular } }))} rotuloAcessivel="Incluir o MINIMO no simulado" />
              </Campo>
              {props.minimo.simular && (
                <Campo rotulo="Bitola assumida" ajuda="Ø que o MINIMO assume no simulado.">
                  <Selecao
                    opcoes={props.bitolas.map((b) => ({ valor: String(b.d), rotulo: `${b.d} mm` }))}
                    valor={String(props.minimo.bitola)} aoMudar={(v) => props.setConfig((c) => ({ ...c, minimo: { ...c.minimo, bitola: Number(v) } }))}
                    rotuloAcessivel="Bitola assumida pelo MINIMO"
                  />
                </Campo>
              )}
            </>
          ) : (
            <Campo rotulo="Bitola por faixa" ajuda="Qual Ø em cada trecho de pavimentos (o início é travado; adicione faixas até o topo do grupo).">
              <FaixasDeBitola grupo={grupo} indice={indice} bitolas={props.bitolas} setConfig={props.setConfig} />
            </Campo>
          )}
        </Grupo>
      ))}
    </>
  );
}

function FaixasDeBitola(props: { grupo: GrupoDePilaretes; indice: number; bitolas: Bitola[]; setConfig: Dispatch<SetStateAction<Config>> }) {
  const { grupo, indice } = props;
  const faixas = grupo.faixas;
  const deDaFaixa = (i: number) => (i === 0 ? grupo.de : faixas[i - 1].ate + 1);
  const ultimaAte = faixas.length > 0 ? faixas[faixas.length - 1].ate : grupo.de - 1;
  const podeAdicionar = ultimaAte < grupo.ate;

  const set = (novas: FaixaDeBitola[]) => props.setConfig((c) => ({ ...c, grupos: c.grupos.map((g, i) => (i === indice ? { ...g, faixas: novas } : g)) }));
  const alterar = (f: number, patch: Partial<FaixaDeBitola>) => set(faixas.map((x, i) => (i === f ? { ...x, ...patch } : x)));
  const opcoesBitola = [{ valor: "", rotulo: "Ø…" }, ...props.bitolas.map((b) => ({ valor: String(b.d), rotulo: `${b.d} mm` }))];

  return (
    <div className={styles.faixas}>
      <Tabela>
        <thead>
          <tr>
            <TituloDeColuna>De</TituloDeColuna>
            <TituloDeColuna>Até</TituloDeColuna>
            <TituloDeColuna>Ø (<span style={{ textTransform: "none" }}>mm</span>)</TituloDeColuna>
            <TituloDeColuna rotuloAcessivel="Remover" />
          </tr>
        </thead>
        <tbody>
          {faixas.map((faixa, f) => (
            <tr key={f}>
              <Celula>
                <span className={styles.travado}>{deDaFaixa(f)}{f === 0 && <span className={styles.cadeadoMini} title="O início do grupo é fixo">🔒</span>}</span>
              </Celula>
              <Celula>
                <EntradaNumerica compacta inteiro valor={faixa.ate} aoMudar={(ate) => alterar(f, { ate })} invalida={faixa.ate < deDaFaixa(f) || faixa.ate > grupo.ate} rotuloAcessivel="Até" />
              </Celula>
              <Celula>
                <Selecao opcoes={opcoesBitola} valor={faixa.bitola == null ? "" : String(faixa.bitola)} aoMudar={(v) => alterar(f, { bitola: v === "" ? null : Number(v) })} invalida={faixa.bitola == null} rotuloAcessivel="Bitola" />
              </Celula>
              <Celula centro>
                {faixas.length > 1 && <BotaoIcone tom="perigo" pequeno rotulo="Remover faixa" onClick={() => set(faixas.filter((_, i) => i !== f))}>×</BotaoIcone>}
              </Celula>
            </tr>
          ))}
        </tbody>
      </Tabela>
      <Botao variante="texto" disabled={!podeAdicionar} onClick={() => set([...faixas, { ate: grupo.ate, bitola: null }])}>
        + Adicionar faixa{podeAdicionar ? "" : " (topo do grupo atingido)"}
      </Botao>
    </div>
  );
}

function SecaoBitolas(props: { bitolas: Bitola[]; alterarBitola: (indice: number, patch: Partial<Bitola>) => void; aoRestaurar: () => void }) {
  return (
    <>
      <CabecalhoDeSecao titulo="Tabela por bitola" descricao="Os valores por Ø que o cálculo usa — é tudo o que depende da bitola; o resto vem do modelo real." />
      <Aviso tom="atencao" titulo="Configuração avançada — não recomendado mexer">Estes valores mudam o resultado do cálculo. Altere só com necessidade; use “Restaurar padrões” para voltar.</Aviso>
      <div className={styles.acoesDaSecao}>
        <Botao variante="texto" onClick={props.aoRestaurar}>Restaurar padrões</Botao>
      </div>
      <Tabela>
        <thead>
          <tr>
            <TituloDeColuna>Ø (<span style={{ textTransform: "none" }}>mm</span>)</TituloDeColuna>
            <TituloDeColuna ajuda="Peso do aço por metro.">Coeficiente (kg/m)</TituloDeColuna>
            <TituloDeColuna ajuda="Comprimento da emenda.">Transpasse (cm)</TituloDeColuna>
            <TituloDeColuna>Aço (CA)</TituloDeColuna>
          </tr>
        </thead>
        <tbody>
          {props.bitolas.map((b, i) => (
            <tr key={b.d}>
              <TituloDeLinha>{b.d}</TituloDeLinha>
              <Celula><EntradaNumerica compacta valor={b.coeficiente} aoMudar={(coeficiente) => props.alterarBitola(i, { coeficiente })} rotuloAcessivel={`Coeficiente Ø${b.d}`} /></Celula>
              <Celula><EntradaNumerica compacta inteiro valor={b.transpasse} aoMudar={(transpasse) => props.alterarBitola(i, { transpasse })} rotuloAcessivel={`Transpasse Ø${b.d}`} /></Celula>
              <Celula><EntradaDeTexto valor={b.ca} aoMudar={(ca) => props.alterarBitola(i, { ca })} rotuloAcessivel={`CA Ø${b.d}`} /></Celula>
            </tr>
          ))}
        </tbody>
      </Tabela>
    </>
  );
}

function SecaoIdentificacao(props: { config: Config; setConfig: Dispatch<SetStateAction<Config>>; aoRestaurar: () => void }) {
  const { identificacao } = props.config;
  const alterar = (patch: Partial<Config["identificacao"]>) => props.setConfig((c) => ({ ...c, identificacao: { ...c.identificacao, ...patch } }));
  return (
    <>
      <CabecalhoDeSecao titulo="Identificação" descricao="Como a ferramenta encontra os pilaretes e as barras, e onde grava o grupo de cada pilarete." />
      <Aviso tom="atencao" titulo="Configuração avançada — não recomendado mexer">Só mude se o template usar outros nomes. Valores errados impedem a ferramenta de achar os pilaretes.</Aviso>
      <div className={styles.acoesDaSecao}>
        <Botao variante="texto" onClick={props.aoRestaurar}>Restaurar padrões</Botao>
      </div>
      <Grupo>
        <Campo rotulo="Comentário de tipo do pilarete" ajuda="Identifica a família do pilarete (Modelo Genérico).">
          <EntradaDeTexto valor={identificacao.comentarioPilarete} aoMudar={(comentarioPilarete) => alterar({ comentarioPilarete })} rotuloAcessivel="Comentário do pilarete" />
        </Campo>
        <Campo rotulo="Comentário de tipo da barra" ajuda="Identifica o aço aninhado (Equipamento Especial).">
          <EntradaDeTexto valor={identificacao.comentarioBarra} aoMudar={(comentarioBarra) => alterar({ comentarioBarra })} rotuloAcessivel="Comentário da barra" />
        </Campo>
        <Campo rotulo="Parâmetro de grupo" ajuda="Parâmetro compartilhado onde o nome do grupo é gravado em cada pilarete.">
          <EntradaDeTexto valor={identificacao.parametro} aoMudar={(parametro) => alterar({ parametro })} rotuloAcessivel="Nome do parâmetro de grupo" />
        </Campo>
      </Grupo>
    </>
  );
}
