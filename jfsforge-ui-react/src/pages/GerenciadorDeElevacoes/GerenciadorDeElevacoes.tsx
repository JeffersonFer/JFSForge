import { useCallback, useEffect, useId, useState } from "react";
import {
  Aviso, Botao, BotaoIcone, Campo, Celula, DialogoDeConfirmacao, EntradaDeTexto, EntradaNumerica, Grupo, Interruptor,
  JanelaCarregando, JanelaDeConfiguracao, NotaDeRodape, Notificacao, Selo, SeparadorDeAcoes, Tabela, TituloDeColuna,
  type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import styles from "./GerenciadorDeElevacoes.module.css";
import type {
  Bloqueios, CategoriaDeParede, Conjunto, ElevacaoSemVinculo, GrupoDeNumeracao, Margens, MensagemDoRevit, MensagemParaORevit, Situacao, TipoDeParede,
} from "./tipos";

/* ---------------------------------------------------------------------------
 * Gerenciador de Elevações (modeless): todo o trabalho com elevações fica
 * nesta janela. Aqui se criam todas (uma por parede ou por conjunto de paredes
 * alinhadas), se vinculam, se ajusta e oculta o crop, se limpam e se
 * renumeram (prefixo pelo tipo da parede). Cada conjunto é uma parede de
 * referência + as paredes alinhadas com ela (conexões), representadas por uma
 * elevação. Conjuntos, margens, opções e prefixos ficam gravados no projeto
 * (Extensible Storage); a elevação sabe de que paredes é pelo ID delas.
 * ------------------------------------------------------------------------- */

type Secao = "elevacoes" | "numeracao" | "crop" | "categorias";
const grupos = [{
  titulo: "Gerenciador",
  itens: [
    { id: "elevacoes" as Secao, titulo: "Elevações" },
    { id: "numeracao" as Secao, titulo: "Tipos e numeração" },
    { id: "crop" as Secao, titulo: "Crop" },
  ],
}, {
  titulo: "Avançado",
  itens: [{ id: "categorias" as Secao, titulo: "Categorias de parede" }],
}];

/** Como o Revit compara o comentário de tipo: sem espaços nas pontas, maiúsculas e acentos. */
const normalizar = (texto: string) => texto.trim().normalize("NFD").replace(/\p{Mn}/gu, "").toLowerCase();

/** O texto repetido (normalizado) numa lista, se houver. */
const repetido = (textos: string[]) => {
  const vistos = new Set<string>();
  for (const texto of textos.map(normalizar).filter(Boolean)) {
    if (vistos.has(texto)) return texto;
    vistos.add(texto);
  }
  return null;
};

/** O que impede salvar as categorias (mesma regra do Revit); null se dá. */
const problemaDasCategorias = (categorias: CategoriaDeParede[]) =>
  categorias.some((categoria) => !normalizar(categoria.nome)) ? "Toda categoria precisa de um nome."
  : categorias.some((categoria) => !normalizar(categoria.comentario)) ? "Toda categoria precisa do comentário de tipo que ela procura."
  : repetido(categorias.map((categoria) => categoria.nome)) ? "Duas categorias com o mesmo nome."
  : repetido(categorias.map((categoria) => categoria.comentario)) ? "Duas categorias procuram o mesmo comentário de tipo."
  : null;

let contadorDeNovas = 0;

/** Ordem alfabética do nome da elevação, com números em ordem natural (PAR2 antes de PAR10); sem elevação, no fim. */
const ordemDosConjuntos = (a: Conjunto, b: Conjunto) => {
  const nome = (conjunto: Conjunto) => conjunto.elevacao?.nome ?? null;
  const [nomeA, nomeB] = [nome(a), nome(b)];
  if (nomeA === null || nomeB === null) {
    if (nomeA !== nomeB) return nomeA === null ? 1 : -1;
    return (a.paredes[0]?.rotulo ?? "").localeCompare(b.paredes[0]?.rotulo ?? "", "pt-BR", { numeric: true, sensitivity: "base" });
  }
  return nomeA.localeCompare(nomeB, "pt-BR", { numeric: true, sensitivity: "base" });
};

const enviarParaORevit = (mensagem: MensagemParaORevit) => window.chrome?.webview?.postMessage(mensagem);

const textoDaSituacao: Record<Situacao, { texto: string; tom: "ok" | "aviso" | "erro" }> = {
  ok: { texto: "OK", tom: "ok" },
  semElevacao: { texto: "Sem elevação", tom: "aviso" },
  elevacaoExcluida: { texto: "Elevação excluída", tom: "erro" },
  paredeExcluida: { texto: "Parede excluída", tom: "erro" },
  referenciaExcluida: { texto: "Referência excluída", tom: "erro" },
};

const margensIguais = (a: Margens, b: Margens) =>
  a.lateralCm === b.lateralCm && a.superiorCm === b.superiorCm && a.inferiorCm === b.inferiorCm;

/** Caracteres que o Revit não aceita em nome de vista. */
const caracteresProibidos = /[\\:{}[\]|;<>?`~]/;

type Pergunta = { titulo: string; linhas: string[]; rotuloDeConfirmar: string };
type Confirmacao = "limpar" | "vincular" | "criarTodas" | "renumerar";

export function GerenciadorDeElevacoes() {
  const [carregando, setCarregando] = useState(true);
  const [ocupado, setOcupado] = useState<string | null>(null);
  const [secao, setSecao] = useState<Secao>("elevacoes");
  const [conjuntos, setConjuntos] = useState<Conjunto[]>([]);
  const [tipos, setTipos] = useState<TipoDeParede[]>([]);
  const [numeracao, setNumeracao] = useState<GrupoDeNumeracao[]>([]);
  const [queFaltam, setQueFaltam] = useState(0);
  const [bloqueios, setBloqueios] = useState<Bloqueios>({ vincular: null, criarTodas: null, renumerar: null });
  const [marcadoresVazios, setMarcadoresVazios] = useState(0);
  const [vinculosQuebrados, setVinculosQuebrados] = useState(0);
  const [semVinculo, setSemVinculo] = useState<ElevacaoSemVinculo[]>([]);
  const [margensSalvas, setMargensSalvas] = useState<Margens>({ lateralCm: 80, superiorCm: 100, inferiorCm: 100 });
  const [margens, setMargens] = useState<Margens>(margensSalvas);
  const [categoriasSalvas, setCategoriasSalvas] = useState<CategoriaDeParede[]>([]);
  /** A lista em edição, ainda não salva; null = igual à do projeto. Sobrevive a um estado novo do Revit. */
  const [categoriasEditadas, setCategoriasEditadas] = useState<CategoriaDeParede[] | null>(null);
  const [semCategoria, setSemCategoria] = useState(0);
  const [busca, setBusca] = useState("");
  const [verForaDasCategorias, setVerForaDasCategorias] = useState(false);
  /** Só os prefixos mexidos e ainda não salvos (tipo → texto). Sobrevivem a um estado novo do Revit. */
  const [edicoes, setEdicoes] = useState<Record<string, string>>({});
  const [criarJunto, setCriarJunto] = useState(true);
  const [desfazendo, setDesfazendo] = useState<Conjunto | null>(null);
  /** Elevações a apagar, esperando confirmação (todas = as sem vínculo, pelo botão das pendências). */
  const [apagando, setApagando] = useState<{ nomes: string[]; elevacoes: number[] | "semVinculo" } | null>(null);
  const [confirmacao, setConfirmacao] = useState<Confirmacao | null>(null);
  const [pergunta, setPergunta] = useState<Pergunta | null>(null);
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  const idLateral = useId();
  const idSuperior = useId();
  const idInferior = useId();

  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => {
      const mensagem = evento.data as MensagemDoRevit;
      if (mensagem.tipo === "estado") {
        setCarregando(false);
        setOcupado(null);
        setConjuntos(mensagem.conjuntos);
        setTipos(mensagem.tipos);
        setNumeracao(mensagem.numeracao);
        setQueFaltam(mensagem.elevacoesQueFaltam);
        setBloqueios(mensagem.bloqueios);
        setMarcadoresVazios(mensagem.marcadoresVazios);
        setVinculosQuebrados(mensagem.vinculosQuebrados);
        setSemVinculo(mensagem.elevacoesSemVinculo);
        setMargensSalvas(mensagem.margens);
        setMargens(mensagem.margens);
        setCategoriasSalvas(mensagem.categorias);
        setSemCategoria(mensagem.paredesSemCategoria);
      } else if (mensagem.tipo === "resultado") {
        setNotificacao({ tom: mensagem.tom, titulo: mensagem.titulo, detalhes: mensagem.detalhes.length ? mensagem.detalhes : undefined });
      } else if (mensagem.tipo === "pergunta") {
        setPergunta({ titulo: mensagem.titulo, linhas: mensagem.linhas, rotuloDeConfirmar: mensagem.rotuloDeConfirmar });
      } else if (mensagem.tipo === "erro") {
        setCarregando(false);
        setOcupado(null);
        setNotificacao({ tom: "erro", titulo: "Não foi possível concluir", detalhes: [mensagem.mensagem] });
      }
    };

    window.chrome?.webview?.addEventListener("message", aoReceber);
    enviarParaORevit({ tipo: "carregar" });

    // Fora do Revit (npm run dev): exemplo para ver e ajustar o visual.
    if (import.meta.env.DEV && !window.chrome?.webview) {
      import("./exemploDeDesenvolvimento.json").then((exemplo) =>
        aoReceber(new MessageEvent("message", { data: exemplo.default as unknown as MensagemDoRevit })));
    }

    return () => window.chrome?.webview?.removeEventListener("message", aoReceber);
  }, []);

  const fecharNotificacao = useCallback(() => setNotificacao(null), []);
  const cancelarPergunta = useCallback(() => {
    setPergunta(null);
    enviarParaORevit({ tipo: "cancelarPergunta" });
  }, []);

  /** Manda a ação e trava os botões até o Revit devolver o estado. */
  const pedir = (mensagem: MensagemParaORevit, rotulo: string) => {
    setNotificacao(null);
    setOcupado(rotulo);
    enviarParaORevit(mensagem);
  };

  const responder = () => {
    setPergunta(null);
    pedir({ tipo: "responder" }, "Anexando");
  };

  if (carregando) return <JanelaCarregando texto="Lendo as elevações do projeto…" />;

  const semElevacao = conjuntos.filter((conjunto) => conjunto.situacao === "semElevacao");
  const comElevacao = conjuntos.filter((conjunto) => conjunto.elevacao);
  const comProblema = conjuntos.filter((conjunto) => textoDaSituacao[conjunto.situacao].tom === "erro");
  const margensAlteradas = !margensIguais(margens, margensSalvas);
  const margensValidas = [margens.lateralCm, margens.superiorCm, margens.inferiorCm].every((valor) => valor >= 0 && valor <= 500);
  const travado = ocupado !== null;
  const termo = normalizar(busca);
  const conjuntosNaLista = conjuntos
    .filter((conjunto) => !termo || [conjunto.elevacao?.nome ?? "", ...conjunto.paredes.flatMap((parede) => [parede.rotulo, parede.detalhe])]
      .some((texto) => normalizar(texto).includes(termo)))
    .sort(ordemDosConjuntos);
  const incluidosNaLista = conjuntosNaLista.filter((conjunto) => conjunto.incluido);
  const foraNaLista = conjuntosNaLista.filter((conjunto) => !conjunto.incluido);
  const avulsasNaLista = semVinculo.filter((elevacao) => !termo || [elevacao.nome, elevacao.sugerida ?? ""]
    .some((texto) => normalizar(texto).includes(termo)));
  const tabelaDeConjuntos = (lista: Conjunto[], avulsas: ElevacaoSemVinculo[] = []) => (
    <Tabela>
      <thead>
        <tr>
          <TituloDeColuna ajuda="A vista de elevação vinculada ao conjunto">Elevação</TituloDeColuna>
          <TituloDeColuna ajuda="★ referência · as demais são as conexões alinhadas">Paredes</TituloDeColuna>
          <TituloDeColuna ajuda="O que ainda existe no modelo">Situação</TituloDeColuna>
          <TituloDeColuna rotuloAcessivel="Ações" />
        </tr>
      </thead>
      <tbody>
        {misturar(lista, avulsas).map((linha) => linha.conjunto ? (
          <LinhaDoConjunto key={linha.conjunto.id} conjunto={linha.conjunto} travado={travado}
            pedir={pedir} aoDesfazer={() => setDesfazendo(linha.conjunto!)}
            aoApagar={(elevacao) => setApagando({ nomes: [elevacao.nome], elevacoes: [elevacao.id] })} />
        ) : (
          <LinhaSemVinculo key={linha.avulsa!.id} elevacao={linha.avulsa!} travado={travado} pedir={pedir}
            aoApagar={() => setApagando({ nomes: [linha.avulsa!.nome], elevacoes: [linha.avulsa!.id] })} />
        ))}
      </tbody>
    </Tabela>
  );
  const aLimpar = marcadoresVazios + vinculosQuebrados;
  const vinculaveis = semVinculo.filter((elevacao) => elevacao.vinculavel);
  const semParede = semVinculo.length - vinculaveis.length;
  const aRenumerar = numeracao.reduce((soma, grupo) => soma + grupo.quantidade, 0);

  const prefixoNaTela = (tipo: TipoDeParede) => edicoes[tipo.tipo] ?? tipo.prefixo;
  const prefixoAlterado = (tipo: TipoDeParede) => prefixoNaTela(tipo).trim() !== tipo.prefixo;
  const prefixoInvalido = (tipo: TipoDeParede) => caracteresProibidos.test(prefixoNaTela(tipo));
  const prefixosAlterados = tipos.some(prefixoAlterado);
  const prefixosValidos = !tipos.some(prefixoInvalido);

  const salvarPrefixos = () => {
    const prefixos = Object.fromEntries(tipos.map((tipo) => [tipo.tipo, prefixoNaTela(tipo).trim()]));
    setEdicoes({});
    pedir({ tipo: "salvarPrefixos", prefixos }, "Salvando os prefixos");
  };

  const categorias = categoriasEditadas ?? categoriasSalvas;
  const categoriasAlteradas = categoriasEditadas !== null;
  const problemaDeCategorias = problemaDasCategorias(categorias);
  const incluidas = categoriasSalvas.filter((categoria) => categoria.incluir).map((categoria) => categoria.nome);
  const mudarCategoria = (id: string, mudanca: Partial<CategoriaDeParede>) =>
    setCategoriasEditadas(categorias.map((categoria) => (categoria.id === id ? { ...categoria, ...mudanca } : categoria)));
  const novaCategoria = () =>
    setCategoriasEditadas([...categorias, {
      id: `nova${Date.now().toString(36)}${++contadorDeNovas}`, nome: "", comentario: "", incluir: false, padrao: false, paredes: 0,
    }]);
  const salvarCategorias = () => {
    const lista = categorias.map(({ id, nome, comentario, incluir }) => ({ id, nome: nome.trim(), comentario: comentario.trim(), incluir }));
    setCategoriasEditadas(null);
    pedir({ tipo: "salvarCategorias", categorias: lista }, "Salvando as categorias");
  };

  const estado: EstadoDoRodape =
    ocupado ? { tom: "naoSalvo", texto: `${ocupado} — conclua no Revit (Esc cancela)` }
    : categoriasAlteradas ? { tom: "naoSalvo", texto: "Categorias alteradas: salve para valer na lista, em Criar todas e na renumeração" }
    : margensAlteradas ? { tom: "naoSalvo", texto: "Margens alteradas: salve para usar nos próximos ajustes" }
    : prefixosAlterados ? { tom: "naoSalvo", texto: "Prefixos alterados: salve para usar na renumeração" }
    : comProblema.length > 0 ? { tom: "erro", texto: `${comProblema.length} conjunto(s) com elemento excluído — próximo passo: Limpar` }
    : vinculaveis.length > 0 ? { tom: "naoSalvo", texto: `${vinculaveis.length} elevação(ões) sem vínculo mostram paredes — próximo passo: Vincular` }
    : queFaltam > 0 ? { tom: "naoSalvo", texto: `${queFaltam} elevação(ões) por criar — próximo passo: Criar todas` }
    : semParede > 0 ? { tom: "erro", texto: `${semParede} elevação(ões) sem parede — vincule uma parede ou apague na lista` }
    : { tom: "salvo", texto: `${conjuntos.length} conjunto(s) · ${comElevacao.length} com elevação · gravado no projeto` };

  /**
   * Passo que destrava os outros (Limpar → Vincular → Criar todas → Renumerar, regra do Revit em "bloqueios"): vira
   * o botão principal. Sem pendência, o principal é Ajustar crops.
   */
  const proximoPasso: Confirmacao | null =
    vinculosQuebrados > 0 ? "limpar" : vinculaveis.length > 0 ? "vincular" : queFaltam > 0 ? "criarTodas" : null;
  const variante = (passo: Confirmacao) => (!salvarPendente && proximoPasso === passo ? "primario" : "secundario");

  // Salvar vem antes das ações e vira o botão principal enquanto houver algo alterado.
  const salvarPendente = margensAlteradas || prefixosAlterados || categoriasAlteradas;
  const salvar =
    categoriasAlteradas ? (
      <Botao variante="primario" disabled={travado || problemaDeCategorias !== null} title={problemaDeCategorias ?? undefined}
        onClick={salvarCategorias}>
        Salvar categorias
      </Botao>
    ) : margensAlteradas ? (
      <Botao variante="primario" disabled={travado || !margensValidas}
        onClick={() => pedir({ tipo: "salvarMargens", margens }, "Salvando margens")}>
        Salvar margens
      </Botao>
    ) : prefixosAlterados ? (
      <Botao variante="primario" disabled={travado || !prefixosValidos} onClick={salvarPrefixos}>
        Salvar prefixos
      </Botao>
    ) : null;

  /** As ações do projeto inteiro, sempre no rodapé (qualquer seção). Todas, menos ajustar, confirmam antes. */
  const acoesDoRodape = (
    <>
      {salvar}
      {salvar && <SeparadorDeAcoes />}
      {/* Na ordem das etapas: cada uma só libera depois da anterior (o motivo vai no tooltip). */}
      <Botao variante={variante("limpar")} disabled={travado || aLimpar === 0} onClick={() => setConfirmacao("limpar")}
        title={aLimpar > 0
          ? `Apaga ${marcadoresVazios} marcador(es) vazio(s) e solta ${vinculosQuebrados} conjunto(s) com parede ou elevação excluída`
          : "Nada a limpar: nenhum marcador vazio nem conjunto com elemento excluído"}>
        Limpar ({aLimpar})
      </Botao>
      <Botao variante={variante("vincular")} disabled={travado || vinculaveis.length === 0 || bloqueios.vincular !== null}
        onClick={() => setConfirmacao("vincular")}
        title={bloqueios.vincular ?? (vinculaveis.length > 0
          ? `Liga ${vinculaveis.length} elevação(ões) sem vínculo à parede que mostram`
          : "Nenhuma elevação sem vínculo mostra uma parede livre")}>
        Vincular ({vinculaveis.length})
      </Botao>
      <Botao variante={variante("criarTodas")} disabled={travado || queFaltam === 0 || bloqueios.criarTodas !== null || categoriasAlteradas}
        onClick={() => setConfirmacao("criarTodas")}
        title={bloqueios.criarTodas ?? (categoriasAlteradas ? "Salve as categorias antes de criar"
          : queFaltam > 0 ? `${queFaltam} parede(s) ou conjunto(s) sem elevação` : "Todas as paredes já têm elevação")}>
        Criar todas ({queFaltam})
      </Botao>
      <Botao variante="secundario"
        disabled={travado || aRenumerar === 0 || prefixosAlterados || categoriasAlteradas || bloqueios.renumerar !== null}
        onClick={() => setConfirmacao("renumerar")}
        title={bloqueios.renumerar ?? (categoriasAlteradas ? "Salve as categorias antes de renumerar"
          : prefixosAlterados ? "Salve os prefixos antes de renumerar" : "Todas as elevações vinculadas, com o prefixo do tipo da parede")}>
        Renumerar ({aRenumerar})
      </Botao>
      <SeparadorDeAcoes />
      <Botao variante={salvarPendente || proximoPasso ? "secundario" : "primario"} disabled={travado || comElevacao.length === 0}
        title="Depois de armar ou editar paredes, ajuste de novo"
        onClick={() => pedir({ tipo: "ajustarCrop", conjuntos: [] }, "Ajustando os crops")}>
        Ajustar crops ({comElevacao.length})
      </Botao>
    </>
  );

  const textosDaConfirmacao: Record<Confirmacao, { titulo: string; texto: string; rotulo: string; aoConfirmar: () => void }> = {
    criarTodas: {
      titulo: `Criar ${queFaltam} elevação(ões)?`,
      texto: "Uma elevação para cada parede dos tipos listados que ainda não tem (e para cada conjunto sem elevação), com o crop já ajustado. O marcador vai na planta do nível de cada parede.",
      rotulo: "Criar todas",
      aoConfirmar: () => pedir({ tipo: "criarTodas" }, "Criando as elevações"),
    },
    limpar: {
      titulo: "Limpar as elevações?",
      texto: [
        marcadoresVazios > 0 ? `Apaga ${marcadoresVazios} marcador(es) sem vista.` : "",
        vinculosQuebrados > 0
          ? `Solta ${vinculosQuebrados} conjunto(s) com elemento excluído: paredes excluídas saem; se a referência foi excluída, a elevação vai para "Sem vínculo" (vincule outra parede ou apague); se a elevação foi excluída, o conjunto fica sem elevação.`
          : "",
        "Não vincula nada nem apaga elevações que existem.",
      ].filter(Boolean).join(" "),
      rotulo: "Limpar",
      aoConfirmar: () => pedir({ tipo: "limpar" }, "Limpando"),
    },
    vincular: {
      titulo: `Vincular ${vinculaveis.length} elevação(ões)?`,
      texto: `Cada uma passa a ser a elevação da parede que mostra: ${vinculaveis.slice(0, 8).map((elevacao) => `${elevacao.nome} → ${elevacao.sugerida}`).join(", ")}${vinculaveis.length > 8 ? " e outras" : ""}.${semParede > 0 ? ` ${semParede} sem parede livre ficam na lista (Vincular parede ou Apagar).` : ""}`,
      rotulo: "Vincular",
      aoConfirmar: () => pedir({ tipo: "vincular" }, "Vinculando"),
    },
    renumerar: {
      titulo: `Renumerar ${aRenumerar} elevação(ões)?`,
      texto: `${numeracao.map((grupo) => `${grupo.prefixo}1 a ${grupo.prefixo}${grupo.quantidade}`).join(", ")}. Vale para todas as elevações vinculadas do projeto, visíveis ou não nesta vista.`,
      rotulo: "Renumerar",
      aoConfirmar: () => pedir({ tipo: "renumerar" }, "Renumerando"),
    },
  };

  const dialogo = confirmacao && textosDaConfirmacao[confirmacao];

  return (
    <JanelaDeConfiguracao
      titulo="Gerenciador de Elevações"
      subtitulo="JFS Forge · Alvenaria estrutural"
      selo={<Selo tom={conjuntos.length > 0 ? "destaque" : "neutro"}>{conjuntos.length} conjunto(s)</Selo>}
      grupos={grupos}
      itemAtual={secao}
      aoEscolher={setSecao}
      estado={estado}
      acoes={acoesDoRodape}
      sobreposicao={
        pergunta ? (
          <DialogoDeConfirmacao titulo={pergunta.titulo} texto="As paredes passam para a elevação da principal. Desfazer no Revit volta tudo."
            rotuloDeConfirmar={pergunta.rotuloDeConfirmar} aoConfirmar={responder} aoCancelar={cancelarPergunta}>
            <ul className={styles.linhasDaPergunta}>
              {pergunta.linhas.map((linha) => <li key={linha}>{linha}</li>)}
            </ul>
          </DialogoDeConfirmacao>
        ) : dialogo ? (
          <DialogoDeConfirmacao titulo={dialogo.titulo} texto={dialogo.texto} rotuloDeConfirmar={dialogo.rotulo}
            aoConfirmar={() => { setConfirmacao(null); dialogo.aoConfirmar(); }}
            aoCancelar={() => setConfirmacao(null)} />
        ) : apagando ? (
          <DialogoDeConfirmacao
            titulo={apagando.nomes.length === 1 ? `Apagar a elevação ${apagando.nomes[0]}?` : `Apagar ${apagando.nomes.length} elevações sem vínculo?`}
            texto={`${apagando.nomes.length === 1 ? "A vista e o marcador (se ficar vazio) saem" : `${apagando.nomes.slice(0, 12).join(", ")}${apagando.nomes.length > 12 ? " e outras" : ""}: as vistas e os marcadores que ficarem vazios saem`} do modelo. Desfazer no Revit volta.`}
            rotuloDeConfirmar={apagando.nomes.length === 1 ? "Apagar a elevação" : "Apagar as elevações"}
            aoConfirmar={() => {
              const alvo = apagando;
              setApagando(null);
              pedir(alvo.elevacoes === "semVinculo" ? { tipo: "apagarSemVinculo" } : { tipo: "apagarElevacoes", elevacoes: alvo.elevacoes }, "Apagando");
            }}
            aoCancelar={() => setApagando(null)}
          />
        ) : desfazendo ? (
          <DialogoDeConfirmacao
            titulo="Desfazer o conjunto?"
            texto="O vínculo entre as paredes e a elevação sai do projeto. A elevação e as paredes continuam no modelo."
            rotuloDeConfirmar="Desfazer"
            aoConfirmar={() => { const alvo = desfazendo; setDesfazendo(null); pedir({ tipo: "remover", conjunto: alvo.id }, "Desfazendo o conjunto"); }}
            aoCancelar={() => setDesfazendo(null)}
          />
        ) : notificacao && <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} />
      }
    >
      {secao === "elevacoes" ? (
        <>
          <Grupo titulo="Novo conjunto"
            descricao="Escolha no Revit a parede de referência (o marcador fica do lado de dentro dela) e depois as paredes alinhadas que entram na mesma elevação. Só paredes alinhadas com a referência podem ser escolhidas.">
            <div className={styles.barra}>
              <Botao variante="secundario" disabled={travado}
                onClick={() => pedir({ tipo: "novoConjunto", criarElevacao: criarJunto }, "Escolhendo o conjunto")}>
                {ocupado === "Escolhendo o conjunto" ? "Escolhendo no Revit…" : "Novo conjunto"}
              </Botao>
              <label className={styles.opcao}>
                <Interruptor ligado={criarJunto} aoMudar={setCriarJunto} rotuloAcessivel="Criar a elevação junto" />
                Criar a elevação junto
              </label>
            </div>
          </Grupo>

          {(semVinculo.length > 0 || semElevacao.length > 0) && (
            <Aviso tom="informacao" titulo="Pendências">
              <div className={styles.pendencias}>
                {semVinculo.length > 0 && (
                  <div className={styles.pendencia}>
                    <span>
                      {semVinculo.length} elevação(ões) sem vínculo (feitas antes ou à mão).
                      {vinculaveis.length > 0 ? ` ${vinculaveis.length} o Vincular do rodapé liga sozinho.` : ""}
                      {semParede > 0 ? ` ${semParede} sem parede livre: Vincular parede ou Apagar na lista.` : ""}
                    </span>
                    <Botao variante="texto" disabled={travado}
                      title="Apaga as elevações de parede que não estão vinculadas a nenhuma parede"
                      onClick={() => setApagando({ nomes: semVinculo.map((elevacao) => elevacao.nome), elevacoes: "semVinculo" })}>
                      Apagar todas
                    </Botao>
                  </div>
                )}
                {semElevacao.length > 0 && (
                  <div className={styles.pendencia}>
                    <span>{semElevacao.length} conjunto(s) ainda sem elevação.</span>
                    <Botao variante="texto" disabled={travado}
                      onClick={() => pedir({ tipo: "criarElevacao", conjuntos: semElevacao.map((conjunto) => conjunto.id) }, "Criando elevações")}>
                      Criar as desses conjuntos
                    </Botao>
                  </div>
                )}
              </div>
            </Aviso>
          )}

          <Grupo titulo="Conjuntos">
            {conjuntos.length + semVinculo.length > 0 && (
              <div className={styles.busca}>
                <EntradaDeTexto valor={busca} aoMudar={setBusca} rotuloAcessivel="Buscar elevação ou parede" />
                {busca ? (
                  <Botao variante="texto" onClick={() => setBusca("")}>Limpar busca</Botao>
                ) : (
                  <span className={styles.detalhe}>Busque pelo nome da elevação, da parede ou do tipo</span>
                )}
                {busca && (
                  <span className={styles.detalhe}>
                    {conjuntosNaLista.length + avulsasNaLista.length} de {conjuntos.length + semVinculo.length}
                  </span>
                )}
              </div>
            )}
            {conjuntos.length + semVinculo.length === 0 ? (
              <p className={styles.vazio}>Nenhum conjunto ainda. Crie todas as elevações, um conjunto, ou detecte os vínculos das elevações que já existem.</p>
            ) : conjuntosNaLista.length === 0 && avulsasNaLista.length === 0 ? (
              <p className={styles.vazio}>Nenhum conjunto com "{busca.trim()}".</p>
            ) : incluidosNaLista.length === 0 && avulsasNaLista.length === 0 ? (
              <p className={styles.vazio}>Nenhum conjunto das categorias incluídas{busca ? ` com "${busca.trim()}"` : ""}.</p>
            ) : tabelaDeConjuntos(incluidosNaLista, avulsasNaLista)}
            {foraNaLista.length > 0 && (
              <>
                <button type="button" className={styles.recolhivel} aria-expanded={verForaDasCategorias}
                  onClick={() => setVerForaDasCategorias(!verForaDasCategorias)}>
                  <span className={`${styles.seta} ${verForaDasCategorias ? styles.aberta : ""}`} aria-hidden>▸</span>
                  Fora das categorias incluídas ({foraNaLista.length})
                  <span className={styles.detalhe}>a parede de referência é de uma categoria que não entra</span>
                </button>
                {verForaDasCategorias && tabelaDeConjuntos(foraNaLista)}
              </>
            )}
          </Grupo>
        </>
      ) : secao === "numeracao" ? (
        <>
          <Grupo titulo="Tipos de parede"
            descricao="O prefixo do nome da elevação vem do tipo da parede de referência. Cada prefixo conta do 1 (PAR1, PAR2… PLAT1, PLAT2…). Vazio volta ao padrão.">
            <p className={`${styles.vazio} ${styles.dica}`}>
              Entram as paredes das categorias {incluidas.length > 0 ? incluidas.join(", ") : "(nenhuma incluída)"}, pelo comentário de tipo.{" "}
              <button type="button" className={styles.link} onClick={() => setSecao("categorias")}>Categorias de parede</button>
            </p>
            {tipos.length === 0 ? (
              <p className={styles.vazio}>Nenhuma parede das categorias incluídas no projeto.</p>
            ) : (
              <Tabela>
                <thead>
                  <tr>
                    <TituloDeColuna>Tipo</TituloDeColuna>
                    <TituloDeColuna ajuda="Paredes deste tipo no projeto">Paredes</TituloDeColuna>
                    <TituloDeColuna ajuda="Paredes deste tipo que já estão numa elevação">Com elevação</TituloDeColuna>
                    <TituloDeColuna ajuda="Início do nome das elevações (PAR → PAR1, PAR2…)">Prefixo</TituloDeColuna>
                  </tr>
                </thead>
                <tbody>
                  {tipos.map((tipo) => (
                    <tr key={tipo.tipo}>
                      <Celula>
                        <span>{tipo.tipo}</span>
                        {incluidas.length > 1 && <span className={styles.etiqueta}>{tipo.categoria}</span>}
                      </Celula>
                      <Celula>{tipo.paredes}</Celula>
                      <Celula>
                        <span className={`${styles.situacao} ${tipo.comElevacao < tipo.paredes ? styles.aviso : styles.ok}`}>
                          {tipo.comElevacao} de {tipo.paredes}
                        </span>
                      </Celula>
                      <Celula>
                        <div className={`${styles.prefixo} ${prefixoAlterado(tipo) ? styles.alterado : ""}`}>
                          <EntradaDeTexto valor={prefixoNaTela(tipo)} invalida={prefixoInvalido(tipo)}
                            rotuloAcessivel={`Prefixo de ${tipo.tipo}`}
                            aoMudar={(valor) => setEdicoes({ ...edicoes, [tipo.tipo]: valor })} />
                          {prefixoNaTela(tipo).trim() === "" && <span className={styles.detalhe}>padrão {tipo.prefixoDeFabrica}</span>}
                        </div>
                      </Celula>
                    </tr>
                  ))}
                </tbody>
              </Tabela>
            )}
            {!prefixosValidos && <p className={`${styles.vazio} ${styles.dica}`}>O Revit não aceita {"\\ : { } [ ] | ; < > ? ` ~"} em nome de vista.</p>}
          </Grupo>

          <Grupo titulo="Renumerar"
            descricao="Todas as elevações vinculadas do projeto, visíveis ou não na vista aberta. Em cada prefixo: primeiro as de paredes horizontais, de cima para baixo e da esquerda para a direita; depois as de paredes verticais, da esquerda para a direita e de baixo para cima.">
            <div className={styles.bloco}>
              {numeracao.length === 0 ? (
                <p className={styles.apagado}>Nenhuma elevação vinculada para renumerar.</p>
              ) : (
                <ul className={styles.numeracao}>
                  {numeracao.map((grupo) => (
                    <li key={grupo.prefixo}>
                      <strong>{grupo.prefixo}</strong>
                      <span>{grupo.quantidade} elevação(ões) · {grupo.prefixo}1 a {grupo.prefixo}{grupo.quantidade}</span>
                      <span className={styles.detalhe}>{grupo.tipos.join(", ")}</span>
                    </li>
                  ))}
                </ul>
              )}
              {semVinculo.length > 0 && (
                <span className={styles.detalhe}>{semVinculo.length} elevação(ões) sem vínculo: resolva antes de renumerar.</span>
              )}
              <span className={styles.detalhe}>
                Renumere pelo botão Renumerar do rodapé.{prefixosAlterados ? " Salve os prefixos antes." : ""}
                {bloqueios.renumerar ? ` ${bloqueios.renumerar}` : ""}
              </span>
            </div>
          </Grupo>
        </>
      ) : secao === "categorias" ? (
        <Grupo titulo="Categorias de parede"
          descricao="A categoria de uma parede vem do Comentários de tipo do tipo dela (sem diferença de maiúsculas, acentos e espaços nas pontas). Só as paredes de categorias incluídas entram na lista de tipos, em Criar todas e na renumeração. Estrutural e Vedação vêm de fábrica: o comentário e o incluir mudam, mas elas não saem.">
          <Tabela>
            <thead>
              <tr>
                <TituloDeColuna>Categoria</TituloDeColuna>
                <TituloDeColuna ajuda="O texto procurado no parâmetro Comentários de tipo do tipo da parede">Comentário de tipo</TituloDeColuna>
                <TituloDeColuna ajuda="Ligado: as paredes desta categoria entram no Gerenciador">Incluir</TituloDeColuna>
                <TituloDeColuna ajuda="Paredes do projeto que esta categoria acha (com o comentário salvo)">Paredes</TituloDeColuna>
                <TituloDeColuna rotuloAcessivel="Ações" />
              </tr>
            </thead>
            <tbody>
              {categorias.map((categoria) => {
                const salva = categoriasSalvas.find((item) => item.id === categoria.id);
                return (
                  <tr key={categoria.id}>
                    <Celula>
                      {categoria.padrao ? (
                        <span>{categoria.nome}</span>
                      ) : (
                        <div className={`${styles.prefixo} ${salva?.nome !== categoria.nome ? styles.alterado : ""}`}>
                          <EntradaDeTexto valor={categoria.nome} invalida={!normalizar(categoria.nome)}
                            rotuloAcessivel="Nome da categoria" aoMudar={(nome) => mudarCategoria(categoria.id, { nome })} />
                        </div>
                      )}
                    </Celula>
                    <Celula>
                      <div className={`${styles.prefixo} ${salva?.comentario !== categoria.comentario ? styles.alterado : ""}`}>
                        <EntradaDeTexto valor={categoria.comentario} invalida={!normalizar(categoria.comentario)}
                          rotuloAcessivel={`Comentário de tipo de ${categoria.nome || "nova categoria"}`}
                          aoMudar={(comentario) => mudarCategoria(categoria.id, { comentario })} />
                      </div>
                    </Celula>
                    <Celula>
                      <Interruptor ligado={categoria.incluir} rotuloAcessivel={`Incluir ${categoria.nome || "nova categoria"}`}
                        aoMudar={(incluir) => mudarCategoria(categoria.id, { incluir })} />
                    </Celula>
                    <Celula>{salva ? salva.paredes : <span className={styles.apagado}>—</span>}</Celula>
                    <Celula>
                      {!categoria.padrao && (
                        <BotaoIcone rotulo="Apagar a categoria" tom="perigo" disabled={travado}
                          onClick={() => setCategoriasEditadas(categorias.filter((item) => item.id !== categoria.id))}>
                          ✕
                        </BotaoIcone>
                      )}
                    </Celula>
                  </tr>
                );
              })}
            </tbody>
          </Tabela>
          <div className={styles.barra}>
            <Botao variante="secundario" disabled={travado} onClick={novaCategoria}>+ Nova categoria</Botao>
            {categoriasAlteradas && (
              <Botao variante="texto" disabled={travado} onClick={() => setCategoriasEditadas(null)}>Descartar alterações</Botao>
            )}
          </div>
          {problemaDeCategorias && categoriasAlteradas && <p className={`${styles.vazio} ${styles.dica}`}>{problemaDeCategorias}</p>}
          {semCategoria > 0 && (
            <NotaDeRodape>
              {semCategoria} parede(s) do projeto sem categoria (comentário de tipo vazio ou que nenhuma categoria procura) ficam de fora.
            </NotaDeRodape>
          )}
        </Grupo>
      ) : (
        <>
          <Grupo titulo="Ajustar crop"
            descricao="Enquadra tudo o que as detecções do plugin acham nas paredes (blocos, aço horizontal, portas, janelas, pilaretes), mais as margens. Depois de armar ou editar paredes, ajuste de novo.">
            <Campo rotulo="Elevações selecionadas no Revit"
              ajuda="As vistas selecionadas no navegador ou os marcadores; sem seleção, a vista ativa se for uma elevação; senão, escolha os marcadores. Elevação sem vínculo é ligada à parede que mostra.">
              <Botao variante="secundario" disabled={travado}
                onClick={() => pedir({ tipo: "ajustarSelecionadas" }, "Ajustando as selecionadas")}>
                Ajustar selecionadas
              </Botao>
            </Campo>
          </Grupo>

          <Grupo titulo="Visibilidade">
            <Campo rotulo="Ocultar o crop" ajuda="Esconde o contorno do crop em todas as elevações do projeto que estão com crop ativo.">
              <Botao variante="secundario" disabled={travado} onClick={() => pedir({ tipo: "ocultarCrop" }, "Ocultando os crops")}>
                Ocultar em todas
              </Botao>
            </Campo>
          </Grupo>

          <Grupo titulo="Margens do crop" descricao="Espaço em volta dos elementos das paredes, para cotas e tags. Valem para todas as elevações do projeto.">
            <Campo rotulo="Laterais" idDoControle={idLateral} alterado={margens.lateralCm !== margensSalvas.lateralCm}>
              <EntradaNumerica id={idLateral} valor={margens.lateralCm} unidade="cm" invalida={!margensValidas}
                aoMudar={(valor) => setMargens({ ...margens, lateralCm: valor })} />
            </Campo>
            <Campo rotulo="Em cima" idDoControle={idSuperior} alterado={margens.superiorCm !== margensSalvas.superiorCm}>
              <EntradaNumerica id={idSuperior} valor={margens.superiorCm} unidade="cm" invalida={!margensValidas}
                aoMudar={(valor) => setMargens({ ...margens, superiorCm: valor })} />
            </Campo>
            <Campo rotulo="Embaixo" idDoControle={idInferior} alterado={margens.inferiorCm !== margensSalvas.inferiorCm}
              erro={margensValidas ? undefined : "Use de 0 a 500 cm."}>
              <EntradaNumerica id={idInferior} valor={margens.inferiorCm} unidade="cm" invalida={!margensValidas}
                aoMudar={(valor) => setMargens({ ...margens, inferiorCm: valor })} />
            </Campo>
            <NotaDeRodape>As margens novas valem a partir do próximo ajuste.</NotaDeRodape>
          </Grupo>
        </>
      )}
    </JanelaDeConfiguracao>
  );
}

type LinhaDaLista = { conjunto?: Conjunto; avulsa?: ElevacaoSemVinculo };

/** Conjuntos e elevações sem vínculo numa lista só, pela ordem de {@link ordemDosConjuntos}. */
function misturar(conjuntos: Conjunto[], avulsas: ElevacaoSemVinculo[]): LinhaDaLista[] {
  const comoConjunto = (avulsa: ElevacaoSemVinculo): Conjunto =>
    ({ id: "", elevacao: { id: avulsa.id, nome: avulsa.nome }, situacao: "ok", paredes: [], incluido: true });
  return [
    ...conjuntos.map((conjunto) => ({ linha: { conjunto }, chave: conjunto })),
    ...avulsas.map((avulsa) => ({ linha: { avulsa }, chave: comoConjunto(avulsa) })),
  ].sort((a, b) => ordemDosConjuntos(a.chave, b.chave)).map((item) => item.linha);
}

/** Elevação sem vínculo: abrir no Revit e escolher a parede dela (o conjunto nasce com esta elevação). */
function LinhaSemVinculo(props: {
  elevacao: ElevacaoSemVinculo;
  travado: boolean;
  pedir: (mensagem: MensagemParaORevit, rotulo: string) => void;
  aoApagar: () => void;
}) {
  const { elevacao, travado, pedir } = props;
  return (
    <tr>
      <Celula>
        <button type="button" className={styles.link} disabled={travado} title="Abrir a elevação (depois, Vincular parede escolhe nela)"
          onClick={() => pedir({ tipo: "abrirElevacao", elevacao: elevacao.id }, "Abrindo a elevação")}>
          {elevacao.nome}
        </button>
      </Celula>
      <Celula>
        <span className={styles.apagado}>
          {!elevacao.sugerida ? "nenhuma parede reconhecida"
            : elevacao.vinculavel ? `parece mostrar ${elevacao.sugerida}`
            : `parece mostrar ${elevacao.sugerida}, que já tem elevação`}
        </span>
      </Celula>
      <Celula>
        <span className={`${styles.situacao} ${elevacao.vinculavel ? styles.aviso : styles.erro}`}
          title={elevacao.vinculavel ? "O Vincular do rodapé liga esta elevação" : "Vincule uma parede ou apague"}>
          {elevacao.vinculavel ? "Sem vínculo" : "Sem parede"}
        </span>
      </Celula>
      <Celula>
        <div className={styles.acoes}>
          <Botao variante="texto" disabled={travado} title="Escolher no Revit a parede desta elevação"
            onClick={() => pedir({ tipo: "vincularParede", elevacao: elevacao.id }, "Escolhendo a parede")}>
            Vincular parede
          </Botao>
          <Botao variante="texto" disabled={travado} onClick={props.aoApagar}>
            Apagar
          </Botao>
        </div>
      </Celula>
    </tr>
  );
}

function LinhaDoConjunto(props: {
  conjunto: Conjunto;
  travado: boolean;
  pedir: (mensagem: MensagemParaORevit, rotulo: string) => void;
  aoDesfazer: () => void;
  aoApagar: (elevacao: { id: number; nome: string }) => void;
}) {
  const { conjunto, travado, pedir } = props;
  const situacao = textoDaSituacao[conjunto.situacao];
  const temElevacao = conjunto.elevacao !== null && conjunto.situacao !== "elevacaoExcluida";
  const podeCriar = !temElevacao && conjunto.situacao !== "referenciaExcluida";
  /** A parede de referência foi apagada e a elevação ficou: vincular outra parede a ela, ou apagá-la. */
  const semParede = temElevacao && conjunto.situacao === "referenciaExcluida" ? conjunto.elevacao! : null;

  return (
    <tr>
      <Celula>
        {temElevacao ? (
          <button type="button" className={styles.link} disabled={travado} title="Abrir a elevação"
            onClick={() => pedir({ tipo: "abrir", conjunto: conjunto.id }, "Abrindo a elevação")}>
            {conjunto.elevacao!.nome}
          </button>
        ) : (
          <span className={styles.apagado}>—</span>
        )}
      </Celula>
      <Celula>
        <ul className={styles.paredes}>
          {conjunto.paredes.map((parede) => (
            <li key={parede.id} className={parede.existe ? undefined : styles.excluida} title={parede.detalhe}>
              <span className={styles.marca}>{parede.referencia ? "★" : "↔"}</span>
              <span>{parede.rotulo}</span>
              {!parede.existe && <span className={styles.detalhe}>{parede.detalhe}</span>}
              {!parede.referencia && (
                <BotaoIcone rotulo="Tirar do conjunto" tom="perigo" pequeno disabled={travado}
                  onClick={() => pedir({ tipo: "removerParede", conjunto: conjunto.id, parede: parede.id }, "Tirando a parede")}>
                  ×
                </BotaoIcone>
              )}
            </li>
          ))}
        </ul>
      </Celula>
      <Celula>
        <span className={`${styles.situacao} ${styles[situacao.tom]}`}>{situacao.texto}</span>
      </Celula>
      <Celula>
        <div className={styles.acoes}>
          {semParede ? (
            <>
              <Botao variante="texto" disabled={travado}
                title="Escolher no Revit a parede que esta elevação passa a mostrar (as outras paredes continuam)"
                onClick={() => pedir({ tipo: "vincularParede", elevacao: semParede.id }, "Escolhendo a parede")}>
                Vincular parede
              </Botao>
              <Botao variante="texto" disabled={travado} onClick={() => props.aoApagar(semParede)}>
                Apagar elevação
              </Botao>
            </>
          ) : (
            <>
              {temElevacao ? (
                <Botao variante="texto" disabled={travado}
                  onClick={() => pedir({ tipo: "ajustarCrop", conjuntos: [conjunto.id] }, "Ajustando o crop")}>
                  Ajustar crop
                </Botao>
              ) : podeCriar && (
                <Botao variante="texto" disabled={travado}
                  onClick={() => pedir({ tipo: "criarElevacao", conjuntos: [conjunto.id] }, "Criando a elevação")}>
                  Criar elevação
                </Botao>
              )}
              <Botao variante="texto" disabled={travado}
                title="Anexar paredes: escolher no Revit paredes alinhadas para este conjunto"
                onClick={() => pedir({ tipo: "adicionarParedes", conjunto: conjunto.id }, "Escolhendo as paredes")}>
                + Paredes
              </Botao>
              <Botao variante="texto" disabled={travado} title="Escolher no Revit o marcador da elevação deste conjunto"
                onClick={() => pedir({ tipo: "vincularElevacao", conjunto: conjunto.id }, "Escolhendo o marcador")}>
                Vincular
              </Botao>
            </>
          )}
          <BotaoIcone rotulo="Mostrar as paredes no Revit" disabled={travado}
            onClick={() => pedir({ tipo: "mostrar", conjunto: conjunto.id }, "Mostrando as paredes")}>
            ⌖
          </BotaoIcone>
          <BotaoIcone rotulo="Desfazer o conjunto" tom="perigo" disabled={travado} onClick={props.aoDesfazer}>
            ✕
          </BotaoIcone>
        </div>
      </Celula>
    </tr>
  );
}
