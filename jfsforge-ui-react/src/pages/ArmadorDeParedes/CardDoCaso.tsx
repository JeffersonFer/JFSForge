import { useState } from "react";
import { Aviso, Botao, BotaoIcone, Campo, EntradaNumerica, Explicacao, Grupo, Interruptor, Selo } from "../../ui";
import { faltasDoCaso, type SituacaoDoCaso } from "./casos";
import { contar, formatar, juntar } from "./textos";
import type { Caso, Ocupado, ResultadoDoCaso } from "./tipos";
import styles from "./ArmadorDeParedes.module.css";

type Props = {
  caso: Caso;
  numero: number;
  situacao: SituacaoDoCaso;
  ocupado: Ocupado;
  configuracaoOk: boolean;
  referenciaPadraoCm: number;
  /** Altura da fiada: a cinta aparece pela cota um módulo acima do bloco escolhido. */
  moduloCm: number;
  alterar: (patch: Partial<Caso>) => void;
  trocarCor: () => void;
  /** Sem ele (modo Seleção), as paredes do caso não mudam por aqui. */
  selecionarParedes?: () => void;
  selecionarCintas: () => void;
  mostrar: (ids: number[]) => void;
  processar: () => void;
  limpar: () => void;
  /** Sem ele (modo Seleção), o caso não pode ser excluído por aqui. */
  excluir?: () => void;
};

const SELO: Record<SituacaoDoCaso, { tom: "destaque" | "forte" | "neutro"; texto: string; dica: string }> = {
  falta: { tom: "neutro", texto: "Por configurar", dica: "" },
  pronto: { tom: "destaque", texto: "Pronto", dica: "Pronto para processar" },
  processado: { tom: "forte", texto: "Processado", dica: "O aço deste caso está no modelo" },
  alterado: { tom: "neutro", texto: "Alterado", dica: "Mudou depois de processar: reprocesse para atualizar o aço" },
};

/** Um caso: paredes, cintas, vergas, referência do detalhamento e canaleta. Textos longos ficam no "?" de cada linha. */
export function CardDoCaso(props: Props) {
  const { caso, ocupado } = props;
  const faltas = faltasDoCaso(caso);
  const pronto = faltas.length === 0;
  const temParedes = caso.paredes.length > 0;
  const temCintas = caso.cintas.length > 0;
  const travado = !!ocupado;
  const esperando = (acao: NonNullable<Ocupado>["acao"]) => ocupado?.acao === acao && ocupado.casoId === caso.id;

  const portas = caso.paredes.reduce((soma, p) => soma + p.portas, 0);
  const janelas = caso.paredes.reduce((soma, p) => soma + p.janelas, 0);
  const niveis = [...new Set(caso.paredes.map((p) => p.nivel).filter(Boolean))];
  const usaOutraReferencia = caso.referenciaCm != null;
  const referencia = caso.referenciaCm ?? props.referenciaPadraoCm;
  const referenciaInvalida = !Number.isFinite(referencia);
  const alterarVergas = (patch: Partial<Caso["vergas"]>) => props.alterar({ vergas: { ...caso.vergas, ...patch } });

  const selo = SELO[props.situacao];
  const motivo = !pronto ? `Falta: ${juntar(faltas)}.` : !props.configuracaoOk ? "Corrija as Configurações." : undefined;

  return (
    <Grupo>
      <div className={styles.cabecalhoDoCard}>
        <button
          type="button" className={styles.amostraDeCor} style={{ background: caso.cor }} disabled={travado} onClick={props.trocarCor}
          title="Cor das paredes deste caso no Revit. Clique para sortear outra." aria-label={`Trocar a cor do caso "${caso.nome}"`}
        />
        <span className={styles.numeroDoCard}>{props.numero}.</span>
        <input
          className={styles.nomeDoCard} value={caso.nome} onChange={(evento) => props.alterar({ nome: evento.target.value })}
          aria-label="Nome do caso" title="Nome do caso (aparece no histórico de desfazer do Revit)" spellCheck={false}
        />
        <Selo tom={selo.tom} dica={props.situacao === "falta" ? `Falta: ${juntar(faltas)}` : selo.dica}>{selo.texto}</Selo>
        {props.excluir && <BotaoIcone tom="perigo" pequeno rotulo={`Excluir o caso "${caso.nome}"`} disabled={travado} onClick={props.excluir}>×</BotaoIcone>}
      </div>

      <Campo
        rotulo="Paredes"
        ajuda={temParedes ? `${contar(caso.paredes.length, "parede")}${niveis.length > 0 ? ` · ${juntar(niveis)}` : ""} · ${contar(portas, "porta")}, ${contar(janelas, "janela")}` : "Nenhuma parede ainda"}
        explicacao={!props.selecionarParedes
          ? "As paredes selecionadas que estão neste caso. Só elas são armadas; as outras paredes do caso ficam como estão."
          : caso.origem === "personalizado"
          ? "Escolha as paredes deste caso numa vista 3D só com as paredes (veja Configurações › Seleção no Revit). Elas saem dos outros casos, para não serem armadas duas vezes."
          : "As paredes desta altura. Alterar abre uma vista 3D só com as paredes: pode tirar ou acrescentar, e as acrescentadas saem dos outros casos."}
      >
        {temParedes && <Botao variante="texto" disabled={travado} onClick={() => props.mostrar(caso.paredes.map((p) => p.id))}>Mostrar</Botao>}
        {props.selecionarParedes && (
          <Botao variante="secundario" disabled={travado} onClick={props.selecionarParedes}>
            {esperando("paredes") ? "Selecionando…" : temParedes ? "Alterar" : "Selecionar"}
          </Botao>
        )}
      </Campo>

      <Campo
        rotulo="Cintas"
        ajuda={!temParedes ? "Escolha as paredes primeiro" : !temCintas ? "Nenhuma cinta ainda" : undefined}
        explicacao={<>
          <p>Selecione um bloco de cada cinta de amarração (um por altura basta), numa vista 3D com os blocos de uma parede do caso (muda em Configurações › Seleção no Revit). A cota é medida da base da parede, então serve para todos os pavimentos do caso.</p>
          <p>Cada cota vira uma linha de aço horizontal em todas as paredes do caso, cortada nas aberturas e com dobras nos encontros.</p>
          <p><strong>só externo / inteira</strong> (clique para trocar): em parede que está só em parte no perímetro externo, a cinta “só externo” fica apenas no trecho externo (a barra termina no encontro e dobra como num L); “inteira” vai na parede toda. Nas outras paredes não muda nada.</p>
        </>}
        apagado={!temParedes}
        dica={caso.blocosForaDoCaso > 0 ? `${contar(caso.blocosForaDoCaso, "bloco")} fora das paredes do caso, ignorado(s)` : undefined}
      >
        {temCintas && (
          <span className={styles.chips}>
            {caso.cintas.map((cota) => (
              <span key={cota.cm} className={styles.chip} title={`${contar(cota.blocos.length, "bloco")} a ${formatar(cota.cm)} cm (cinta chamada um módulo acima)`}>
                {formatar(cota.cm + props.moduloCm)} cm
                <button type="button" className={`${styles.marcaDaCinta} ${cota.soNoTrechoExterno ? styles.marcaDaCintaLigada : ""}`}
                  aria-pressed={cota.soNoTrechoExterno} disabled={travado}
                  title={cota.soNoTrechoExterno ? "Só no trecho externo das paredes parcialmente externas. Clique para a parede inteira." : "Parede inteira. Clique para só no trecho externo."}
                  onClick={() => props.alterar({ cintas: caso.cintas.map((c) => (c === cota ? { ...c, soNoTrechoExterno: !c.soNoTrechoExterno } : c)) })}>
                  {cota.soNoTrechoExterno ? "só externo" : "inteira"}
                </button>
                <BotaoIcone tom="perigo" pequeno rotulo={`Tirar a cinta a ${formatar(cota.cm + props.moduloCm)} cm`} disabled={travado}
                  onClick={() => props.alterar({ cintas: caso.cintas.filter((c) => c !== cota) })}>×</BotaoIcone>
              </span>
            ))}
          </span>
        )}
        <Botao variante="secundario" disabled={!temParedes || travado} onClick={props.selecionarCintas}>
          {esperando("cintas") ? "Selecionando…" : temCintas ? "Alterar" : "Selecionar blocos"}
        </Botao>
      </Campo>

      <Campo
        rotulo="Vergas e contravergas"
        explicacao={<>
          <p><strong>Verga</strong>: aço sobre portas e janelas. <strong>Contraverga</strong>: aço sob janelas. O comprimento é o dos blocos tocados, com apoio de cada lado (Configurações › Regras).</p>
          <p>Vãos que caem na cota de uma cinta são pulados: a cinta já faz o papel.</p>
          <p>Portas e janelas <strong>lintel</strong> (Configurações › Identificação) são armadas sempre, com o aço do lintel, mesmo com as vergas desligadas.</p>
        </>}
        apagado={!caso.vergas.ligado}
        erro={faltas.includes("o que armar nas aberturas") ? "Escolha ao menos uma." : undefined}
      >
        {caso.vergas.ligado && (
          <span className={styles.alternancias}>
            <Alternancia rotulo="Portas" dica={`Verga sobre portas · ${contar(portas, "porta")}`} ligado={caso.vergas.portas} aoMudar={(ligado) => alterarVergas({ portas: ligado })} />
            <Alternancia rotulo="Janelas" dica={`Verga sobre janelas · ${contar(janelas, "janela")}`} ligado={caso.vergas.janelas} aoMudar={(ligado) => alterarVergas({ janelas: ligado })} />
            <Alternancia rotulo="Contraverga" dica={`Contraverga sob janelas · ${contar(janelas, "janela")}`} ligado={caso.vergas.contravergas} aoMudar={(ligado) => alterarVergas({ contravergas: ligado })} />
          </span>
        )}
        <Interruptor ligado={caso.vergas.ligado} aoMudar={(ligado) => alterarVergas({ ligado })} rotuloAcessivel="Armar vergas e contravergas" />
      </Campo>

      <Campo
        rotulo="Referência do detalhamento"
        explicacao="Cota de onde parte o H_DETALHE das barras, medida da base de cada parede. Por padrão, a de todos os casos (no topo desta tela); mude só se este caso precisar."
        alterado={usaOutraReferencia}
        erro={referenciaInvalida ? "Informe um número." : undefined}
        dica={usaOutraReferencia ? undefined : "Padrão de todos os casos"}
        acao={usaOutraReferencia
          ? <BotaoIcone tom="destaque" pequeno rotulo={`Voltar ao padrão (${formatar(props.referenciaPadraoCm)} cm)`} onClick={() => props.alterar({ referenciaCm: null })}>↺</BotaoIcone>
          : undefined}
      >
        <EntradaNumerica valor={referencia} unidade="cm" invalida={referenciaInvalida} aoMudar={(referenciaCm) => props.alterar({ referenciaCm })}
          rotuloAcessivel="Cota de referência do detalhamento deste caso" />
      </Campo>

      <Campo rotulo="Marcar canaleta" explicacao="SP_CANALETA = 1 nos blocos tocados pelas barras. Blocos dentro de grupos ficam de fora (marque à mão). Antes de armar, todos os blocos das paredes voltam a 0.">
        <Interruptor ligado={caso.marcarCanaleta} aoMudar={(marcarCanaleta) => props.alterar({ marcarCanaleta })} rotuloAcessivel="Marcar canaleta nos blocos" />
      </Campo>

      <RodapeDoCard
        caso={caso} pronto={pronto} faltas={faltas} motivo={motivo} desligado={!pronto || !props.configuracaoOk || travado}
        processando={esperando("processar")} processar={props.processar}
        limpando={esperando("limpar")} podeLimpar={temParedes && !travado} limpar={props.limpar}
      />
    </Grupo>
  );
}

function Alternancia(props: { rotulo: string; dica: string; ligado: boolean; aoMudar: (ligado: boolean) => void }) {
  return (
    <button type="button" className={`${styles.alternancia} ${props.ligado ? styles.alternanciaLigada : ""}`}
      aria-pressed={props.ligado} title={props.dica} onClick={() => props.aoMudar(!props.ligado)}>
      {props.ligado ? "✓ " : ""}{props.rotulo}
    </button>
  );
}

/** Resumo do último processamento (uma linha; erros e detalhes abrem embaixo) e o botão Processar/Reprocessar. */
function RodapeDoCard(props: {
  caso: Caso; pronto: boolean; faltas: string[]; motivo?: string; desligado: boolean; processando: boolean; processar: () => void;
  limpando: boolean; podeLimpar: boolean; limpar: () => void;
}) {
  const { caso } = props;
  const [verDetalhes, setVerDetalhes] = useState(false);
  const resultado = caso.resultado;
  const avisos = resultado ? avisosDoResultado(resultado) : [];

  const resumo = !props.pronto ? `Falta: ${juntar(props.faltas)}`
    : resultado?.impedido ? "Não armado: aço horizontal em grupo nas paredes"
    : resultado ? `${contar(resultado.cintas, "cinta")} · ${contar(resultado.vergas, "verga")} · ${contar(resultado.contravergas, "contraverga")}${resultado.linteis > 0 ? ` · ${contar(resultado.linteis, "lintel", "lintéis")}` : ""}${resultado.emendas > 0 ? ` · ${contar(resultado.emendas, "emenda")}` : ""} · ${contar(resultado.blocosMarcados, "bloco")} com canaleta`
    : caso.processado ? "Processado"
    : "Pronto para processar";

  return (
    <>
      {verDetalhes && avisos.length > 0 && (
        <div className={styles.resultado}>
          <Aviso tom={resultado!.erros.length > 0 ? "atencao" : "informacao"} titulo="Último processamento">
            <ul className={styles.lista}>{avisos.map((aviso, i) => <li key={i}>{aviso}</li>)}</ul>
          </Aviso>
        </div>
      )}
      <div className={styles.acoesDoCard}>
        <span className={styles.resumoDoCard}>
          {resumo}
          {avisos.length > 0 && (
            <button type="button" className={`${styles.link} ${resultado!.erros.length > 0 ? styles.linkDeErro : ""}`} onClick={() => setVerDetalhes((ver) => !ver)}>
              {verDetalhes ? "ocultar" : resultado!.erros.length > 0 ? contar(resultado!.erros.length, "aviso") : "detalhes"}
            </button>
          )}
        </span>
        <Botao variante="texto" disabled={!props.podeLimpar} title="Apagar o aço horizontal das paredes e desmarcar a canaleta" onClick={props.limpar}>
          {props.limpando ? "Limpando…" : "Limpar"}
        </Botao>
        <Explicacao titulo={caso.processado ? "Reprocessar" : "Processar"}>
          Primeiro limpa as paredes do caso (apaga todo o aço horizontal delas, inclusive o feito à mão, e põe SP_CANALETA = 0 em todos os blocos), depois arma com a configuração atual. Parede com aço em grupo é pulada. Tudo num só Ctrl+Z.
        </Explicacao>
        <Botao variante={caso.processado ? "refazer" : "primario"} disabled={props.desligado} title={props.motivo} onClick={props.processar}>
          {props.processando ? "Processando…" : caso.processado ? "Reprocessar" : "Processar"}
        </Botao>
      </div>
    </>
  );
}

function avisosDoResultado(resultado: ResultadoDoCaso): string[] {
  const avisos = [...resultado.erros];
  if (resultado.acosApagados > 0) avisos.push(`${contar(resultado.acosApagados, "barra")} que já estava(m) nas paredes apagada(s) antes de armar.`);
  if (resultado.blocosEmGrupo > 0) avisos.push(`${contar(resultado.blocosEmGrupo, "bloco")} em grupo: marque a canaleta à mão.`);
  if (resultado.aberturasNaCotaDaCinta > 0) avisos.push(`${contar(resultado.aberturasNaCotaDaCinta, "verga/contraverga", "vergas/contravergas")} pulada(s): na cota de uma cinta.`);
  return avisos;
}
