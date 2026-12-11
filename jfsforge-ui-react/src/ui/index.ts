// Design system das janelas do JFS Forge. Importe daqui (ex.: import { Campo, Grupo } from "../../ui").
// O tema (cores, tipografia) vem de tema.css, aplicado pela JanelaDeConfiguracao (classe .temaJfs).
import "./tema.css";

export { Abas, type Aba } from "./Abas/Abas";
export { Aviso, NotaDeRodape } from "./Aviso/Aviso";
export { Botao } from "./Botao/Botao";
export { BotaoIcone, EspacoDeBotaoIcone } from "./BotaoIcone/BotaoIcone";
export { Campo } from "./Campo/Campo";
export { DialogoDeConfirmacao } from "./Dialogo/Dialogo";
export { Explicacao } from "./Explicacao/Explicacao";
export { EntradaDeTexto } from "./EntradaDeTexto/EntradaDeTexto";
export { EntradaNumerica, lerNumero } from "./EntradaNumerica/EntradaNumerica";
export { CabecalhoDeSecao, Grupo, TituloDeBloco } from "./Grupo/Grupo";
export { Interruptor } from "./Interruptor/Interruptor";
export {
  JanelaCarregando, JanelaErro, JanelaDeConfiguracao, Selo, SeparadorDeAcoes,
  type EstadoDoRodape, type GrupoDeNavegacao, type ItemDeNavegacao,
} from "./JanelaDeConfiguracao/JanelaDeConfiguracao";
export { Notificacao, type DadosDaNotificacao } from "./Notificacao/Notificacao";
export { ParedeAnimada } from "./ParedeAnimada/ParedeAnimada";
export { Segmentado, type OpcaoDoSegmentado } from "./Segmentado/Segmentado";
export { Selecao, type OpcaoDaSelecao } from "./Selecao/Selecao";
export { Celula, SoAoPassarOMouse, Tabela, TituloDeColuna, TituloDeLinha } from "./Tabela/Tabela";
