import { Botao, Celula, Grupo, Interruptor, Tabela, TituloDeColuna, TituloDeLinha } from "../../ui";
import styles from "./NiveisPisosVigas.module.css";
import { SeletorDeCor } from "./SeletorDeCor";
import type { Nivel } from "./tipos";

/** O que marcar em "Aplicar": cada opção pode estar indisponível, com o motivo. */
export type OpcaoDeAplicar = {
  ligado: boolean;
  aoMudar: (ligado: boolean) => void;
  habilitada: boolean;
  rotulo: string;
  motivo?: string;
};

type Props = {
  niveis: Nivel[];
  /** Ex.: "ponto base" (de onde as cotas são medidas). */
  referencia: string;
  preferenciais: string[];
  semCategoria: boolean;
  ocupado: boolean;
  aoMudarCor: (cotaMm: number, cor: string | null) => void;
  aoSelecionar: (cotaMm: number) => void;
  opcoes: OpcaoDeAplicar[];
};

/** Seção "Níveis": a tabela dos níveis encontrados (cor, quantos pisos e vigas) e o que aplicar. */
export function SecaoNiveis({ niveis, referencia, preferenciais, semCategoria, ocupado, aoMudarCor, aoSelecionar, opcoes }: Props) {
  return (
    <>
      <Grupo
        titulo="Níveis encontrados"
        descricao={`Topo dos pisos e vigas do modelo, em metros, a partir do ${referencia}. Clique na cor para escolher entre as preferenciais, outra cor ou não colorir (o filtro fica com a cor do modelo de vista).`}
      >
        {niveis.length === 0 ? (
          <p className={styles.vazio}>{semCategoria ? "Ligue pisos ou vigas nas configurações." : "Nenhum piso ou viga no modelo."}</p>
        ) : (
          <Tabela>
            <thead>
              <tr>
                <TituloDeColuna>Nível</TituloDeColuna>
                <TituloDeColuna centro>Cor</TituloDeColuna>
                <TituloDeColuna centro>Pisos</TituloDeColuna>
                <TituloDeColuna centro>Vigas</TituloDeColuna>
                <TituloDeColuna centro rotuloAcessivel="Selecionar no modelo" />
              </tr>
            </thead>
            <tbody>
              {niveis.map((nivel) => (
                <tr key={nivel.cotaMm}>
                  <TituloDeLinha><span className={styles.cota}>{nivel.rotulo}</span></TituloDeLinha>
                  <Celula centro>
                    <SeletorDeCor
                      cor={nivel.cor}
                      preferenciais={preferenciais}
                      aoEscolher={(cor) => aoMudarCor(nivel.cotaMm, cor)}
                      rotulo={`Cor do nível ${nivel.rotulo}`}
                    />
                  </Celula>
                  <Celula centro><Numero valor={nivel.pisos} /></Celula>
                  <Celula centro><Numero valor={nivel.vigas} /></Celula>
                  <Celula centro>
                    <Botao variante="texto" disabled={ocupado} onClick={() => aoSelecionar(nivel.cotaMm)}>Selecionar</Botao>
                  </Celula>
                </tr>
              ))}
            </tbody>
          </Tabela>
        )}
      </Grupo>

      <Grupo titulo="Aplicar" descricao="O parâmetro JFS_COTA_TOPO é sempre gravado nos pisos e vigas: é nele que os filtros comparam.">
        <div className={styles.opcoes}>
          {opcoes.map((opcao) => <Opcao key={opcao.rotulo} {...opcao} />)}
        </div>
      </Grupo>
    </>
  );
}

function Numero({ valor }: { valor: number }) {
  return <span className={valor ? styles.numero : styles.zero}>{valor}</span>;
}

function Opcao({ ligado, aoMudar, habilitada, rotulo, motivo }: OpcaoDeAplicar) {
  return (
    <div className={`${styles.opcao} ${habilitada ? "" : styles.opcaoDesligada}`}>
      <Interruptor ligado={ligado && habilitada} aoMudar={aoMudar} desabilitado={!habilitada} rotuloAcessivel={rotulo} />
      <span>
        {rotulo}
        {!habilitada && motivo && <> · <span className={styles.motivo}>{motivo}</span></>}
      </span>
    </div>
  );
}
