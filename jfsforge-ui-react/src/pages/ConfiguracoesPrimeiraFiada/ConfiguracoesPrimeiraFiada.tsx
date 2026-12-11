import { useCallback, useEffect, useMemo, useState } from "react";
import {
  Botao, DialogoDeConfirmacao, JanelaCarregando, JanelaErro, JanelaDeConfiguracao, Notificacao, Selo, SeparadorDeAcoes,
  type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import { definir, iguais, obter } from "./caminhos";
import { Contexto, type ContextoDaJanela } from "./contexto";
import { GRUPOS_DE_SECOES, TODAS_AS_SECOES, type DefinicaoDaSecao, type IdDaSecao } from "./secoes";
import { enviarParaORevit, type Configuracao, type MensagemDoRevit, type MetadadosDaJanela, type Origem } from "./tipos";
import { validar, type Erros } from "./validacao";

const ROTULO_DA_ORIGEM: Record<Origem, string> = {
  Projeto: "Configuração do projeto",
  MeuPadrao: "Meu padrão",
  Fabrica: "Padrão de fábrica",
};

const TOM_DA_ORIGEM: Record<Origem, "destaque" | "forte" | "neutro"> = { Projeto: "destaque", MeuPadrao: "forte", Fabrica: "neutro" };

type Estado = {
  configuracao: Configuracao;
  salva: Configuracao;
  fabrica: Configuracao;
  origem: Origem;
  temNoProjeto: boolean;
  temMeuPadrao: boolean;
  nomeDoProjeto: string;
  metadados: MetadadosDaJanela;
};

type Destino = "projeto" | "meuPadrao";

/** Marca da seção na navegação: erro vence alterado. */
function marcaDaSecao(secao: DefinicaoDaSecao, estado: Estado, erros: Erros): "erro" | "alterado" | undefined {
  const caminhos = secao.caminhos(estado.configuracao);
  const prefixos = caminhos.map((caminho) => caminho.join("."));
  if (Object.keys(erros).some((chave) => prefixos.some((prefixo) => chave === prefixo || chave.startsWith(prefixo + ".")))) return "erro";
  if (caminhos.some((caminho) => !iguais(obter(estado.configuracao, caminho), obter(estado.fabrica, caminho)))) return "alterado";
  return undefined;
}

export function ConfiguracoesPrimeiraFiada() {
  const [estado, setEstado] = useState<Estado | null>(null);
  const [secaoAtual, setSecaoAtual] = useState<IdDaSecao>("encontros");
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  const [confirmandoRestaurar, setConfirmandoRestaurar] = useState(false);
  const [salvando, setSalvando] = useState<Destino | null>(null);
  const [erroInicial, setErroInicial] = useState<string | null>(null);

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
          metadados: mensagem.metadados,
        });
        if (mensagem.avisos.length > 0)
          setNotificacao({ tom: "aviso", titulo: "A configuração gravada foi ajustada ao abrir", detalhes: mensagem.avisos });
      } else if (mensagem.tipo === "salvo" || mensagem.tipo === "removido") {
        setSalvando(null);
        setEstado((anterior) => anterior && {
          ...anterior,
          configuracao: mensagem.configuracao,
          salva: mensagem.configuracao,
          origem: mensagem.origem,
          temNoProjeto: mensagem.temNoProjeto,
          temMeuPadrao: mensagem.temMeuPadrao,
        });
        setNotificacao(mensagem.tipo === "salvo"
          ? {
              tom: "sucesso",
              titulo: mensagem.destino === "projeto" ? "Salvo no projeto" : "Salvo como meu padrão",
              detalhes: mensagem.correcoes.length > 0 ? mensagem.correcoes : undefined,
            }
          : { tom: "sucesso", titulo: "Configuração removida do projeto", detalhes: [`O projeto passa a usar: ${ROTULO_DA_ORIGEM[mensagem.origem]}.`] });
      } else if (mensagem.tipo === "erro") {
        setSalvando(null);
        setErroInicial(mensagem.mensagem);
        setNotificacao({ tom: "erro", titulo: "Não foi possível concluir", detalhes: [mensagem.mensagem] });
      }
    };

    window.chrome?.webview?.addEventListener("message", aoReceber);
    enviarParaORevit({ tipo: "pronto" });

    // Fora do Revit (npm run dev): carrega um exemplo com os valores de fábrica para ver e ajustar o visual.
    // O exemplo é gerado pelo teste JanelaDeConfiguracoesTests, que falha se ele ficar desatualizado.
    if (import.meta.env.DEV && !window.chrome?.webview) {
      import("./exemploDeDesenvolvimento.json").then((exemplo) =>
        aoReceber(new MessageEvent("message", { data: exemplo.default as unknown as MensagemDoRevit })));
    }

    return () => window.chrome?.webview?.removeEventListener("message", aoReceber);
  }, []);

  const alterar = useCallback((caminho: (string | number)[], valor: unknown) => {
    setEstado((anterior) => anterior && { ...anterior, configuracao: definir(anterior.configuracao, caminho, valor) });
  }, []);

  const fecharNotificacao = useCallback(() => setNotificacao(null), []);
  const cancelarRestaurar = useCallback(() => setConfirmandoRestaurar(false), []);

  const erros = useMemo(() => (estado ? validar(estado.configuracao, estado.metadados) : {}), [estado]);
  const quantidadeDeErros = Object.keys(erros).length;
  const naoSalvo = estado ? !iguais(estado.configuracao, estado.salva) : false;

  const salvar = useCallback((destino: Destino) => {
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
    };
    window.addEventListener("keydown", aoTeclar);
    return () => window.removeEventListener("keydown", aoTeclar);
  }, [salvar]);

  if (!estado) {
    if (erroInicial) return <JanelaErro titulo="Não foi possível carregar a configuração" detalhe={erroInicial} />;
    return <JanelaCarregando texto="Carregando a configuração do Revit…" />;
  }

  const contexto: ContextoDaJanela = { configuracao: estado.configuracao, fabrica: estado.fabrica, metadados: estado.metadados, erros, alterar };
  const secao = TODAS_AS_SECOES.find((candidata) => candidata.id === secaoAtual) ?? TODAS_AS_SECOES[0];
  const ConteudoDaSecao = secao.componente;

  const estadoDoRodape: EstadoDoRodape =
    quantidadeDeErros > 0 ? { tom: "erro", texto: `${quantidadeDeErros} valor(es) inválido(s) — corrija para salvar` } :
    naoSalvo ? { tom: "naoSalvo", texto: "Alterações não salvas" } :
    { tom: "salvo", texto: "Tudo salvo" };

  const naoPodeSalvar = quantidadeDeErros > 0 || salvando !== null;

  return (
    <Contexto.Provider value={contexto}>
      <JanelaDeConfiguracao
        titulo="Configurações da 1ª fiada"
        subtitulo={`JFS Forge · Alvenaria estrutural${estado.nomeDoProjeto ? ` · ${estado.nomeDoProjeto}` : ""}`}
        selo={<Selo tom={TOM_DA_ORIGEM[estado.origem]} dica="De onde vêm os valores em uso nos comandos">Em uso: {ROTULO_DA_ORIGEM[estado.origem]}</Selo>}
        grupos={GRUPOS_DE_SECOES.map((grupo) => ({
          titulo: grupo.titulo,
          avancado: grupo.avancado,
          itens: grupo.secoes.map((definicao) => ({ id: definicao.id, titulo: definicao.titulo, marca: marcaDaSecao(definicao, estado, erros) })),
        }))}
        itemAtual={secao.id}
        aoEscolher={setSecaoAtual}
        legendaDoAlterado="diferente da fábrica"
        estado={estadoDoRodape}
        ocupado={salvando ? "Salvando no Revit…" : undefined}
        acoes={
          <>
            <Botao variante="texto" onClick={() => setConfirmandoRestaurar(true)}>Restaurar fábrica</Botao>
            {estado.temNoProjeto && (
              <Botao variante="texto" onClick={() => enviarParaORevit({ tipo: "removerDoProjeto" })}
                title="O projeto deixa de ter configuração própria e passa a usar o meu padrão (ou a fábrica)">
                Remover do projeto
              </Botao>
            )}
            <SeparadorDeAcoes />
            <Botao variante="secundario" disabled={naoPodeSalvar} onClick={() => salvar("meuPadrao")}
              title="Grava no seu computador; vale para projetos sem configuração própria">
              {salvando === "meuPadrao" ? "Salvando…" : "Salvar como meu padrão"}
            </Botao>
            <Botao variante="primario" disabled={naoPodeSalvar} onClick={() => salvar("projeto")} title="Grava dentro do arquivo .rvt (Ctrl+S)">
              {salvando === "projeto" ? "Salvando…" : "Salvar no projeto"}
            </Botao>
          </>
        }
        sobreposicao={
          <>
            {confirmandoRestaurar && (
              <DialogoDeConfirmacao
                titulo="Restaurar o padrão de fábrica?"
                texto="Todos os campos voltam aos valores de fábrica. Nada é gravado até você salvar."
                rotuloDeConfirmar="Restaurar"
                aoCancelar={cancelarRestaurar}
                aoConfirmar={() => {
                  setEstado({ ...estado, configuracao: structuredClone(estado.fabrica) });
                  setConfirmandoRestaurar(false);
                }}
              />
            )}
            {notificacao && <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} />}
          </>
        }
      >
        <ConteudoDaSecao />
      </JanelaDeConfiguracao>
    </Contexto.Provider>
  );
}
