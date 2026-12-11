import { useCallback, useEffect, useRef, useState } from "react";
import {
  Botao, JanelaCarregando, JanelaDeConfiguracao, JanelaErro, Notificacao, Selo, type DadosDaNotificacao, type EstadoDoRodape,
} from "../../ui";
import { AvisoDaLegenda } from "./AvisoDaLegenda";
import { referencias, tiposDeVista } from "./opcoes";
import { SecaoConfiguracoes } from "./SecaoConfiguracoes";
import { SecaoCores } from "./SecaoCores";
import { SecaoLegenda } from "./SecaoLegenda";
import { SecaoNiveis, type OpcaoDeAplicar } from "./SecaoNiveis";
import {
  enviarParaORevit, normalizarConfiguracao, type Configuracao, type ConfiguracaoDaLegenda, type Estado, type MensagemDoRevit,
} from "./tipos";

/* ---------------------------------------------------------------------------
 * Janela "Níveis de pisos e vigas" (modeless, JFS-Concreto). O Revit lê o topo
 * de cada piso e viga, medido da referência escolhida, e agrupa em níveis. Daqui
 * se escolhe o que aplicar: cota de nível num representante de cada nível da
 * vista ativa, um filtro por nível e a legenda (que o usuário cria no projeto;
 * sem ela nada é aplicado). A configuração fica guardada no projeto.
 *
 * Este componente guarda o estado e conversa com o Revit; cada seção desenha
 * a sua parte (SecaoNiveis, SecaoConfiguracoes, SecaoLegenda, SecaoCores).
 * ------------------------------------------------------------------------- */

type Secao = "niveis" | "configuracoes" | "legenda" | "cores";
const grupos = [{
  titulo: "Níveis de pisos e vigas",
  itens: [
    { id: "niveis" as Secao, titulo: "Níveis" },
    { id: "configuracoes" as Secao, titulo: "Configurações" },
    { id: "legenda" as Secao, titulo: "Legenda" },
    { id: "cores" as Secao, titulo: "Cores preferenciais" },
  ],
}];

const LENDO = "Lendo os níveis…";

export function NiveisPisosVigas() {
  const [estado, setEstado] = useState<Estado | null>(null);
  const [config, setConfig] = useState<Configuracao | null>(null);
  const [secao, setSecao] = useState<Secao>("niveis");
  const [ocupado, setOcupado] = useState<string | undefined>();
  const [alterada, setAlterada] = useState(false);
  const [aplicarCotas, setAplicarCotas] = useState(true);
  const [aplicarFiltros, setAplicarFiltros] = useState(true);
  const [aplicarLegenda, setAplicarLegenda] = useState(true);
  const [notificacao, setNotificacao] = useState<DadosDaNotificacao | null>(null);
  /** Erro antes do primeiro estado: sem ele a janela ficaria presa em "Conectando ao Revit…". */
  const [erroInicial, setErroInicial] = useState<string | null>(null);
  const temporizadorDaReleitura = useRef<number | undefined>(undefined);

  useEffect(() => {
    const aoReceber = (evento: MessageEvent) => {
      const mensagem = evento.data as MensagemDoRevit;
      if (mensagem.tipo === "estado") {
        setEstado(mensagem);
        setConfig(normalizarConfiguracao(mensagem.config, mensagem.coresDeFabrica ?? []));
        setAlterada(!mensagem.configGravada);
        setErroInicial(null);
        setOcupado(undefined);
      } else if (mensagem.tipo === "aplicado") {
        const comAvisos = mensagem.problemas.length > 0;
        setNotificacao({
          tom: comAvisos ? "aviso" : "sucesso",
          titulo: comAvisos ? "Aplicado, com avisos" : "Aplicado",
          detalhes: [...mensagem.feito, ...mensagem.problemas],
        });
      } else if (mensagem.tipo === "erro") {
        setOcupado(undefined);
        setErroInicial(mensagem.mensagem);
        setNotificacao({ tom: "erro", titulo: "Não foi possível concluir", detalhes: [mensagem.mensagem] });
      }
    };

    window.chrome?.webview?.addEventListener("message", aoReceber);
    enviarParaORevit({ tipo: "pronto" });

    // Fora do Revit (npm run dev): exemplo para ver e ajustar o visual.
    if (import.meta.env.DEV && !window.chrome?.webview) {
      import("./exemploDeDesenvolvimento.json").then((exemplo) =>
        aoReceber(new MessageEvent("message", { data: exemplo.default as unknown as MensagemDoRevit })));
    }

    return () => window.chrome?.webview?.removeEventListener("message", aoReceber);
  }, []);

  const fecharNotificacao = useCallback(() => setNotificacao(null), []);

  if (!estado || !config) {
    if (erroInicial) return <JanelaErro titulo="Não foi possível ler os níveis" detalhe={erroInicial} />;
    return <JanelaCarregando texto="Conectando ao Revit…" />;
  }

  const reler = (nova: Configuracao) => {
    setOcupado(LENDO);
    enviarParaORevit({ tipo: "atualizar", config: nova });
  };

  /** Muda a configuração; o que mexe nos níveis (ou na legenda achada) pede ao Revit para reler, com uma espera. */
  const mudar = (parcial: Partial<Configuracao>, pedeReleitura: boolean, esperaMs = 150) => {
    const nova = { ...config, ...parcial };
    setConfig(nova);
    setAlterada(true);
    if (pedeReleitura) {
      window.clearTimeout(temporizadorDaReleitura.current);
      temporizadorDaReleitura.current = window.setTimeout(() => reler(nova), esperaMs);
    }
  };

  const mudarLegenda = (parcial: Partial<ConfiguracaoDaLegenda>, pedeReleitura = false) =>
    mudar({ legenda: { ...config.legenda, ...parcial } }, pedeReleitura, 500);

  /** Mostra a cor nova na hora, sem esperar o Revit. */
  const pintarNaTabela = (cotaMm: number, cor: string | null) =>
    setEstado({ ...estado, niveis: estado.niveis.map((nivel) => (nivel.cotaMm === cotaMm ? { ...nivel, cor } : nivel)) });

  /** null = não colorir. Ligar ou desligar a cor muda quais preferenciais os outros níveis recebem: relê do Revit. */
  const mudarCor = (cotaMm: number, cor: string | null) => {
    const estavaSemCor = config.naoColorir.includes(cotaMm);
    if (cor === null) {
      if (estavaSemCor) return;
      mudar({ naoColorir: [...config.naoColorir, cotaMm] }, true);
    } else {
      mudar({ cores: { ...config.cores, [String(cotaMm)]: cor }, naoColorir: config.naoColorir.filter((cota) => cota !== cotaMm) }, estavaSemCor);
    }
    pintarNaTabela(cotaMm, cor);
  };

  const { vista, niveis, legenda } = estado;
  const marcadas = tiposDeVista.filter((tipo) => config.vistasDosFiltros[tipo.chave]);
  const vistasComFiltro = marcadas.reduce((soma, tipo) => soma + (estado.quantasVistas?.[tipo.chave] ?? 0), 0);
  const podeCotar = vista.aceitaCotas;
  const podeFiltrar = marcadas.length > 0;
  const algoParaAplicar = (aplicarCotas && podeCotar) || (aplicarFiltros && podeFiltrar) || aplicarLegenda;
  const podeAplicar = legenda.existe && algoParaAplicar && niveis.length > 0;

  const opcoes: OpcaoDeAplicar[] = [
    {
      ligado: aplicarCotas, aoMudar: setAplicarCotas, habilitada: podeCotar,
      rotulo: "Cota de nível no maior piso e na maior viga de cada nível da vista ativa",
      motivo: `"${vista.nome}" não é uma planta`,
    },
    {
      ligado: aplicarFiltros, aoMudar: setAplicarFiltros, habilitada: podeFiltrar,
      rotulo: `Filtro por nível, acima dos outros filtros, em ${marcadas.map((tipo) => tipo.rotulo.toLowerCase()).join(", ") || "nenhuma vista"} (${vistasComFiltro} vista(s))`,
      motivo: "marque os tipos de vista nas configurações",
    },
    {
      ligado: aplicarLegenda, aoMudar: setAplicarLegenda, habilitada: legenda.existe,
      rotulo: `Legenda "${legenda.nome}" refeita com as cores e as cotas`,
      motivo: "crie a legenda no projeto",
    },
  ];

  const aplicar = () => {
    setOcupado("Aplicando no Revit…");
    enviarParaORevit({
      tipo: "aplicar",
      config,
      cotas: aplicarCotas && podeCotar,
      filtros: aplicarFiltros && podeFiltrar,
      legenda: aplicarLegenda,
    });
  };

  const salvar = () => {
    setOcupado("Salvando…");
    enviarParaORevit({ tipo: "salvarConfig", config });
  };

  const rodape: EstadoDoRodape = alterada
    ? { tom: "naoSalvo", texto: "Configurações não salvas no projeto" }
    : { tom: "salvo", texto: `${niveis.length} nível(is) · configurações salvas no projeto` };

  return (
    <JanelaDeConfiguracao
      titulo="Níveis de pisos e vigas"
      subtitulo={`JFS Forge · Concreto · ${estado.projeto}`}
      selo={<Selo tom="neutro" dica="As cotas vão na vista ativa">{vista.nome || "sem vista"}</Selo>}
      grupos={grupos}
      itemAtual={secao}
      aoEscolher={setSecao}
      estado={rodape}
      ocupado={ocupado}
      acoes={
        <>
          <Botao variante="texto" disabled={!!ocupado} onClick={() => reler(config)}>Reler modelo</Botao>
          <Botao variante="secundario" disabled={!!ocupado || !alterada} onClick={salvar}>Salvar configurações</Botao>
          <Botao variante="primario" disabled={!!ocupado || !podeAplicar} onClick={aplicar}>Aplicar</Botao>
        </>
      }
      sobreposicao={notificacao ? <Notificacao notificacao={notificacao} aoFechar={fecharNotificacao} /> : null}
    >
      {secao === "niveis" && (
        <>
          <AvisoDaLegenda situacao={legenda} />
          <SecaoNiveis
            niveis={niveis}
            referencia={referencias.find((r) => r.valor === config.referencia)?.rotulo.toLowerCase() ?? ""}
            preferenciais={config.coresPreferenciais}
            semCategoria={!config.incluirPisos && !config.incluirVigas}
            ocupado={!!ocupado}
            aoMudarCor={mudarCor}
            aoSelecionar={(cotaMm) => enviarParaORevit({ tipo: "selecionar", cotaMm })}
            opcoes={opcoes}
          />
        </>
      )}
      {secao === "configuracoes" && (
        <SecaoConfiguracoes config={config} aoMudar={mudar} tiposDeCota={estado.tiposDeCota} quantasVistas={estado.quantasVistas} />
      )}
      {secao === "legenda" && (
        <SecaoLegenda
          legenda={config.legenda}
          situacao={legenda}
          aoMudar={mudarLegenda}
          tiposDeTexto={estado.tiposDeTexto ?? []}
          linhasDaBorda={estado.linhasDaBorda ?? []}
          linhaPadrao={estado.linhaPadraoDaBorda ?? null}
          niveis={niveis}
        />
      )}
      {secao === "cores" && (
        <SecaoCores
          cores={config.coresPreferenciais}
          coresDeFabrica={estado.coresDeFabrica ?? []}
          aoMudar={(coresPreferenciais) => mudar({ coresPreferenciais }, true, 300)}
          quantosNiveis={niveis.length}
          quantosEscolhidos={niveis.filter((nivel) => config.cores[String(nivel.cotaMm)]).length}
          aoLimparEscolhidas={() => mudar({ cores: {} }, true)}
        />
      )}
    </JanelaDeConfiguracao>
  );
}
