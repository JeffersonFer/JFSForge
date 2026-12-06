import { useMemo, useState } from "react";
import { Abas, Aviso, Celula, Grupo, NotaDeRodape, Tabela, TituloDeColuna, TituloDeLinha, type Aba } from "../../ui";
import type { Alvenaria, FormaDeCalculo, QuantitativoAlvenaria, Registro } from "./tipos";
import styles from "./Acompanhar.module.css";

/* ---------------------------------------------------------------------------
 * Seção "Taxas de alvenaria". Um arquivo = um pavimento: um quantitativo só
 * (área de parede, aço, graute), calculado de três formas, sempre lado a lado:
 *   Real                  — o que está modelado;
 *   Simulado sem blocos   — ainda não implementado;
 *   Simulado de pilaretes — ainda não implementado.
 * Taxas:
 *   taxa de aço    = aço (kg)     / área de parede (m²)  → kg/m²
 *   taxa de graute = graute (m³)  / área de parede (m²)  → m³/m²
 * Taxas menores são economia (seta verde ao cair); os totais só mostram a direção.
 * Os simulados mostram também quanto diferem do real.
 * Juntar vários pavimentos (vários arquivos) fica para um app fora do Revit.
 * ------------------------------------------------------------------------- */

/** implementado: false → a coluna aparece, mas só com "não implementado" (o cálculo ainda vai levar um tempo). */
const formas: { id: FormaDeCalculo; rotulo: string; implementado: boolean }[] = [
  { id: "real", rotulo: "Real", implementado: true },
  { id: "semBlocos", rotulo: "Simulado sem blocos", implementado: false },
  { id: "pilaretes", rotulo: "Simulado de pilaretes", implementado: false },
];

/** Marca de uma forma de cálculo que ainda não existe. */
function NaoImplementado() {
  return <span className={styles.naoImplementado}>não implementado</span>;
}

type Sentido = "menorEhMelhor" | "neutro";
type IdDaMedida = "taxaAco" | "taxaGraute" | "area" | "aco" | "graute";
type Medida = {
  id: IdDaMedida; rotulo: string; unidade: string; casas: number; sentido: Sentido; ajuda: string; taxa?: boolean;
  de: (q: QuantitativoAlvenaria) => number | undefined;
};

/** Razão por área; sem área não há taxa. */
const porArea = (valor: number | null | undefined, areaM2: number) =>
  (valor != null && areaM2 > 0 ? valor / areaM2 : undefined);

const medidas: Medida[] = [
  { id: "taxaAco", rotulo: "Taxa de aço", unidade: "kg/m²", casas: 2, sentido: "menorEhMelhor", taxa: true,
    ajuda: "Aço (kg) ÷ área de parede (m²)", de: (q) => porArea(q.acoKg, q.areaM2) },
  { id: "taxaGraute", rotulo: "Taxa de graute", unidade: "m³/m²", casas: 4, sentido: "menorEhMelhor", taxa: true,
    ajuda: "Graute (m³) ÷ área de parede (m²)", de: (q) => porArea(q.grauteM3, q.areaM2) },
  { id: "area", rotulo: "Área de parede", unidade: "m²", casas: 2, sentido: "neutro",
    ajuda: "Área dos blocos + área das aberturas estruturais (largura × altura bruta)", de: (q) => q.areaM2 },
  { id: "aco", rotulo: "Aço", unidade: "kg", casas: 1, sentido: "neutro",
    ajuda: "Massa das barras verticais + horizontais", de: (q) => q.acoKg ?? undefined },
  { id: "graute", rotulo: "Graute", unidade: "m³", casas: 3, sentido: "neutro",
    ajuda: "Volume dos pilaretes + grautes horizontais", de: (q) => q.grauteM3 ?? undefined },
];

/** Valor de uma medida numa forma de cálculo; undefined se essa forma não foi calculada. */
const valorDe = (alvenaria: Alvenaria | undefined, forma: FormaDeCalculo, medida: Medida) => {
  const q = alvenaria?.[forma];
  return q ? medida.de(q) : undefined;
};

const formatadores = new Map<number, Intl.NumberFormat>();
function numero(valor: number | undefined, casas: number) {
  if (valor === undefined || !Number.isFinite(valor)) return "—";
  let formato = formatadores.get(casas);
  if (!formato) {
    formato = new Intl.NumberFormat("pt-BR", { minimumFractionDigits: casas, maximumFractionDigits: casas });
    formatadores.set(casas, formato);
  }
  return formato.format(valor);
}

/** Seta de tendência. Comparação já arredondada nas casas mostradas, para não acusar mudança invisível. */
function tendencia(atual: number | undefined, anterior: number | undefined, casas: number, sentido: Sentido) {
  if (atual === undefined || anterior === undefined) return null;
  const fator = 10 ** casas;
  const delta = Math.round(atual * fator) - Math.round(anterior * fator);
  if (delta === 0) return { seta: "—", classe: styles.neutro, texto: "sem mudança" };
  const subiu = delta > 0;
  const classe = sentido === "neutro" ? styles.neutro : subiu ? styles.ruim : styles.bom;
  return { seta: subiu ? "↑" : "↓", classe, texto: subiu ? "subiu" : "caiu" };
}

/** Simulado em relação ao real, em %. */
function diferenca(real: number | undefined, simulado: number | undefined) {
  if (real === undefined || simulado === undefined || real === 0) return null;
  const pct = ((simulado - real) / real) * 100;
  const texto = numero(Math.abs(pct), 1);
  return texto === "0,0" ? "igual ao real" : `${pct > 0 ? "+" : "−"}${texto} % do real`;
}

/** Valor compacto de célula: número, seta desde o registro anterior e, nos simulados, a diferença do real. */
function Valor(props: { valor: number | undefined; casas: number; anterior?: number; sentido: Sentido; real?: number }) {
  const t = tendencia(props.valor, props.anterior, props.casas, props.sentido);
  const dif = props.real !== undefined ? diferenca(props.real, props.valor) : null;
  return (
    <span className={styles.valorComDiferenca}>
      <span className={styles.contagem}>
        <span className={styles.numero}>{numero(props.valor, props.casas)}</span>
        {t && <span className={`${styles.seta} ${t.classe}`} title={`${t.texto} desde o registro anterior`}>{t.seta}</span>}
      </span>
      {dif && <span className={styles.diferenca}>{dif}</span>}
    </span>
  );
}

/** Uma forma de cálculo dentro do indicador: valor, variação desde o registro anterior e diferença do real. */
function LadoDoIndicador(props: { forma: (typeof formas)[number]; medida: Medida; atual: Alvenaria; antes?: Alvenaria }) {
  const { medida, forma } = props;
  const valor = valorDe(props.atual, forma.id, medida);
  const anterior = valorDe(props.antes, forma.id, medida);
  const t = tendencia(valor, anterior, medida.casas, medida.sentido);
  const dif = forma.id === "real" ? null : diferenca(valorDe(props.atual, "real", medida), valor);
  if (!forma.implementado) {
    return (
      <div className={styles.ladoDoIndicador}>
        <span className={styles.formaDeCalculo}>{forma.rotulo}</span>
        <span className={`${styles.indicadorValor} ${styles.valorApagado}`}>—</span>
        <NaoImplementado />
      </div>
    );
  }
  return (
    <div className={styles.ladoDoIndicador}>
      <span className={styles.formaDeCalculo}>{forma.rotulo}</span>
      <span className={styles.indicadorValor}>
        {numero(valor, medida.casas)}
        {valor !== undefined && <span className={styles.indicadorUnidade}>{medida.unidade}</span>}
      </span>
      <span className={styles.indicadorVariacao}>
        {valor === undefined ? "não calculado"
          : t ? (<><span className={`${styles.seta} ${t.classe}`}>{t.seta}</span>
            {t.seta === "—" ? "sem mudança" : `antes ${numero(anterior, medida.casas)}`}</>)
          : "primeiro registro"}
      </span>
      {dif && <span className={styles.diferenca}>{dif}</span>}
    </div>
  );
}

/** Indicador de uma taxa: as três formas de cálculo lado a lado. */
function Indicador(props: { medida: Medida; atual: Alvenaria; antes?: Alvenaria }) {
  return (
    <div className={`${styles.indicador} ${styles.indicadorDestaque}`} title={props.medida.ajuda}>
      <span className={styles.indicadorRotulo}>{props.medida.rotulo}</span>
      <div className={styles.ladosDoIndicador}>
        {formas.map((forma) => (
          <LadoDoIndicador key={forma.id} forma={forma} medida={props.medida} atual={props.atual} antes={props.antes} />
        ))}
      </div>
    </div>
  );
}

export function SecaoTaxas({ historico, carregando }: { historico: Registro[]; carregando: boolean }) {
  const [medidaDoHistorico, setMedidaDoHistorico] = useState<IdDaMedida>("taxaAco");

  // Só os registros que já trazem o quantitativo de alvenaria (os antigos não têm).
  const registros = useMemo(() => historico.filter((r) => r.alvenaria), [historico]);
  const ultimo = registros[registros.length - 1]?.alvenaria;
  const penultimo = registros[registros.length - 2]?.alvenaria;

  // Mais recente em cima; a seta compara com o registro anterior, na mesma forma de cálculo.
  const linhasDoHistorico = useMemo(
    () => registros.map((registro, indice) => ({ registro, anterior: registros[indice - 1] })).reverse(),
    [registros],
  );

  if (!ultimo) {
    return (
      <Grupo titulo="Taxas de alvenaria">
        <p className={styles.vazio}>
          {carregando ? "Carregando…" : "Nenhum registro com taxas ainda. Clique em Atualizar para calcular."}
        </p>
      </Grupo>
    );
  }

  const taxas = medidas.filter((m) => m.taxa);
  const totais = medidas.filter((m) => !m.taxa);
  const medidaEscolhida = medidas.find((m) => m.id === medidaDoHistorico) ?? medidas[0];
  const abasDoHistorico: Aba<IdDaMedida>[] = medidas.map((m) => ({ valor: m.id, rotulo: m.rotulo }));
  const real = ultimo.real;
  const temArea = real.areaDosBlocosM2 !== undefined && real.areaDasAberturasM2 !== undefined;
  const temAco = real.acoVerticalKg != null && real.acoHorizontalKg != null;
  const temGraute = real.grauteDosPilaretesM3 != null && real.grauteHorizontalM3 != null;
  const deFora = [
    real.blocosSemArea ? `${real.blocosSemArea} enrijecedor(es) "BE" sem o parâmetro "Área do Bloco"` : null,
    real.aberturasSemMedida ? `${real.aberturasSemMedida} porta(s)/janela(s) "Estrutural" sem largura ou altura bruta` : null,
    real.barrasSemMassa ? `${real.barrasSemMassa} barra(s) sem o parâmetro "Massa"` : null,
    real.grautesSemVolume ? `${real.grautesSemVolume} pilarete(s)/graute(s) horizontal(is) sem o parâmetro "Volume"` : null,
  ].filter((item): item is string => item !== null);

  return (
    <>
      <Grupo
        titulo="Taxas do pavimento"
        descricao={`Registro de ${registros[registros.length - 1].momento}. Um arquivo = um pavimento. Área de parede = blocos + aberturas estruturais.`}
        selo={
          <span className={styles.legenda}>
            <span className={styles.legendaItem}><span className={styles.bom}>↓</span> taxa caiu (economia)</span>
            <span className={styles.legendaItem}><span className={styles.ruim}>↑</span> taxa subiu</span>
          </span>
        }
      >
        <div className={styles.indicadores}>
          {taxas.map((m) => <Indicador key={m.id} medida={m} atual={ultimo} antes={penultimo} />)}
        </div>
        {deFora.length > 0 && (
          <div className={styles.espacoAcima}>
            <Aviso tom="atencao" titulo="Elementos fora do quantitativo real">
              {deFora.join(" · ")}. Eles não entram na soma.
            </Aviso>
          </div>
        )}
      </Grupo>

      <Grupo titulo="Quantitativo" descricao="Seta: comparação com o registro anterior, na mesma forma de cálculo.">
        <Tabela>
          <thead>
            <tr>
              <TituloDeColuna>Medida</TituloDeColuna>
              {formas.map((f) => <TituloDeColuna key={f.id} centro>{f.rotulo}</TituloDeColuna>)}
            </tr>
          </thead>
          <tbody>
            {totais.map((m) => (
              <tr key={m.id}>
                <TituloDeLinha>
                  <span title={m.ajuda}>{m.rotulo} <span className={styles.unidadeDaLinha}>({m.unidade})</span></span>
                </TituloDeLinha>
                {formas.map((f) => (
                  <Celula key={f.id} centro>
                    {!f.implementado ? <NaoImplementado /> : <Valor valor={valorDe(ultimo, f.id, m)} anterior={valorDe(penultimo, f.id, m)} casas={m.casas}
                      sentido={m.sentido} real={f.id === "real" ? undefined : valorDe(ultimo, "real", m)} />}
                  </Celula>
                ))}
              </tr>
            ))}
          </tbody>
        </Tabela>
      </Grupo>
      {(temArea || temAco || temGraute) && (
        <NotaDeRodape>
          {temArea && <>Área real = {numero(real.areaDosBlocosM2, 2)} m² de blocos (enrijecedores "BE")
            + {numero(real.areaDasAberturasM2, 2)} m² de aberturas estruturais (largura × altura bruta).</>}
          {temArea && temAco && <br />}
          {temAco && <>Aço real = {numero(real.acoVerticalKg!, 1)} kg de barras verticais
            + {numero(real.acoHorizontalKg!, 1)} kg de barras horizontais.</>}
          {(temArea || temAco) && temGraute && <br />}
          {temGraute && <>Graute real = {numero(real.grauteDosPilaretesM3!, 3)} m³ de pilaretes
            + {numero(real.grauteHorizontalM3!, 3)} m³ de graute horizontal.</>}
        </NotaDeRodape>
      )}

      <Grupo titulo="Histórico">
        <div className={styles.cabecalhoDaLinha}>
          <Abas abas={abasDoHistorico} atual={medidaDoHistorico} aoEscolher={setMedidaDoHistorico}
            rotuloAcessivel="Medida do histórico" />
        </div>
        <Tabela>
          <thead>
            <tr>
              <TituloDeColuna>Momento</TituloDeColuna>
              {formas.map((f) => (
                <TituloDeColuna key={f.id} centro ajuda={medidaEscolhida.ajuda}>
                  {f.rotulo} ({medidaEscolhida.unidade})
                </TituloDeColuna>
              ))}
            </tr>
          </thead>
          <tbody>
            {linhasDoHistorico.map(({ registro, anterior }) => (
              <tr key={registro.data}>
                <TituloDeLinha><span className={styles.momento} title={registro.data}>{registro.momento}</span></TituloDeLinha>
                {formas.map((f) => (
                  <Celula key={f.id} centro>
                    {!f.implementado ? <NaoImplementado /> : <Valor valor={valorDe(registro.alvenaria, f.id, medidaEscolhida)}
                      anterior={valorDe(anterior?.alvenaria, f.id, medidaEscolhida)}
                      casas={medidaEscolhida.casas} sentido={medidaEscolhida.sentido}
                      real={f.id === "real" ? undefined : valorDe(registro.alvenaria, "real", medidaEscolhida)} />}
                  </Celula>
                ))}
              </tr>
            ))}
          </tbody>
        </Tabela>
      </Grupo>
    </>
  );
}
