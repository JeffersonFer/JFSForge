import { useCallback, useEffect, useMemo, useRef, useState, type ReactNode } from "react";
import { definir, iguais, obter, type Caminho } from "./caminhos";
import { Contexto, type ContextoDaJanela } from "./contexto";
import {
  SecaoCatalogo, SecaoEncontros, SecaoFiada, SecaoForaDoModulo, SecaoLimites, SecaoOtimizacao, SecaoPesos, SecaoRegras,
  SecaoTabelaDePecas, SecaoTolerancias,
} from "./secoes";
import { enviarParaORevit, type Configuracao, type DescricaoDeCampo, type DescricaoDeRegra, type MensagemDoRevit, type Origem } from "./tipos";
import { validar } from "./validacao";
import styles from "./ConfiguracoesPrimeiraFiada.module.css";

type IdDaSecao =
  | "encontros" | "foraDoModulo" | "otimizacao" | "fiada"
  | "catalogo"
  | "regras" | "pecas" | "pesos" | "limites" | "tolerancias";

type DefinicaoDaSecao = { id: IdDaSecao; titulo: string; caminhos: Caminho[]; componente: () => ReactNode };

const GRUPOS_DE_SECOES: { titulo: string; avancado?: boolean; secoes: DefinicaoDaSecao[] }[] = [
  {
    titulo: "Geral",
    secoes: [
      { id: "encontros", titulo: "Encontros", caminhos: [["QuemPassa"]], componente: SecaoEncontros },
      { id: "foraDoModulo", titulo: "Fora do módulo", caminhos: [["ForaDoModulo"]], componente: SecaoForaDoModulo },
      { id: "otimizacao", titulo: "Otimização do L", caminhos: [["Otimizacao"]], componente: SecaoOtimizacao },
      { id: "fiada", titulo: "Fiada", caminhos: [["AlturaDaFiadaCm"]], componente: SecaoFiada },
    ],
  },
  {
    titulo: "Projeto",
    secoes: [{ id: "catalogo", titulo: "Catálogo de tipos", caminhos: [["Catalogo"]], componente: SecaoCatalogo }],
  },
  {
    titulo: "Avançado",
    avancado: true,
    secoes: [
      { id: "regras", titulo: "Regras", caminhos: [["Regras"]], componente: SecaoRegras },
      { id: "pecas", titulo: "Tabela de peças", caminhos: [], componente: SecaoTabelaDePecas },
      { id: "pesos", titulo: "Pesos", caminhos: [], componente: SecaoPesos },
      { id: "limites", titulo: "Limites do gerador", caminhos: [], componente: SecaoLimites },
      { id: "tolerancias", titulo: "Tolerâncias", caminhos: [["Tolerancias"]], componente: SecaoTolerancias },
    ],
  },
];

/** Caminhos de uma seção avançada que varia por linha de blocos. */
function caminhosDaSecao(secao: DefinicaoDaSecao, configuracao: Configuracao): Caminho[] {
  const linhas = Object.keys(configuracao.Linhas);
  if (secao.id === "pecas") return linhas.map((linha) => ["Linhas", linha, "Pecas"]);
  if (secao.id === "pesos") return linhas.map((linha) => ["Linhas", linha, "Pesos"]);
  if (secao.id === "limites") return linhas.map((linha) => ["Linhas", linha, "Limites"]);
  return secao.caminhos;
}

const ROTULO_DA_ORIGEM: Record<Origem, string> = {
  Projeto: "Configuração do projeto",
  MeuPadrao: "Meu padrão",
  Fabrica: "Padrão de fábrica",
};

type Estado = {
  configuracao: Configuracao;
  salva: Configuracao;
  fabrica: Configuracao;
  origem: Origem;
  temNoProjeto: boolean;
  temMeuPadrao: boolean;
  nomeDoProjeto: string;
  campos: Record<string, DescricaoDeCampo>;
  regras: DescricaoDeRegra[];
};

type Notificacao = { tom: "sucesso" | "erro" | "aviso"; titulo: string; detalhes?: string[] };

export function ConfiguracoesPrimeiraFiada() {
  const [estado, setEstado] = useState<Estado | null>(null);
  const [secaoAtual, setSecaoAtual] = useState<IdDaSecao>("encontros");
  const [notificacao, setNotificacao] = useState<Notificacao | null>(null);
  const [confirmandoRestaurar, setConfirmandoRestaurar] = useState(false);
  const [salvando, setSalvando] = useState<"projeto" | "meuPadrao" | null>(null);
  const areaDoConteudo = useRef<HTMLElement>(null);

  // Cada seção abre no topo.
  useEffect(() => {
    areaDoConteudo.current?.scrollTo({ top: 0 });
  }, [secaoAtual]);

  // ── Mensagens do Revit ─────────────────────────────────────────────────────────
  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => {
      const mensagem = evento.data as MensagemDoRevit;
      if (mensagem.tipo === "carregar") {
        setEstado({
          configuracao: mensagem.configuracao,
          salva: mensagem.configuracao,
          fabrica: mensagem.fabrica,
          origem: mensagem.origem,
          temNoProjeto: mensagem.temNoProjeto,
          temMeuPadrao: mensagem.temMeuPadrao,
          nomeDoProjeto: mensagem.nomeDoProjeto,
          campos: mensagem.campos,
          regras: mensagem.regras,
        });
        if (mensagem.avisos.length > 0)
          setNotificacao({ tom: "aviso", titulo: "A configuração gravada foi ajustada ao abrir", detalhes: mensagem.avisos });
      } else if (mensagem.tipo === "salvo") {
        setSalvando(null);
        setEstado((anterior) => anterior && {
          ...anterior,
          configuracao: mensagem.configuracao,
          salva: mensagem.configuracao,
          origem: mensagem.origem,
          temNoProjeto: mensagem.temNoProjeto,
          temMeuPadrao: mensagem.temMeuPadrao,
        });
        setNotificacao({
          tom: "sucesso",
          titulo: mensagem.destino === "projeto" ? "Salvo no projeto" : "Salvo como meu padrão",
          detalhes: mensagem.correcoes.length > 0 ? mensagem.correcoes : undefined,
        });
      } else if (mensagem.tipo === "removido") {
        setEstado((anterior) => anterior && {
          ...anterior,
          configuracao: mensagem.configuracao,
          salva: mensagem.configuracao,
          origem: mensagem.origem,
          temNoProjeto: mensagem.temNoProjeto,
          temMeuPadrao: mensagem.temMeuPadrao,
        });
        setNotificacao({ tom: "sucesso", titulo: "Configuração removida do projeto", detalhes: [`O projeto passa a usar: ${ROTULO_DA_ORIGEM[mensagem.origem]}.`] });
      } else if (mensagem.tipo === "erro") {
        setSalvando(null);
        setNotificacao({ tom: "erro", titulo: "Não foi possível concluir", detalhes: [mensagem.mensagem] });
      }
    };

    window.chrome?.webview?.addEventListener("message", aoReceber);
    enviarParaORevit({ tipo: "pronto" });

    // Fora do Revit (npm run dev): carrega um exemplo com os valores de fábrica para ver e ajustar o visual.
    if (import.meta.env.DEV && !window.chrome?.webview) {
      import("./exemploDeDesenvolvimento.json").then((exemplo) =>
        aoReceber(new MessageEvent("message", { data: exemplo.default as unknown as MensagemDoRevit })));
    }

    return () => window.chrome?.webview?.removeEventListener("message", aoReceber);
  }, []);

  // Notificação some sozinha (as de erro ficam até fechar).
  useEffect(() => {
    if (!notificacao || notificacao.tom === "erro") return;
    const temporizador = window.setTimeout(() => setNotificacao(null), notificacao.detalhes ? 7000 : 3500);
    return () => window.clearTimeout(temporizador);
  }, [notificacao]);

  const alterar = useCallback((caminho: Caminho, valor: unknown) => {
    setEstado((anterior) => anterior && { ...anterior, configuracao: definir(anterior.configuracao, caminho, valor) });
  }, []);

  const erros = useMemo(() => (estado ? validar(estado.configuracao, estado.campos) : {}), [estado]);
  const quantidadeDeErros = Object.keys(erros).length;
  const naoSalvo = estado ? !iguais(estado.configuracao, estado.salva) : false;

  const salvar = useCallback((destino: "projeto" | "meuPadrao") => {
    if (!estado || quantidadeDeErros > 0) return;
    setSalvando(destino);
    enviarParaORevit({ tipo: "salvar", destino, configuracao: estado.configuracao });
  }, [estado, quantidadeDeErros]);

  // Ctrl+S salva no projeto.
  useEffect(() => {
    const aoTeclar = (evento: KeyboardEvent) => {
      if ((evento.ctrlKey || evento.metaKey) && evento.key.toLowerCase() === "s") {
        evento.preventDefault();
        salvar("projeto");
      }
      if (evento.key === "Escape") setConfirmandoRestaurar(false);
    };
    window.addEventListener("keydown", aoTeclar);
    return () => window.removeEventListener("keydown", aoTeclar);
  }, [salvar]);

  if (!estado) {
    return (
      <div className={styles.pagina}>
        <div className={styles.carregando}>
          <span className={styles.giro} aria-hidden />
          Carregando a configuração do Revit…
        </div>
      </div>
    );
  }

  const contexto: ContextoDaJanela = {
    configuracao: estado.configuracao,
    fabrica: estado.fabrica,
    campos: estado.campos,
    regras: estado.regras,
    erros,
    alterar,
  };

  const todasAsSecoes = GRUPOS_DE_SECOES.flatMap((grupo) => grupo.secoes);
  const secao = todasAsSecoes.find((candidata) => candidata.id === secaoAtual) ?? todasAsSecoes[0];
  const ConteudoDaSecao = secao.componente;

  const alteradosNaSecao = (definicao: DefinicaoDaSecao) =>
    caminhosDaSecao(definicao, estado.configuracao).some((caminho) => !iguais(obter(estado.configuracao, caminho), obter(estado.fabrica, caminho)));
  const errosNaSecao = (definicao: DefinicaoDaSecao) => {
    const prefixos = caminhosDaSecao(definicao, estado.configuracao).map((caminho) => caminho.join("."));
    return Object.keys(erros).some((chave) => prefixos.some((prefixo) => chave === prefixo || chave.startsWith(prefixo + ".")));
  };

  return (
    <Contexto.Provider value={contexto}>
      <div className={styles.pagina}>
        {/* ── Cabeçalho ── */}
        <header className={styles.cabecalho}>
          <div className={styles.logo} aria-label="Espaço para o logo">logo</div>
          <div className={styles.titulos}>
            <h1 className={styles.titulo}>Configurações da 1ª fiada</h1>
            <p className={styles.subtitulo}>JFS Forge · Alvenaria estrutural{estado.nomeDoProjeto ? ` · ${estado.nomeDoProjeto}` : ""}</p>
          </div>
          <div className={`${styles.origem} ${styles["origem" + estado.origem]}`} title="De onde vêm os valores em uso nos comandos">
            <span className={styles.origemPonto} aria-hidden />
            Em uso: {ROTULO_DA_ORIGEM[estado.origem]}
          </div>
        </header>

        <div className={styles.corpo}>
          {/* ── Navegação ── */}
          <nav className={styles.navegacao} aria-label="Seções">
            {GRUPOS_DE_SECOES.map((grupo) => (
              <div key={grupo.titulo} className={styles.grupoDeNavegacao}>
                <p className={`${styles.tituloDoGrupoDeNavegacao} ${grupo.avancado ? styles.tituloAvancado : ""}`}>{grupo.titulo}</p>
                {grupo.secoes.map((definicao) => (
                  <button
                    key={definicao.id}
                    type="button"
                    className={`${styles.itemDeNavegacao} ${definicao.id === secao.id ? styles.itemAtivo : ""}`}
                    aria-current={definicao.id === secao.id ? "page" : undefined}
                    onClick={() => setSecaoAtual(definicao.id)}
                  >
                    <span>{definicao.titulo}</span>
                    {errosNaSecao(definicao)
                      ? <span className={styles.marcaErro} title="Há valores inválidos nesta seção">!</span>
                      : alteradosNaSecao(definicao) && <span className={styles.marcaNavegacao} title="Há valores diferentes da fábrica" />}
                  </button>
                ))}
              </div>
            ))}
            <div className={styles.legenda}>
              <span className={styles.marcaNavegacao} aria-hidden /> diferente da fábrica
            </div>
          </nav>

          {/* ── Conteúdo ── */}
          <main className={styles.conteudo} ref={areaDoConteudo}>
            <div className={styles.conteudoInterno}>
              <ConteudoDaSecao />
            </div>
          </main>
        </div>

        {/* ── Rodapé de ações ── */}
        <footer className={styles.rodape}>
          <div className={styles.estadoDoRodape}>
            {quantidadeDeErros > 0 ? (
              <span className={styles.estadoErro}>{quantidadeDeErros} valor(es) inválido(s) — corrija para salvar</span>
            ) : naoSalvo ? (
              <span className={styles.estadoNaoSalvo}>Alterações não salvas</span>
            ) : (
              <span className={styles.estadoSalvo}>Tudo salvo</span>
            )}
          </div>
          <div className={styles.acoes}>
            <button type="button" className={styles.botaoTexto} onClick={() => setConfirmandoRestaurar(true)}>Restaurar fábrica</button>
            {estado.temNoProjeto && (
              <button type="button" className={styles.botaoTexto} onClick={() => enviarParaORevit({ tipo: "removerDoProjeto" })}
                title="O projeto deixa de ter configuração própria e passa a usar o meu padrão (ou a fábrica)">
                Remover do projeto
              </button>
            )}
            <span className={styles.separadorDeAcoes} />
            <button type="button" className={styles.botaoSecundario} disabled={quantidadeDeErros > 0 || salvando !== null} onClick={() => salvar("meuPadrao")}
              title="Grava no seu computador; vale para projetos sem configuração própria">
              {salvando === "meuPadrao" ? "Salvando…" : "Salvar como meu padrão"}
            </button>
            <button type="button" className={styles.botaoPrimario} disabled={quantidadeDeErros > 0 || salvando !== null} onClick={() => salvar("projeto")}
              title="Grava dentro do arquivo .rvt (Ctrl+S)">
              {salvando === "projeto" ? "Salvando…" : "Salvar no projeto"}
            </button>
          </div>
        </footer>

        {/* ── Confirmação de restaurar ── */}
        {confirmandoRestaurar && (
          <div className={styles.fundoDoDialogo} onClick={() => setConfirmandoRestaurar(false)}>
            <div className={styles.dialogo} role="alertdialog" aria-modal="true" aria-labelledby="titulo-restaurar" onClick={(evento) => evento.stopPropagation()}>
              <h2 id="titulo-restaurar" className={styles.tituloDoDialogo}>Restaurar o padrão de fábrica?</h2>
              <p className={styles.textoDoDialogo}>Todos os campos voltam aos valores de fábrica. Nada é gravado até você salvar.</p>
              <div className={styles.acoesDoDialogo}>
                <button type="button" className={styles.botaoTexto} onClick={() => setConfirmandoRestaurar(false)} autoFocus>Cancelar</button>
                <button type="button" className={styles.botaoPrimario} onClick={() => {
                  setEstado({ ...estado, configuracao: structuredClone(estado.fabrica) });
                  setConfirmandoRestaurar(false);
                }}>Restaurar</button>
              </div>
            </div>
          </div>
        )}

        {/* ── Notificação ── */}
        {notificacao && (
          <div className={`${styles.notificacao} ${styles["notificacao_" + notificacao.tom]}`} role="status" aria-live="polite">
            <div className={styles.notificacaoCorpo}>
              <strong>{notificacao.titulo}</strong>
              {notificacao.detalhes && (
                <ul className={styles.notificacaoDetalhes}>{notificacao.detalhes.map((detalhe) => <li key={detalhe}>{detalhe}</li>)}</ul>
              )}
            </div>
            <button type="button" className={styles.fecharNotificacao} aria-label="Fechar aviso" onClick={() => setNotificacao(null)}>×</button>
          </div>
        )}
      </div>
    </Contexto.Provider>
  );
}
