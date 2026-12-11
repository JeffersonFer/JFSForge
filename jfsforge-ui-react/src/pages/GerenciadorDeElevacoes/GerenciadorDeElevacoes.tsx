import { useCallback, useEffect, useId, useState, type ReactNode } from "react";
import {
  Aviso, Botao, BotaoIcone, Campo, Celula, DialogoDeConfirmacao, EntradaDeTexto, EntradaNumerica, Grupo, Interruptor,
  JanelaCarregando, JanelaDeConfiguracao, NotaDeRodape, Notificacao, Selo, SeparadorDeAcoes, Tabela, TituloDeColuna,
  type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import styles from "./GerenciadorDeElevacoes.module.css";
import { SecaoDeFolhas } from "./SecaoDeFolhas";
import { SecaoDePadroes } from "./SecaoDePadroes";
import { SecaoDeRegrasDeDetalhe } from "./SecaoDeRegrasDeDetalhe";
import { comoORevit, problemaComPrefixos } from "./regrasDeDetalhe";
import type {
  Bloqueios, CategoriaDeParede, Conjunto, ElevacaoDeDetalhe, FiltroDeDetalhes, Folhas, ParedeDoConjunto, ElevacaoSemVinculo, GrupoDeNumeracao, Margens, MensagemDoRevit, MensagemParaORevit, Situacao, TipoDeParede,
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

type Secao = "elevacoes" | "numeracao" | "crop" | "folhas" | "categorias" | "detalhes" | "padroes";
const grupos = [{
  titulo: "Gerenciador",
  itens: [
    { id: "elevacoes" as Secao, titulo: "Elevações" },
    { id: "numeracao" as Secao, titulo: "Tipos e numeração" },
    { id: "crop" as Secao, titulo: "Crop" },
    { id: "folhas" as Secao, titulo: "Folhas" },
  ],
}, {
  titulo: "Avançado",
  itens: [
    { id: "categorias" as Secao, titulo: "Categorias de parede" },
    { id: "detalhes" as Secao, titulo: "Elevações de detalhe" },
    { id: "padroes" as Secao, titulo: "Restaurar padrões" },
  ],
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
type Confirmacao = "limpar" | "vincular" | "criarTodas" | "renumerar" | "renumerarLegado";

export function GerenciadorDeElevacoes() {
  const [carregando, setCarregando] = useState(true);
  const [ocupado, setOcupado] = useState<string | null>(null);
  const [secao, setSecao] = useState<Secao>("elevacoes");
  const [conjuntos, setConjuntos] = useState<Conjunto[]>([]);
  const [tipos, setTipos] = useState<TipoDeParede[]>([]);
  const [numeracao, setNumeracao] = useState<GrupoDeNumeracao[]>([]);
  const [queFaltam, setQueFaltam] = useState(0);
  const [bloqueios, setBloqueios] = useState<Bloqueios>({ conferir: null, vincular: null, criarTodas: null, renumerar: null });
  const [marcadoresVazios, setMarcadoresVazios] = useState(0);
  const [vinculosQuebrados, setVinculosQuebrados] = useState(0);
  const [semVinculo, setSemVinculo] = useState<ElevacaoSemVinculo[]>([]);
  const [detalhes, setDetalhes] = useState<ElevacaoDeDetalhe[]>([]);
  const [paredesSemElevacao, setParedesSemElevacao] = useState<ParedeDoConjunto[]>([]);
  const [verParedes, setVerParedes] = useState(true);
  const [verDetalhes, setVerDetalhes] = useState(true);
  const [regrasSalvas, setRegrasSalvas] = useState<string[]>([]);
  const [folhas, setFolhas] = useState<Folhas | null>(null);
  const [filtroDeDetalhes, setFiltroDeDetalhes] = useState<FiltroDeDetalhes>({ ativo: false, vistas: 0, problema: null });
  /** Elevação de detalhe sendo renomeada na lista (o texto em edição). */
  const [renomeando, setRenomeando] = useState<{ id: number; nome: string } | null>(null);
  /** "Ver na lista": as linhas com o nome fora das regras piscam por um instante. */
  const [destacarForaDasRegras, setDestacarForaDasRegras] = useState(false);
  /** As regras em edição, ainda não salvas; null = iguais às do projeto. */
  const [regrasEditadas, setRegrasEditadas] = useState<string[] | null>(null);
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
        setDetalhes(mensagem.elevacoesDeDetalhe);
        setRegrasSalvas(mensagem.regrasDeDetalhe);
        setFiltroDeDetalhes(mensagem.filtroDeDetalhes);
        setFolhas(mensagem.folhas);
        setParedesSemElevacao(mensagem.paredesSemElevacao);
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
    pedir({ tipo: "responder" }, pergunta?.rotuloDeConfirmar ?? "Confirmando");
  };

  if (carregando) return <JanelaCarregando texto="Lendo as elevações do projeto…" />;

  const semElevacao = conjuntos.filter((conjunto) => conjunto.situacao === "semElevacao");
  const comElevacao = conjuntos.filter((conjunto) => conjunto.elevacao);
  /** Vinculadas longe da face da parede (o plugin cria a 0,25 cm): aviso para conferir, não trava nada. */
  const afastadas = conjuntos.filter((conjunto) => conjunto.afastamentoSuspeito && conjunto.elevacao);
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
  const paredesNaLista = paredesSemElevacao.filter((parede) => !termo || [parede.rotulo, parede.detalhe]
    .some((texto) => normalizar(texto).includes(termo)));
  const detalhesNaLista = detalhes.filter((elevacao) => !termo || normalizar(elevacao.nome).includes(termo));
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
  /** Elevações sem vínculo que o usuário ainda não conferiu (de detalhe ou de parede?): travam as etapas. */
  /** Elevações sem vínculo ou de detalhe pelo nome que o usuário ainda não conferiu: travam as etapas. */
  const novas: { id: number; nome: string; detalhe: boolean }[] = [
    ...semVinculo.filter((elevacao) => elevacao.nova).map((elevacao) => ({ id: elevacao.id, nome: elevacao.nome, detalhe: false })),
    ...detalhes.filter((elevacao) => elevacao.nova).map((elevacao) => ({ id: elevacao.id, nome: elevacao.nome, detalhe: true })),
  ];
  const novasDeParede = novas.filter((elevacao) => !elevacao.detalhe);
  const regras = regrasEditadas ?? regrasSalvas;
  const regrasAlteradas = regrasEditadas !== null;
  /** Como o filtro "contém" do Revit compara: só sem diferença de maiúsculas (acentos contam). */
  const problemaDasRegras = regras.some((regra) => !regra.trim()) ? "Toda regra precisa de um texto."
    : new Set(regras.map(comoORevit)).size < regras.length ? "Duas regras com o mesmo texto."
    : problemaComPrefixos(regras, tipos.map((tipo) => tipo.prefixo));
  /** Detalhes só pela marca "É detalhe": o filtro vermelho e as folhas não os reconhecem pelo nome. */
  const foraDasRegras = detalhes.filter((elevacao) => elevacao.regra === null);
  /** Nome sugerido para entrar na primeira regra: "Detalhe - <nome>". */
  const nomeSugerido = (nome: string) => {
    const regra = regrasSalvas[0]?.trim();
    return regra ? `${regra.charAt(0).toUpperCase()}${regra.slice(1)} - ${nome}` : nome;
  };
  /** Vai até a lista de detalhes (aberta, sem busca) e destaca as linhas que precisam de nome ou regra. */
  const verDetalhesForaDasRegras = () => {
    setSecao("elevacoes");
    setBusca("");
    setVerDetalhes(true);
    setDestacarForaDasRegras(true);
    window.setTimeout(() => setDestacarForaDasRegras(false), 2400);
    window.requestAnimationFrame(() => window.requestAnimationFrame(() =>
      document.getElementById("lista-de-detalhes")?.scrollIntoView({ behavior: "smooth", block: "start" })));
  };
  const salvarRegras = () => {
    setRegrasEditadas(null);
    pedir({ tipo: "salvarRegrasDeDetalhe", regras: regras.map((regra) => regra.trim()) }, "Salvando as regras");
  };

  const semParede = semVinculo.length - vinculaveis.length;
  const aRenumerar = numeracao.reduce((soma, grupo) => soma + grupo.quantidade, 0);

  const prefixoNaTela = (tipo: TipoDeParede) => edicoes[tipo.tipo] ?? tipo.prefixo;
  const prefixoAlterado = (tipo: TipoDeParede) => prefixoNaTela(tipo).trim() !== tipo.prefixo;
  const prefixoInvalido = (tipo: TipoDeParede) => caracteresProibidos.test(prefixoNaTela(tipo));
  const prefixosAlterados = tipos.some(prefixoAlterado);
  /** Um prefixo novo cujos nomes (PAR1, PAR2...) uma regra de detalhe pegaria: as elevações virariam detalhe. */
  const problemaDosPrefixos = problemaComPrefixos(regrasSalvas, tipos.map(prefixoNaTela));
  const prefixosValidos = !tipos.some(prefixoInvalido) && problemaDosPrefixos === null;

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

  /**
   * O que o projeto precisa, na ordem das etapas, calculado ao abrir (e a cada estado novo do Revit): cada passo diz
   * quanto falta, se o anterior ainda o trava e traz o botão que o resolve. O primeiro passo livre é o principal.
   */
  const passos: { chave: string; titulo: string; texto: string; pendente: boolean; bloqueio: string | null; acao: (principal: boolean) => ReactNode }[] = [
    {
      chave: "conferir",
      titulo: novas.length > 0 ? `Conferir ${novas.length} elevação(ões) nova(s)` : "Elevações novas conferidas",
      texto: novas.length > 0
        ? [
            novasDeParede.length > 0 ? `${novasDeParede.map((elevacao) => elevacao.nome).join(", ")}.` : "",
            novas.length > novasDeParede.length
              ? `Já são detalhe pelo nome: ${novas.filter((elevacao) => elevacao.detalhe).map((elevacao) => elevacao.nome).join(", ")}.`
              : "",
            novasDeParede.length > 0
              ? 'Marque na lista com "É detalhe" as que não são elevação de parede (detalhes, fachadas) e confirme; se nenhuma for, só confirme.'
              : "Confirme que não há outros detalhes.",
          ].filter(Boolean).join(" ")
        : "Nenhuma elevação nova desde a última conferência.",
      pendente: novas.length > 0,
      bloqueio: null,
      acao: (principal) => (
        <>
          <Botao variante={principal ? "primario" : "secundario"} disabled={travado}
            onClick={() => pedir({ tipo: "conferirElevacoes", elevacoes: novas.map((elevacao) => elevacao.id) }, "Conferindo")}>
            {novasDeParede.length === 0 ? "Confirmar: não há outros detalhes"
              : novasDeParede.length === 1 && novas.length === 1 ? "Confirmar: não é detalhe" : "Confirmar: as demais não são detalhe"}
          </Botao>
          {novasDeParede.length > 0 && (
            <Botao variante="secundario" disabled={travado}
              title={`Marca como detalhe: ${novasDeParede.map((elevacao) => elevacao.nome).join(", ")}`}
              onClick={() => pedir({ tipo: "conferirComoDetalhe", elevacoes: novas.map((elevacao) => elevacao.id) }, "Conferindo")}>
              {novasDeParede.length === 1 ? "Confirmar: é detalhe" : "Confirmar: todas são detalhe"}
            </Botao>
          )}
        </>
      ),
    },
    {
      chave: "limpar",
      titulo: aLimpar > 0 ? `Limpar ${aLimpar} item(ns)` : "Nada a limpar",
      texto: aLimpar > 0
        ? `${marcadoresVazios} marcador(es) vazio(s) · ${vinculosQuebrados} conjunto(s) com parede ou elevação excluída`
        : "Nenhum marcador vazio nem conjunto com elemento excluído.",
      pendente: aLimpar > 0,
      bloqueio: null,
      acao: (principal) => (
        <Botao variante={principal ? "primario" : "secundario"} disabled={travado} onClick={() => setConfirmacao("limpar")}>Limpar</Botao>
      ),
    },
    {
      chave: "vincular",
      titulo: vinculaveis.length > 0 ? `Vincular ${vinculaveis.length} elevação(ões) à parede que mostram` : "Nenhuma elevação a vincular sozinha",
      texto: vinculaveis.length > 0
        ? vinculaveis.slice(0, 6).map((elevacao) => `${elevacao.nome} → ${elevacao.sugerida}`).join(" · ") + (vinculaveis.length > 6 ? " …" : "")
        : "Elevações sem vínculo que mostram uma parede livre são ligadas aqui.",
      pendente: vinculaveis.length > 0,
      bloqueio: bloqueios.vincular,
      acao: (principal) => (
        <Botao variante={principal ? "primario" : "secundario"} disabled={travado || bloqueios.vincular !== null}
          onClick={() => setConfirmacao("vincular")}>Vincular</Botao>
      ),
    },
    {
      chave: "nomeDosDetalhes",
      titulo: foraDasRegras.length > 0
        ? `Resolver o nome de ${foraDasRegras.length} elevação(ões) de detalhe`
        : "Todos os detalhes estão nas regras",
      texto: foraDasRegras.length > 0
        ? `${foraDasRegras.map((elevacao) => elevacao.nome).join(", ")}: o nome não tem nenhum texto das regras (o filtro vermelho e as folhas não as reconhecem). Na lista Elevações de detalhe: Renomear ou Criar regra.`
        : "Cada elevação de detalhe tem no nome um texto das regras.",
      pendente: foraDasRegras.length > 0,
      bloqueio: null,
      acao: (principal) => (
        <Botao variante={principal ? "primario" : "secundario"} onClick={verDetalhesForaDasRegras}>
          Ver na lista
        </Botao>
      ),
    },
    {
      chave: "semParede",
      titulo: semParede > 0 ? `Resolver ${semParede} elevação(ões) sem parede` : "Nenhuma elevação sem parede",
      texto: semParede > 0
        ? "Na lista, em cada uma: Vincular parede, É detalhe ou Apagar."
        : "Toda elevação sem vínculo mostra uma parede livre.",
      pendente: semParede > 0,
      bloqueio: null,
      acao: () => (
        <Botao variante="texto" disabled={travado || novas.length > 0} title={bloqueios.conferir ?? "Apaga todas as elevações sem vínculo"}
          onClick={() => setApagando({ nomes: semVinculo.map((elevacao) => elevacao.nome), elevacoes: "semVinculo" })}>
          Apagar todas
        </Botao>
      ),
    },
    {
      chave: "criar",
      titulo: queFaltam > 0 ? `Criar ${queFaltam} elevação(ões)` : "Todas as paredes têm elevação",
      texto: queFaltam > 0
        ? [
            paredesSemElevacao.length > 0 ? `${paredesSemElevacao.length} parede(s) sem elevação (lista "Paredes sem elevação": crie ou vincule uma a uma)` : "",
            semElevacao.length > 0 ? `${semElevacao.length} conjunto(s) sem elevação` : "",
          ].filter(Boolean).join(" · ")
        : "Cada parede das categorias incluídas está num conjunto com elevação.",
      pendente: queFaltam > 0,
      bloqueio: categoriasAlteradas ? "Salve as categorias antes de criar" : bloqueios.criarTodas,
      acao: (principal) => (
        <Botao variante={principal ? "primario" : "secundario"} disabled={travado || bloqueios.criarTodas !== null || categoriasAlteradas}
          onClick={() => setConfirmacao("criarTodas")}>Criar todas</Botao>
      ),
    },
    ...(folhas?.inicial != null ? [{
      chave: "folhas",
      titulo: folhas.foraDeFolha.length > 0 ? `Pôr ${folhas.foraDeFolha.length} elevação(ões) nas folhas` : "Todas as elevações estão em folhas",
      texto: folhas.foraDeFolha.length > 0
        ? `${folhas.foraDeFolha.join(", ")}: fora de folha. Organizar refaz as folhas de elevações a partir da inicial.`
        : "Cada elevação de conjunto está numa folha.",
      pendente: folhas.foraDeFolha.length > 0,
      bloqueio: folhas.bloqueio,
      acao: (principal: boolean) => (
        <Botao variante={principal ? "primario" : "secundario"} onClick={() => setSecao("folhas")}>Ver folhas</Botao>
      ),
    }] : []),
  ];
  const principal = passos.find((passo) => passo.pendente && !passo.bloqueio)?.chave;

  // Espera de seleção no Revit (o usuário clica elementos): mantém a dica do Esc. Processo de fundo: só "{ação}…".
  // Nos dois casos a janela está ocupada, então o rodapé mostra a parede assentando (prop ocupado).
  const ehEsperaDeSelecao = ocupado?.startsWith("Escolhendo") ?? false;
  const textoOcupado = ocupado
    ? ehEsperaDeSelecao ? `${ocupado} — conclua no Revit (Esc cancela)` : `${ocupado}…`
    : undefined;

  const estado: EstadoDoRodape =
    regrasAlteradas ? { tom: "naoSalvo", texto: "Regras de detalhe alteradas: salve para valer" }
    : categoriasAlteradas ? { tom: "naoSalvo", texto: "Categorias alteradas: salve para valer na lista, em Criar todas e na renumeração" }
    : margensAlteradas ? { tom: "naoSalvo", texto: "Margens alteradas: salve para usar nos próximos ajustes" }
    : prefixosAlterados ? { tom: "naoSalvo", texto: "Prefixos alterados: salve para usar na renumeração" }
    : novas.length > 0 ? { tom: "naoSalvo", texto: `${novas.length} elevação(ões) nova(s) — marque as de detalhe e confirme para destravar as etapas` }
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
    novas.length > 0 ? null : vinculosQuebrados > 0 ? "limpar" : vinculaveis.length > 0 ? "vincular" : queFaltam > 0 ? "criarTodas" : null;
  const variante = (passo: Confirmacao) => (!salvarPendente && proximoPasso === passo ? "primario" : "secundario");

  // Salvar vem antes das ações e vira o botão principal enquanto houver algo alterado.
  const salvarPendente = margensAlteradas || prefixosAlterados || categoriasAlteradas || regrasAlteradas;
  const salvar =
    regrasAlteradas ? (
      <Botao variante="primario" disabled={travado || problemaDasRegras !== null} title={problemaDasRegras ?? undefined}
        onClick={salvarRegras}>
        Salvar regras
      </Botao>
    ) : categoriasAlteradas ? (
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
      <Botao variante="primario" disabled={travado || !prefixosValidos} title={problemaDosPrefixos ?? undefined} onClick={salvarPrefixos}>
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
      <Botao variante={salvarPendente || proximoPasso || passos.some((passo) => passo.pendente) ? "secundario" : "primario"} disabled={travado || comElevacao.length === 0}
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
    renumerarLegado: {
      titulo: "Renumerar todas as elevações (legado)?",
      texto: "Todas as elevações do projeto, menos as de detalhe, recebem o prefixo do tipo da parede que mostram (PAR1, PAR2… PLAT1…), sem conjuntos nem etapas. As que não têm parede paralela à frente ficam como estão. Este renumerador não destrava o Organizar das folhas. Desfazer no Revit volta.",
      rotulo: "Renumerar todas",
      aoConfirmar: () => pedir({ tipo: "renumerarLegado" }, "Renumerando (legado)"),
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
      ocupado={textoOcupado}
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
          {passos.some((passo) => passo.pendente) && (
            <Aviso tom={novas.length > 0 ? "atencao" : "informacao"} titulo="Próximos passos">
              <ol className={styles.passos}>
                {passos.map((passo) => (
                  <li key={passo.chave}
                    className={`${styles.passo} ${!passo.pendente ? styles.passoFeito : passo.bloqueio ? styles.passoTravado : ""}`}>
                    <span className={styles.marcaDoPasso} aria-hidden>{!passo.pendente ? "✓" : passo.bloqueio ? "🔒" : "●"}</span>
                    <div className={styles.textoDoPasso}>
                      <strong>{passo.titulo}</strong>
                      <span>{passo.pendente && passo.bloqueio ? passo.bloqueio : passo.texto}</span>
                    </div>
                    {passo.pendente && passo.acao(passo.chave === principal)}
                  </li>
                ))}
              </ol>
            </Aviso>
          )}
          {afastadas.length > 0 && (
            <Aviso tom="atencao" titulo={`${afastadas.length} elevação(ões) vinculada(s) longe da face da parede`}>
              O plugin cria a elevação a 0,25 cm da face; estas estão a mais de 0,30 cm. Confira se mostram a parede certa (vínculo
              errado ou marcador fora do lugar):{" "}
              {afastadas.map((conjunto) => `${conjunto.elevacao!.nome} (${conjunto.afastamentoCm?.toLocaleString("pt-BR")} cm)`).join(", ")}.
              Se estiver errada: Apagar elevação e criar de novo, ou É detalhe.
            </Aviso>
          )}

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
            {paredesNaLista.length > 0 && (
              <>
                <button type="button" className={styles.recolhivel} aria-expanded={verParedes}
                  onClick={() => setVerParedes(!verParedes)}>
                  <span className={`${styles.seta} ${verParedes ? styles.aberta : ""}`} aria-hidden>▸</span>
                  Paredes sem elevação ({paredesNaLista.length})
                  <span className={styles.detalhe}>das categorias incluídas: crie a elevação ou vincule uma que já existe</span>
                </button>
                {verParedes && (
                  <Tabela>
                    <thead>
                      <tr>
                        <TituloDeColuna>Parede</TituloDeColuna>
                        <TituloDeColuna>Tipo</TituloDeColuna>
                        <TituloDeColuna rotuloAcessivel="Ações" />
                      </tr>
                    </thead>
                    <tbody>
                      {paredesNaLista.map((parede) => (
                        <tr key={parede.id}>
                          <Celula>
                            <button type="button" className={styles.link} disabled={travado} title="Selecionar e mostrar no Revit"
                              onClick={() => pedir({ tipo: "mostrarParede", parede: parede.id }, "Mostrando a parede")}>
                              {parede.rotulo}
                            </button>
                          </Celula>
                          <Celula><span className={styles.apagado}>{parede.detalhe}</span></Celula>
                          <Celula>
                            <div className={styles.acoes}>
                              <Botao variante="texto" disabled={travado || bloqueios.criarTodas !== null}
                                title={bloqueios.criarTodas ?? "Cria a elevação só desta parede (um conjunto novo)"}
                                onClick={() => pedir({ tipo: "criarElevacaoDaParede", parede: parede.id }, "Criando a elevação")}>
                                Criar elevação
                              </Botao>
                              <Botao variante="texto" disabled={travado}
                                title="Escolher no Revit o marcador de uma elevação sem parede para ser a desta"
                                onClick={() => pedir({ tipo: "vincularElevacaoAParede", parede: parede.id }, "Escolhendo a elevação")}>
                                Vincular elevação
                              </Botao>
                            </div>
                          </Celula>
                        </tr>
                      ))}
                    </tbody>
                  </Tabela>
                )}
              </>
            )}
            {detalhesNaLista.length > 0 && (
              <>
                <button type="button" id="lista-de-detalhes" className={styles.recolhivel} aria-expanded={verDetalhes}
                  onClick={() => setVerDetalhes(!verDetalhes)}>
                  <span className={`${styles.seta} ${verDetalhes ? styles.aberta : ""}`} aria-hidden>▸</span>
                  Elevações de detalhe ({detalhesNaLista.length})
                  <span className={styles.detalhe}>pelo nome ou marcadas por você: fora das etapas e das folhas</span>
                </button>
                {verDetalhes && (
                  <Tabela>
                    <thead>
                      <tr>
                        <TituloDeColuna>Elevação</TituloDeColuna>
                        <TituloDeColuna ajuda="Por que é de detalhe">Motivo</TituloDeColuna>
                        <TituloDeColuna rotuloAcessivel="Ações" />
                      </tr>
                    </thead>
                    <tbody>
                      {detalhesNaLista.map((elevacao) => renomeando?.id === elevacao.id ? (
                        <tr key={elevacao.id}>
                          <td colSpan={3}>
                            <div className={styles.renomear}>
                              <span className={styles.apagado}>Renomear {elevacao.nome} para</span>
                              <EntradaDeTexto valor={renomeando.nome} invalida={!renomeando.nome.trim()}
                                rotuloAcessivel={`Novo nome de ${elevacao.nome}`}
                                aoMudar={(nome) => setRenomeando({ id: elevacao.id, nome })} />
                              <Botao variante="primario" disabled={travado || !renomeando.nome.trim() || renomeando.nome.trim() === elevacao.nome}
                                onClick={() => {
                                  pedir({ tipo: "renomearElevacao", elevacao: elevacao.id, nome: renomeando.nome.trim() }, "Renomeando");
                                  setRenomeando(null);
                                }}>
                                Salvar
                              </Botao>
                              <Botao variante="texto" onClick={() => setRenomeando(null)}>Cancelar</Botao>
                            </div>
                          </td>
                        </tr>
                      ) : (
                        <tr key={elevacao.id}
                          className={destacarForaDasRegras && elevacao.regra === null ? styles.destacada : undefined}>
                          <Celula>
                            <button type="button" className={styles.link} disabled={travado} title="Abrir a elevação"
                                onClick={() => pedir({ tipo: "abrirElevacao", elevacao: elevacao.id }, "Abrindo a elevação")}>
                                {elevacao.nome}
                              </button>
                          </Celula>
                          <Celula>
                            {elevacao.regra !== null ? (
                              <span className={styles.apagado}>o nome tem "{elevacao.regra}"</span>
                            ) : (
                              <span className={`${styles.situacao} ${styles.erro}`}
                                title="Marcada com É detalhe, mas o nome não tem texto das regras: o filtro vermelho e as folhas não a reconhecem. Renomeie ou crie a regra.">
                                nome fora das regras
                              </span>
                            )}
                            {elevacao.nova && (
                              <> <span className={`${styles.situacao} ${styles.aviso}`} title="Nova: confirme no topo que não há outros detalhes">Nova</span></>
                            )}
                          </Celula>
                          <Celula>
                            <div className={styles.acoes}>
                              <Botao variante="texto" disabled={travado}
                                title={elevacao.regra === null
                                  ? "Dar um nome com um texto das regras (sugestão já preenchida)"
                                  : "Renomear (sem o texto das regras, deixa de ser detalhe)"}
                                onClick={() => setRenomeando({ id: elevacao.id, nome: elevacao.regra === null ? nomeSugerido(elevacao.nome) : elevacao.nome })}>
                                Renomear
                              </Botao>
                              {elevacao.regra === null && (
                                <>
                                  <Botao variante="texto" disabled={travado}
                                    title="Abre as regras com uma nova já preenchida com o nome desta elevação (deixe só o trecho que identifica detalhes)"
                                    onClick={() => { setRegrasEditadas([...regras, elevacao.nome]); setSecao("detalhes"); }}>
                                    Criar regra
                                  </Botao>
                                  <Botao variante="texto" disabled={travado} title="Volta a ser uma elevação sem vínculo (de parede)"
                                    onClick={() => pedir({ tipo: "desmarcarDetalhe", elevacoes: [elevacao.id] }, "Desmarcando")}>
                                    Não é detalhe
                                  </Botao>
                                </>
                              )}
                              <Botao variante="texto" disabled={travado} title="Apaga a vista e o marcador no Revit"
                                onClick={() => setApagando({ nomes: [elevacao.nome], elevacoes: [elevacao.id] })}>
                                Apagar
                              </Botao>
                              <BotaoIcone rotulo="Mostrar o marcador no Revit" disabled={travado}
                                onClick={() => pedir({ tipo: "mostrarElevacao", elevacao: elevacao.id }, "Mostrando a elevação")}>
                                ⌖
                              </BotaoIcone>
                            </div>
                          </Celula>
                        </tr>
                      ))}
                    </tbody>
                  </Tabela>
                )}
              </>
            )}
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
            {problemaDosPrefixos && <Aviso tom="atencao" titulo="Prefixo bate com uma regra de detalhe">{problemaDosPrefixos}</Aviso>}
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

          <Grupo titulo="Renumerador de elevações legado"
            descricao="Para projetos em andamento, feitos antes do Gerenciador: renumera todas as elevações do projeto só pelo prefixo do tipo da parede que cada uma mostra (a mesma ordem do Renumerar), sem conjuntos, vínculo nem etapas. Elevações de detalhe ficam de fora; as sem parede paralela à frente ficam como estão.">
            <Aviso tom="atencao" titulo="Não destrava o Organizar das folhas">
              O renumerador legado só troca os nomes das vistas: nada do Gerenciador é gravado. Para organizar as folhas, o projeto
              precisa passar pelas etapas (Vincular, Criar todas, Renumerar).
            </Aviso>
            <div className={styles.barra}>
              <Botao variante="secundario" disabled={travado || prefixosAlterados} title={prefixosAlterados ? "Salve os prefixos antes" : undefined}
                onClick={() => setConfirmacao("renumerarLegado")}>
                Renumerar todas (legado)
              </Botao>
              {prefixosAlterados && <span className={styles.detalhe}>Salve os prefixos antes.</span>}
            </div>
          </Grupo>
        </>
      ) : secao === "detalhes" ? (
        <SecaoDeRegrasDeDetalhe regras={regras} regrasSalvas={regrasSalvas} detalhes={detalhes} filtro={filtroDeDetalhes}
          problema={regrasAlteradas ? problemaDasRegras : null} travado={travado} aoMudar={setRegrasEditadas} />
      ) : secao === "padroes" ? (
        <SecaoDePadroes travado={travado} pedir={pedir} />
      ) : secao === "folhas" ? (
        folhas && <SecaoDeFolhas folhas={folhas} travado={travado} ocupado={ocupado} pedir={pedir} />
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
            <Campo rotulo="Todas as elevações do projeto"
              ajuda="Sem depender de seleção: todas as elevações, menos as de detalhe. Elevação sem vínculo é ligada à parede que mostra.">
              <Botao variante="secundario" disabled={travado}
                onClick={() => pedir({ tipo: "ajustarTodas" }, "Ajustando todas as elevações")}>
                Ajustar todas
              </Botao>
            </Campo>
          </Grupo>

          <Grupo titulo="Visibilidade">
            <Campo rotulo="Ligar/desligar o crop" ajuda="O contorno do crop em todas as elevações com crop ativo: se algum está visível, desliga todos; se nenhum, liga todos.">
              <Botao variante="secundario" disabled={travado} onClick={() => pedir({ tipo: "alternarCrop" }, "Ligando/desligando os crops")}>
                Ligar/desligar em todas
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
    ({ id: "", elevacao: { id: avulsa.id, nome: avulsa.nome }, situacao: "ok", paredes: [], incluido: true, afastamentoCm: null, afastamentoSuspeito: false });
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
        {elevacao.nova ? (
          <span className={`${styles.situacao} ${styles.aviso}`} title="Ainda não conferida: é de detalhe? Marque ou confirme no aviso do topo">
            Nova
          </span>
        ) : (
          <span className={`${styles.situacao} ${elevacao.vinculavel ? styles.aviso : styles.erro}`}
            title={elevacao.vinculavel ? "O Vincular do rodapé liga esta elevação" : "Vincule uma parede ou apague"}>
            {elevacao.vinculavel ? "Sem vínculo" : "Sem parede"}
          </span>
        )}
      </Celula>
      <Celula>
        <div className={styles.acoes}>
          <Botao variante="texto" disabled={travado} title="Escolher no Revit a parede desta elevação"
            onClick={() => pedir({ tipo: "vincularParede", elevacao: elevacao.id }, "Escolhendo a parede")}>
            Vincular parede
          </Botao>
          <Botao variante="texto" disabled={travado}
            title="Não é de parede (feita para um detalhe): sai das pendências, do Vincular e das folhas de elevações"
            onClick={() => pedir({ tipo: "marcarDetalhe", elevacoes: [elevacao.id] }, "Marcando como detalhe")}>
            É detalhe
          </Botao>
          <Botao variante="texto" disabled={travado} onClick={props.aoApagar}>
            Apagar
          </Botao>
          <BotaoIcone rotulo="Mostrar o marcador no Revit" disabled={travado}
            onClick={() => pedir({ tipo: "mostrarElevacao", elevacao: elevacao.id }, "Mostrando a elevação")}>
            ⌖
          </BotaoIcone>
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
        {conjunto.afastamentoSuspeito && conjunto.afastamentoCm !== null && (
          <>
            {" "}
            <span className={`${styles.situacao} ${styles.aviso}`}
              title="O plugin cria a elevação a 0,25 cm da face da parede: confira se é a parede certa">
              a {conjunto.afastamentoCm.toLocaleString("pt-BR")} cm da face
            </span>
          </>
        )}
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
              {temElevacao && (
                <>
                  <Botao variante="texto" disabled={travado}
                    title="A elevação não é desta parede (é de detalhe): sai do conjunto, vai para Elevações de detalhe; o conjunto fica sem elevação"
                    onClick={() => pedir({ tipo: "marcarDetalhe", elevacoes: [conjunto.elevacao!.id] }, "Marcando como detalhe")}>
                    É detalhe
                  </Botao>
                  <Botao variante="texto" disabled={travado} onClick={() => props.aoApagar(conjunto.elevacao!)}>
                    Apagar elevação
                  </Botao>
                </>
              )}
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
