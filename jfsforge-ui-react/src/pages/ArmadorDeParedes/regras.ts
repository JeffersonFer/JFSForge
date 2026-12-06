/** Campos e validação de Configurações › Regras. */
import { REGRAS_DE_FABRICA, transpasseDe, type Regras } from "./tipos";

/** As regras medidas em cm (o resto, tipos de aço e lintel, fica em Identificação). */
type RegraNumerica = { [C in keyof Regras]: Regras[C] extends number ? C : never }[keyof Regras];

type CampoDeRegra = { chave: RegraNumerica; rotulo: string; explicacao: string; minimo: number };

export const CAMPOS_DAS_REGRAS: CampoDeRegra[] = [
  { chave: "comprimentoMinimoCm", rotulo: "Comprimento mínimo da barra", explicacao: "Trecho de cinta entre aberturas mais curto que isso não vira barra.", minimo: 0 },
  { chave: "vaoLimiteCm", rotulo: "Vão limite da verga", explicacao: "Vãos até este valor usam o apoio curto; acima, o apoio longo.", minimo: 1 },
  { chave: "apoioVaoCurtoCm", rotulo: "Apoio da verga (vão curto)", explicacao: "Quanto a verga avança de cada lado de um vão curto.", minimo: 0 },
  { chave: "apoioVaoLongoCm", rotulo: "Apoio da verga (vão longo)", explicacao: "Quanto a verga avança de cada lado de um vão longo.", minimo: 0 },
  { chave: "extensaoContravergaCm", rotulo: "Apoio da contraverga", explicacao: "Quanto a contraverga avança de cada lado da janela.", minimo: 0 },
  { chave: "acrescimoNaDobraCm", rotulo: "Acréscimo na dobra de encontro", explicacao: "A barra cresce isso na ponta que dobra para dentro de outra parede.", minimo: 0 },
  { chave: "espacamentoDoDetalhamentoCm", rotulo: "Espaçamento das camadas do detalhamento", explicacao: "Distância entre as camadas de barras no H_DETALHE.", minimo: 1 },
];

/** Barras longas: emendas com transpasse (o transpasse por bitola fica à parte, por tipo de aço). */
export const CAMPOS_DAS_EMENDAS: CampoDeRegra[] = [
  {
    chave: "comprimentoMaximoCm", rotulo: "Comprimento máximo da barra", minimo: 100,
    explicacao: "Comprimento comercial: nenhuma barra passa disso, contando dobras e transpasses. Acima, o aço é dividido em barras emendadas, a partir da ponta A da parede.",
  },
  {
    chave: "comprimentoMinimoDaEmendaCm", rotulo: "Comprimento mínimo da última barra", minimo: 0,
    explicacao: "Se a barra que completa a emenda ficar mais curta que isso, a barra anterior encolhe para ela chegar a este comprimento.",
  },
  {
    chave: "desencontroDoDetalhamentoCm", rotulo: "Desencontro do detalhamento nas emendas", minimo: 0,
    explicacao: "Barras vizinhas de uma emenda alternam o H_DETALHE por este valor, para as linhas não se sobreporem.",
  },
];

const TODOS_OS_CAMPOS = [...CAMPOS_DAS_REGRAS, ...CAMPOS_DAS_EMENDAS];

export const regraValida = (valor: number, minimo: number) => Number.isFinite(valor) && valor >= minimo;

/** Tipos de aço em uso (aço e aço do lintel): os que aparecem no transpasse por bitola. */
export const bitolasEmUso = (regras: Regras) =>
  [...new Set([regras.nomeDoTipoDoAco, regras.nomeDoTipoDoAcoLintel].map((nome) => nome.trim()).filter((nome) => nome !== ""))];

/** Transpasse inválido: negativo, ou grande demais para sobrar trecho nas barras do meio de uma emenda. */
export const transpasseInvalido = (regras: Regras, tipoDoAco: string) => {
  const cm = transpasseDe(regras, tipoDoAco);
  return !regraValida(cm, 0) || regras.comprimentoMaximoCm - 2 * cm < 1;
};

export const contarRegrasInvalidas = (regras: Regras) =>
  TODOS_OS_CAMPOS.filter((c) => !regraValida(regras[c.chave], c.minimo)).length
  + bitolasEmUso(regras).filter((tipo) => transpasseInvalido(regras, tipo)).length
  + (regras.nomeDoTipoDoAco.trim() === "" ? 1 : 0);

export const regrasAlteradas = (regras: Regras) =>
  TODOS_OS_CAMPOS.some((c) => regras[c.chave] !== REGRAS_DE_FABRICA[c.chave])
  || bitolasEmUso(regras).some((tipo) => transpasseDe(regras, tipo) !== transpasseDe(REGRAS_DE_FABRICA, tipo));

/** As regras que ficam em Identificação (tipos de aço e lintel). */
export const CAMPOS_DA_IDENTIFICACAO = ["nomeDoTipoDoAco", "nomeDoTipoDoAcoLintel", "modeloDoLintel", "lintelComoCinta", "lintelComBarraDupla"] as const satisfies readonly (keyof Regras)[];

const escolher = <K extends keyof Regras>(chaves: readonly K[]) =>
  Object.fromEntries(chaves.map((c) => [c, REGRAS_DE_FABRICA[c]])) as Pick<Regras, K>;

/** Padrões de Identificação (restaurar lá não mexe nas medidas, e vice-versa). */
export const identificacaoDeFabrica = () => escolher(CAMPOS_DA_IDENTIFICACAO);

/** Padrões de Regras: as medidas e o transpasse por bitola. */
export const regrasNumericasDeFabrica = () => ({ ...escolher(TODOS_OS_CAMPOS.map((c) => c.chave)), transpassePorBitolaCm: {} });
