using JFSForge.Core.PrimeiraFiada.Configuracao;
using JFSForge.Core.PrimeiraFiada.Regras;

namespace JFSForge.Core.PrimeiraFiada.Modulacao
{
    /// <summary>Contribuição de uma regra no custo de um candidato (para o relatório "por que este venceu").</summary>
    public sealed class ParcelaDeCusto
    {
        public string RegraId { get; }
        public string RegraNome { get; }

        /// <summary>Custo já multiplicado pelo peso.</summary>
        public double Custo { get; }

        public string? Motivo { get; }

        public ParcelaDeCusto(string regraId, string regraNome, double custo, string? motivo)
        {
            RegraId = regraId;
            RegraNome = regraNome;
            Custo = custo;
            Motivo = motivo;
        }

        public override string ToString() => $"{RegraNome}: {Custo:0.##}" + (Motivo != null ? $" ({Motivo})" : "");
    }

    /// <summary>Um candidato aprovado nas restrições, com o custo total e as parcelas.</summary>
    public sealed class CandidatoAvaliado
    {
        public Candidato Candidato { get; }
        public double CustoTotal { get; }
        public IReadOnlyList<ParcelaDeCusto> Parcelas { get; }

        public CandidatoAvaliado(Candidato candidato, double custoTotal, IReadOnlyList<ParcelaDeCusto> parcelas)
        {
            Candidato = candidato;
            CustoTotal = custoTotal;
            Parcelas = parcelas;
        }

        public override string ToString() => $"{Candidato.Resumo()} = {CustoTotal:0.##}";
    }

    /// <summary>Resultado da modulação de um segmento.</summary>
    public sealed class ResultadoDaModulacao
    {
        public SegmentoDeModulacao Segmento { get; }

        /// <summary>Melhor candidato, ou null se nenhum passou nas restrições.</summary>
        public CandidatoAvaliado? Escolhido { get; }

        /// <summary>Os melhores candidatos aprovados, do menor para o maior custo (inclui o escolhido).</summary>
        public IReadOnlyList<CandidatoAvaliado> Melhores { get; }

        public int Gerados { get; }
        public int Eliminados { get; }

        /// <summary>Motivo de eliminação mais frequente, por regra (útil quando nada sobra).</summary>
        public IReadOnlyDictionary<string, int> EliminacoesPorRegra { get; }

        public IReadOnlyList<string> Avisos { get; }

        public ResultadoDaModulacao(SegmentoDeModulacao segmento, CandidatoAvaliado? escolhido, IReadOnlyList<CandidatoAvaliado> melhores,
                                    int gerados, int eliminados, IReadOnlyDictionary<string, int> eliminacoesPorRegra, IReadOnlyList<string> avisos)
        {
            Segmento = segmento;
            Escolhido = escolhido;
            Melhores = melhores;
            Gerados = gerados;
            Eliminados = eliminados;
            EliminacoesPorRegra = eliminacoesPorRegra;
            Avisos = avisos;
        }

        /// <summary>O mesmo resultado com mais um aviso.</summary>
        public ResultadoDaModulacao ComAviso(string aviso)
            => new(Segmento, Escolhido, Melhores, Gerados, Eliminados, EliminacoesPorRegra, Avisos.Append(aviso).ToList());
    }

    /// <summary>
    /// Gera os candidatos de um segmento, descarta os que violam restrições e escolhe o de menor custo (D10).
    /// </summary>
    public static class AvaliadorDeModulacao
    {
        /// <summary>Quantos dos melhores candidatos guardar no resultado (para relatório e otimização).</summary>
        public const int QuantidadeDeMelhores = 10;

        /// <param name="acertarBatentes">Inclui os candidatos do gerador das aberturas (falso dentro das zonas dele).</param>
        public static ResultadoDaModulacao Modular(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao, bool acertarBatentes = true)
        {
            var geracao = GeradorDeCandidatos.Gerar(segmento, configuracao, acertarBatentes);
            var resultado = Avaliar(segmento, configuracao, geracao.Candidatos, geracao.Truncado);

            // Trecho ficaria vazio com os blocos em uso: libera todos os blocos só para este trecho (fallback) e avisa no fim.
            if (resultado.Escolhido == null && segmento.ComprimentoCm > configuracao.Tolerancias.FechamentoCm)
            {
                var linhaLiberada = segmento.Linha.ComTodosOsBlocosEmUso();
                if (!ReferenceEquals(linhaLiberada, segmento.Linha))
                {
                    var segmentoLiberado = segmento.ComLinha(linhaLiberada);
                    var geracaoLiberada = GeradorDeCandidatos.Gerar(segmentoLiberado, configuracao, acertarBatentes);
                    var resultadoLiberado = Avaliar(segmentoLiberado, configuracao, geracaoLiberada.Candidatos, geracaoLiberada.Truncado);
                    if (resultadoLiberado.Escolhido != null)
                        return resultadoLiberado.ComAviso($"{segmento.Descricao}: trecho resolvido liberando blocos fora de uso.");
                }
            }

            return resultado;
        }

        /// <summary>
        /// Tira os repetidos que a fusão criou. Só os fundidos podem repetir (o gerador já não repete): a comparação completa
        /// só é feita para eles e para os não fundidos com as mesmas peças.
        /// </summary>
        private static IReadOnlyList<Candidato> SemRepetidosDaFusao(IReadOnlyList<Candidato> candidatos)
        {
            var fundidos = candidatos.Where(candidato => candidato.FoiFundido).ToList();
            if (fundidos.Count == 0)
                return candidatos;

            // A chave das peças (texto) só é montada para quem tem a mesma quantidade de peças de algum fundido.
            var quantidadesDosFundidos = fundidos.Select(candidato => candidato.Quantidade).ToHashSet();
            var pecasDosFundidos = fundidos.Select(candidato => Candidato.ChaveDasPecas(candidato.Pecas)).ToHashSet();
            bool PodeSerRepetido(Candidato candidato)
                => candidato.FoiFundido
                || (quantidadesDosFundidos.Contains(candidato.Quantidade) && pecasDosFundidos.Contains(Candidato.ChaveDasPecas(candidato.Pecas)));

            var vistos = new HashSet<string>();
            return candidatos.Where(candidato => !PodeSerRepetido(candidato) || vistos.Add(candidato.Assinatura())).ToList();
        }

        /// <summary>Aplica as regras a candidatos já montados (ex.: a 2ª fiada defasada, D18) e escolhe o de menor custo.</summary>
        public static ResultadoDaModulacao Avaliar(SegmentoDeModulacao segmento, ConfiguracaoPrimeiraFiada configuracao,
                                                   IReadOnlyList<Candidato> candidatos, bool truncado = false)
        {
            var avisos = new List<string>();
            // D25: a fusão (34 + 4 = 39) faz candidatos diferentes ficarem iguais; repetidos tomariam o lugar de alternativas
            // entre os melhores (que o planejador usa para a amarração com a 2ª fiada).
            var geracao = new GeradorDeCandidatos.Resultado(SemRepetidosDaFusao(candidatos), truncado);

            if (geracao.Truncado)
                avisos.Add($"{segmento.Descricao}: limite de {GeradorDeCandidatos.MaximoDeCandidatos} candidatos atingido; a escolha pode não ser a melhor.");

            var regrasAtivas = RegistroDeRegras.Ativas(segmento.Linha, configuracao);
            var restricoes = regrasAtivas.Where(regraAtiva => regraAtiva.Regra.Tipo == TipoDeRegra.Restricao).ToList();
            var preferencias = regrasAtivas.Where(regraAtiva => regraAtiva.Regra.Tipo == TipoDeRegra.Preferencia).ToList();
            var contexto = new ContextoDeAvaliacao(segmento, configuracao);

            var aprovados = new List<CandidatoAvaliado>();
            var eliminacoesPorRegra = new Dictionary<string, int>();
            var quantidadeDeEliminados = 0;

            foreach (var candidato in geracao.Candidatos)
            {
                var restricaoVioladaPrimeiro = restricoes.FirstOrDefault(restricao => restricao.Regra.Avaliar(candidato, contexto).Elimina);

                if (restricaoVioladaPrimeiro != null)
                {
                    quantidadeDeEliminados++;
                    var regraId = restricaoVioladaPrimeiro.Regra.Id;
                    eliminacoesPorRegra[regraId] = eliminacoesPorRegra.TryGetValue(regraId, out var quantidadeAnterior) ? quantidadeAnterior + 1 : 1;
                    continue;
                }

                var parcelas = new List<ParcelaDeCusto>();
                var custoTotal = 0.0;

                foreach (var preferencia in preferencias)
                {
                    var resultado = preferencia.Regra.Avaliar(candidato, contexto);
                    if (resultado.Custo <= 0)
                        continue;

                    var custoComPeso = resultado.Custo * preferencia.Peso;
                    custoTotal += custoComPeso;
                    parcelas.Add(new ParcelaDeCusto(preferencia.Regra.Id, preferencia.Regra.Nome, custoComPeso, resultado.Motivo));
                }

                aprovados.Add(new CandidatoAvaliado(candidato, custoTotal, parcelas));
            }

            // Ordenação estável: empates ficam na ordem de geração, então o resultado é sempre o mesmo para a mesma entrada.
            var melhores = aprovados
                .Select((avaliado, ordemDeGeracao) => (avaliado, ordemDeGeracao))
                .OrderBy(item => item.avaliado.CustoTotal)
                .ThenBy(item => item.ordemDeGeracao)
                .Take(QuantidadeDeMelhores)
                .Select(item => item.avaliado)
                .ToList();

            var escolhido = melhores.FirstOrDefault();

            if (escolhido == null && segmento.ComprimentoCm > configuracao.Tolerancias.FechamentoCm)
            {
                var motivo = geracao.Candidatos.Count == 0
                    ? $"nenhuma combinação de peças fecha {segmento.ComprimentoCm:0.#} cm com a opção \"{configuracao.ForaDoModulo.Comportamento}\""
                    : $"todas as {geracao.Candidatos.Count} combinações violam restrições ({string.Join(", ", eliminacoesPorRegra.Select(eliminacao => $"{eliminacao.Key}: {eliminacao.Value}"))})";

                avisos.Add($"{segmento.Descricao}: trecho sem modulação — {motivo}.");
            }

            return new ResultadoDaModulacao(segmento, escolhido, melhores, geracao.Candidatos.Count, quantidadeDeEliminados, eliminacoesPorRegra, avisos);
        }
    }
}
