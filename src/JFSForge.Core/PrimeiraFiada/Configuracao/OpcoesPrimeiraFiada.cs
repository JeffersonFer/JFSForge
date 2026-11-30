namespace JFSForge.Core.PrimeiraFiada.Configuracao
{
    /// <summary>Quem passa na 1ª fiada num canto em L (quando nenhuma das paredes tem blocos ainda).</summary>
    public enum RegraDoL
    {
        Horizontal,
        Vertical,
        MaisLonga,
        MaisCurta
    }

    /// <summary>Quem passa na 1ª fiada num T.</summary>
    public enum RegraDoT
    {
        /// <summary>A parede contínua (cabeça do T) passa, com a peça de T centrada no pé.</summary>
        Cabeca,

        /// <summary>O pé do T atravessa a cabeça.</summary>
        Pe
    }

    /// <summary>Quem passa na 1ª fiada num cruzamento.</summary>
    public enum RegraDaCruz
    {
        Horizontal,
        Vertical,
        MaisLonga
    }

    /// <summary>Quem passa na 1ª fiada num encontro oblíquo.</summary>
    public enum RegraDoObliquo
    {
        MaisProximaDaHorizontal,
        MaisLonga
    }

    /// <summary>Critério de desempate quando a regra não decide (ex.: duas paredes a 45°, ou de mesmo comprimento).</summary>
    public enum Desempate
    {
        /// <summary>A parede criada antes (menor Id) passa.</summary>
        MaisAntiga,

        /// <summary>A parede criada depois (maior Id) passa.</summary>
        MaisNova
    }

    /// <summary>O que fazer com um trecho cujo comprimento não fecha no módulo.</summary>
    public enum ComportamentoForaDoModulo
    {
        /// <summary>Deixa uma folga na ponta livre, até o limite configurado, com aviso.</summary>
        FolgaNaPontaLivre,

        /// <summary>
        /// Padrão: distribui a diferença nas juntas, para mais ou para menos (juntas variáveis), com aviso — nunca deixa o
        /// trecho sem bloco. Só a sobra que nenhuma combinação de peças fecha (menos que o menor passo, 5 cm na linha 14).
        /// </summary>
        DistribuirNasJuntas,

        /// <summary>Não lança o trecho, com aviso.</summary>
        NaoLancar
    }

    /// <summary>Como decidir quem passa nos encontros livres da parede processada (D15).</summary>
    public enum ModoDeOtimizacao
    {
        /// <summary>A regra configurada decide sempre.</summary>
        SoRegra,

        /// <summary>Testa as combinações dos encontros livres e fica com a de menor custo.</summary>
        Livre,

        /// <summary>Segue a regra e só desvia se o ganho superar o limiar.</summary>
        ComLimiar
    }
}
