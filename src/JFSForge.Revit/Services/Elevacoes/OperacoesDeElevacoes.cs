using Autodesk.Revit.DB;
using JFSForge.Core.Elevacoes;

namespace JFSForge.Revit.Services.Elevacoes
{
    /// <summary>O que uma operação fez, para mostrar ao usuário. Tom: sucesso, aviso ou erro.</summary>
    internal sealed record ResultadoDeElevacoes(string Tom, string Titulo, List<string> Detalhes)
    {
        public static ResultadoDeElevacoes Sucesso(string titulo, IEnumerable<string>? detalhes = null) =>
            new("sucesso", titulo, detalhes?.ToList() ?? new List<string>());

        public static ResultadoDeElevacoes Aviso(string titulo, IEnumerable<string>? detalhes = null) =>
            new("aviso", titulo, detalhes?.ToList() ?? new List<string>());

        public static ResultadoDeElevacoes Erro(string titulo, IEnumerable<string>? detalhes = null) =>
            new("erro", titulo, detalhes?.ToList() ?? new List<string>());

        /// <summary>Sucesso, ou aviso quando sobrou algo que não deu para fazer.</summary>
        public static ResultadoDeElevacoes SucessoOuAviso(bool sobrouAlgo, string titulo, IEnumerable<string> detalhes) =>
            sobrouAlgo ? Aviso(titulo, detalhes) : Sucesso(titulo, detalhes);
    }

    internal enum TipoDeOperacaoDeConjunto { Novo, Adicionar }

    /// <summary>
    /// Paredes escolhidas para um conjunto: um conjunto novo (referência + conexões) ou paredes a mais num que já existe.
    /// Fica guardada enquanto o usuário responde se desconecta as que já estão em outra elevação.
    /// </summary>
    internal sealed record OperacaoDeConjunto(
        TipoDeOperacaoDeConjunto Tipo, List<long> Paredes, long? Referencia = null, string? Conjunto = null, bool CriarElevacao = false,
        long? Elevacao = null)
    {
        /// <summary>Conjunto novo da parede para uma elevação sem vínculo que já existe (vincular parede à elevação).</summary>
        public static OperacaoDeConjunto ParaElevacao(long parede, long elevacao, List<long> conexoes) =>
            new(TipoDeOperacaoDeConjunto.Novo, conexoes, Referencia: parede, Elevacao: elevacao);

        public static OperacaoDeConjunto Novo(long referencia, List<long> conexoes, bool criarElevacao) =>
            new(TipoDeOperacaoDeConjunto.Novo, conexoes, Referencia: referencia, CriarElevacao: criarElevacao);

        public static OperacaoDeConjunto Adicionar(string conjunto, List<long> paredes) =>
            new(TipoDeOperacaoDeConjunto.Adicionar, paredes, Conjunto: conjunto);

        /// <summary>Todas as paredes escolhidas (a referência primeiro, num conjunto novo).</summary>
        public List<long> Escolhidas => Referencia is { } referencia ? Paredes.Prepend(referencia).ToList() : Paredes;
    }

    /// <summary>
    /// Elevações sem vínculo das paredes de uma operação. DaPrincipal: vira a do conjunto novo. DasAnexadas: apagadas ao
    /// anexar. Paredes: elevação (Id) → parede que ela mostra.
    /// </summary>
    internal sealed record ElevacoesSemVinculoDasParedes(ViewSection? DaPrincipal, List<ViewSection> DasAnexadas, Dictionary<long, long> Paredes);

    /// <summary>
    /// O que anexar faz: paredes a desconectar de outros conjuntos, elevações sem vínculo envolvidas, e a pergunta
    /// (uma linha por parede que já tem elevação). Sem linhas, anexa direto.
    /// </summary>
    internal sealed record PlanoDeAnexo(
        List<long> Desconectar, ElevacoesSemVinculoDasParedes SemVinculo, List<string> Linhas, int ParedesComElevacao, int ElevacoesApagadas)
    {
        public bool Pergunta => Linhas.Count > 0;

        public string Titulo => ParedesComElevacao == 1 ? "A parede a anexar já tem elevação" : $"{ParedesComElevacao} paredes a anexar já têm elevação";

        public string RotuloDeConfirmar =>
            ElevacoesApagadas == 0 ? "Desconectar e anexar"
            : ElevacoesApagadas == 1 ? "Apagar a elevação e anexar"
            : $"Apagar as {ElevacoesApagadas} elevações e anexar";
    }

    /// <summary>
    /// Operações sobre as elevações do projeto, cada uma na sua transação e gravando os vínculos: o que o Gerenciador
    /// de Elevações e os atalhos do ribbon fazem. Não pedem nada ao usuário (as escolhas vêm de <see cref="SelecaoDeElevacoes"/>)
    /// e devolvem o que fizeram como <see cref="ResultadoDeElevacoes"/>. Detalhes e conferência: <see cref="OperacoesDeDetalhes"/>.
    /// </summary>
    internal static class OperacoesDeElevacoes
    {
        // ===== Projeto inteiro =====

        /// <summary>Uma elevação por parede que ainda não tem (estruturais, e vedações com a opção), e as dos conjuntos sem elevação.</summary>
        public static ResultadoDeElevacoes CriarTodas(Document doc, View? vistaAtiva)
        {
            OperacoesDeDetalhes.SoltarDetalhesPeloNome(doc);
            if (GestaoDeElevacoes.Bloqueios(doc, RepositorioDeElevacoes.Carregar(doc)).CriarTodas is { } bloqueio)
                return ResultadoDeElevacoes.Aviso("Nenhuma elevação criada", new[] { bloqueio });

            var (criadas, puladas) = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · criar todas",
                dados => GestaoDeElevacoes.CriarTodas(doc, dados, vistaAtiva));

            var detalhes = new List<string>();
            if (criadas.Count > 0)
                detalhes.Add(Resumir(criadas));
            detalhes.AddRange(puladas);
            return ResultadoDeElevacoes.SucessoOuAviso(puladas.Count > 0,
                criadas.Count == 0 ? "Todas as paredes já têm elevação" : $"{criadas.Count} elevação(ões) criada(s)", detalhes);
        }

        public static ResultadoDeElevacoes Limpar(Document doc)
        {
            var limpeza = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · limpar", dados => GestaoDeElevacoes.Limpar(doc, dados));

            var detalhes = new List<string> { $"{limpeza.MarcadoresApagados} marcador(es) vazio(s) apagado(s)." };
            if (limpeza.VinculosSoltos > 0)
                detalhes.Add($"{limpeza.VinculosSoltos} conjunto(s) com a elevação excluída ficaram sem elevação.");
            if (limpeza.ParedesRetiradas > 0)
                detalhes.Add($"{limpeza.ParedesRetiradas} parede(s) excluída(s) saíram dos conjuntos.");
            if (limpeza.ConjuntosDesfeitos > 0)
                detalhes.Add($"{limpeza.ConjuntosDesfeitos} conjunto(s) desfeito(s): a referência foi excluída.");
            return ResultadoDeElevacoes.Sucesso("Limpeza feita", detalhes);
        }

        public static ResultadoDeElevacoes Renumerar(Document doc)
        {
            OperacoesDeDetalhes.SoltarDetalhesPeloNome(doc);
            if (GestaoDeElevacoes.Bloqueios(doc, RepositorioDeElevacoes.Carregar(doc)).Renumerar is { } bloqueio)
                return ResultadoDeElevacoes.Aviso("Nada foi renumerado", new[] { bloqueio });

            using var transacao = new Transaction(doc, "Elevações · renumerar");
            transacao.Start();
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var (porPrefixo, problema) = GestaoDeElevacoes.Renumerar(doc, dados);
            if (problema != null)
            {
                transacao.RollBack();
                return ResultadoDeElevacoes.Erro("Nada foi renumerado", new[] { problema });
            }

            RepositorioDeElevacoes.Gravar(doc, dados);
            transacao.Commit();

            var detalhes = porPrefixo.OrderBy(item => item.Key, StringComparer.Ordinal)
                .Select(item => $"{item.Key}1 a {item.Key}{item.Value}")
                .ToList();
            return ResultadoDeElevacoes.Sucesso($"{porPrefixo.Values.Sum()} elevação(ões) renumerada(s)", detalhes);
        }

        /// <summary>
        /// Renumerador legado (projetos em andamento): renomeia todas as elevações pelo prefixo do tipo da parede, sem
        /// conjuntos nem etapas e sem gravar nada do plugin no projeto — por isso não destrava o Organizar das folhas.
        /// </summary>
        public static ResultadoDeElevacoes RenumerarLegado(Document doc)
        {
            using var transacao = new Transaction(doc, "Elevações · renumerador legado");
            transacao.Start();
            var (porPrefixo, semParede, problema) = GestaoDeElevacoes.RenumerarLegado(doc, RepositorioDeElevacoes.Carregar(doc));
            if (problema != null)
            {
                transacao.RollBack();
                return ResultadoDeElevacoes.Erro("Nada foi renumerado", new[] { problema });
            }
            if (porPrefixo.Count == 0)
            {
                transacao.RollBack();
                return ResultadoDeElevacoes.Aviso("Nada foi renumerado",
                    new[] { semParede.Count == 0 ? "Nenhuma elevação no projeto." : $"Nenhuma parede achada à frente de: {Resumir(semParede)}." });
            }
            transacao.Commit();

            var detalhes = porPrefixo.OrderBy(item => item.Key, StringComparer.Ordinal)
                .Select(item => $"{item.Key}1 a {item.Key}{item.Value}")
                .Append("O renumerador legado não destrava o Organizar das folhas.")
                .ToList();
            if (semParede.Count > 0)
                detalhes.Add($"Ficaram como estavam (nenhuma parede paralela à frente): {Resumir(semParede)}.");
            return ResultadoDeElevacoes.SucessoOuAviso(semParede.Count > 0, $"{porPrefixo.Values.Sum()} elevação(ões) renumerada(s) (legado)", detalhes);
        }

        /// <summary>
        /// O passo Vincular: liga cada elevação sem vínculo à parede que ela mostra, se a parede ainda não tem elevação. As
        /// que sobram (sem parede sugerida ou duplicadas) ficam na lista para vincular outra parede ou apagar.
        /// </summary>
        public static ResultadoDeElevacoes Vincular(Document doc)
        {
            OperacoesDeDetalhes.SoltarDetalhesPeloNome(doc);
            if (GestaoDeElevacoes.Bloqueios(doc, RepositorioDeElevacoes.Carregar(doc)).Vincular is { } bloqueio)
                return ResultadoDeElevacoes.Aviso("Nada foi vinculado", new[] { bloqueio });

            var naoVinculadas = new List<string>();
            var (vinculadas, total) = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · vincular", dados =>
            {
                var semVinculo = ServicoDeElevacoes.ElevacoesSemVinculo(doc, dados);
                return (ServicoDeElevacoes.VincularPorInferencia(doc, dados, semVinculo, naoVinculadas), semVinculo.Count);
            });

            if (naoVinculadas.Count > 0)
                naoVinculadas.Add("Essas ficam na lista: use Vincular parede ou Apagar em cada uma.");
            return ResultadoDeElevacoes.SucessoOuAviso(naoVinculadas.Count > 0, $"{vinculadas} de {total} elevação(ões) vinculada(s)", naoVinculadas);
        }

        // ===== Crop =====

        /// <summary>Ajusta o crop das elevações dos conjuntos pedidos (nenhum = todos).</summary>
        public static ResultadoDeElevacoes AjustarCrops(Document doc, IReadOnlyCollection<string> conjuntos)
        {
            OperacoesDeDetalhes.SoltarDetalhesPeloNome(doc);
            var ajustes = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · ajustar crop", dados =>
                ConjuntosPedidos(dados, conjuntos)
                    .Where(conjunto => ServicoDeElevacoes.Vista(doc, conjunto) != null)
                    .Select(conjunto => ServicoDeElevacoes.AjustarCrop(doc, dados, conjunto))
                    .ToList(), gravar: false);

            var problemas = ajustes.Where(ajuste => ajuste.Problema != null).Select(ajuste => $"{ajuste.Elevacao}: {ajuste.Problema}").ToList();
            return ResultadoDeElevacoes.SucessoOuAviso(problemas.Count > 0, $"{ajustes.Count - problemas.Count} crop(s) ajustado(s)", problemas);
        }

        /// <summary>
        /// Ajusta o crop de todas as elevações do projeto (menos as de detalhe), sem depender de seleção; as sem vínculo
        /// são ligadas antes à parede que mostram.
        /// </summary>
        public static ResultadoDeElevacoes AjustarTodas(Document doc)
        {
            OperacoesDeDetalhes.SoltarDetalhesPeloNome(doc);
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var vistas = new FilteredElementCollector(doc).OfClass(typeof(ViewSection)).Cast<ViewSection>()
                .Where(vista => !vista.IsTemplate && vista.ViewType == ViewType.Elevation && !dados.EhDetalhe(vista.Id.Value, vista.Name))
                .ToList();
            if (vistas.Count == 0)
                return ResultadoDeElevacoes.Aviso("Nenhuma elevação no projeto");

            var (ajustadas, vinculadas, problemas) = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · ajustar crop",
                dados => ServicoDeElevacoes.AjustarElevacoes(doc, dados, vistas));

            var detalhes = ajustadas.ToList();
            if (vinculadas > 0)
                detalhes.Add($"{vinculadas} sem vínculo foram ligadas à parede que mostram.");
            detalhes.AddRange(problemas);
            return ResultadoDeElevacoes.SucessoOuAviso(problemas.Count > 0, $"{ajustadas.Count} crop(s) ajustado(s)", detalhes);
        }

        /// <summary>Liga/desliga o contorno do crop: com algum visível, desliga em todas; com nenhum, liga em todas.</summary>
        public static ResultadoDeElevacoes AlternarCrops(Document doc)
        {
            using var transacao = new Transaction(doc, "Elevações · ligar/desligar crop");
            transacao.Start();
            var (ligou, quantas) = ServicoDeElevacoes.AlternarCrops(doc);
            if (quantas == 0)
            {
                transacao.RollBack();
                return ResultadoDeElevacoes.Aviso("Nenhuma elevação com crop ativo");
            }
            transacao.Commit();
            return ResultadoDeElevacoes.Sucesso(ligou ? $"Crop visível em {quantas} elevação(ões)" : $"Crop oculto em {quantas} elevação(ões)");
        }

        // ===== Conjuntos =====

        /// <summary>
        /// A operação de "anexar paredes" (atalho do ribbon): se a principal já é referência de um conjunto, as outras
        /// entram nele (e a elevação dele se ajusta); senão, nasce um conjunto novo, sem criar elevação.
        /// </summary>
        public static OperacaoDeConjunto ParaAnexar(DadosDasElevacoes dados, long principal, List<long> outras) =>
            dados.ConjuntoDaParede(principal) is { } conjunto && conjunto.ParedeDeReferencia == principal
                ? OperacaoDeConjunto.Adicionar(conjunto.Id, outras.Where(id => !conjunto.Paredes.Contains(id)).ToList())
                : OperacaoDeConjunto.Novo(principal, outras, criarElevacao: false);

        /// <summary>
        /// O que anexar estas paredes faz com as elevações que elas já têm, para uma pergunta só (ribbon e Gerenciador):
        /// toda parede escolhida sai do conjunto onde estiver; elevação que fica sem paredes é apagada; elevação sem
        /// vínculo de parede anexada é apagada; a sem vínculo da principal de um conjunto novo vira a dele.
        /// </summary>
        public static PlanoDeAnexo PlanejarAnexo(Document doc, OperacaoDeConjunto operacao)
        {
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var conflitos = dados.Conflitos(operacao.Escolhidas, operacao.Conjunto);
            var apagadas = dados.ConjuntosQueEsvaziam(conflitos.Select(conflito => conflito.Parede), operacao.Conjunto)
                .Select(conjunto => ServicoDeElevacoes.Vista(doc, conjunto)?.Id.Value)
                .OfType<long>()
                .ToHashSet();
            var semVinculo = ElevacoesSemVinculoDe(doc, dados, operacao);

            var linhas = conflitos.Select(conflito =>
            {
                var vista = ServicoDeElevacoes.Vista(doc, conflito.Conjunto);
                var destino = vista == null ? "sai do conjunto dela (sem elevação)"
                    : apagadas.Contains(vista.Id.Value) ? $"a elevação {vista.Name} é apagada"
                    : $"sai da elevação {vista.Name}, que continua com as outras paredes";
                return $"{Rotulo(doc, conflito.Parede)}: {destino}";
            }).Concat(semVinculo.DasAnexadas.Select(vista =>
                $"{Rotulo(doc, semVinculo.Paredes[vista.Id.Value])}: a elevação {vista.Name} (sem vínculo) é apagada"))
                .ToList();
            var paredes = conflitos.Select(conflito => conflito.Parede)
                .Concat(semVinculo.DasAnexadas.Select(vista => semVinculo.Paredes[vista.Id.Value]))
                .Distinct()
                .Count();

            return new PlanoDeAnexo(conflitos.Select(conflito => conflito.Parede).ToList(), semVinculo, linhas, paredes,
                apagadas.Count + semVinculo.DasAnexadas.Count);
        }

        /// <summary>
        /// Vincular uma parede a uma elevação sem parede (<see cref="ServicoDeElevacoes.ElevacaoSemParede"/>). Se ela era de
        /// um conjunto que perdeu a referência, o conjunto é desfeito agora e as paredes que sobraram dele entram como
        /// conexões da nova. Depois: <see cref="PlanejarAnexo"/> e <see cref="Anexar"/>.
        /// </summary>
        public static OperacaoDeConjunto ParaVincularParede(Document doc, long parede, long elevacao)
        {
            var dados = RepositorioDeElevacoes.Carregar(doc);
            if (ServicoDeElevacoes.ElevacaoSemParede(doc, dados, elevacao) is not { } vista)
                throw new InvalidOperationException("A elevação não existe mais ou já mostra uma parede (a lista foi atualizada).");
            if (dados.DetalhePeloNome(vista.Name))
                throw new InvalidOperationException($"{vista.Name} é de detalhe pelo nome (regras de detalhe): renomeie antes de vincular uma parede.");
            if (dados.ConjuntoDaElevacao(elevacao) is not { } antigo)
                return OperacaoDeConjunto.ParaElevacao(parede, elevacao, new List<long>());

            var restantes = antigo.Paredes.Where(id => id != parede && doc.GetElement(new ElementId(id)) is Wall).ToList();
            RepositorioDeElevacoes.NaTransacao(doc, "Elevações · soltar elevação sem parede", atuais =>
            {
                if (atuais.Conjunto(antigo.Id) is { } conjunto)
                    atuais.Remover(conjunto);
                return 0;
            });
            return OperacaoDeConjunto.ParaElevacao(parede, elevacao, restantes);
        }

        /// <summary>Apaga estas elevações (a vista e o marcador que ficar vazio) e desfaz os conjuntos delas.</summary>
        public static ResultadoDeElevacoes ApagarElevacoes(Document doc, IReadOnlyCollection<long> elevacoes)
        {
            var apagadas = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · apagar elevações", dados =>
            {
                var nomes = new List<string>();
                foreach (var id in elevacoes.Distinct())
                {
                    dados.EsquecerElevacao(id);
                    if (doc.GetElement(new ElementId(id)) is ViewSection vista)
                    {
                        nomes.Add(vista.Name);
                        ServicoDeElevacoes.ApagarElevacao(doc, vista);
                    }
                }
                return nomes;
            });
            return apagadas.Count == 0
                ? ResultadoDeElevacoes.Aviso("Nenhuma elevação apagada", new[] { "Elas já não existem (a lista foi atualizada)." })
                : ResultadoDeElevacoes.Sucesso($"{apagadas.Count} elevação(ões) apagada(s)", new[] { Resumir(apagadas) });
        }

        /// <summary>Apaga todas as elevações de parede sem vínculo do projeto.</summary>
        public static ResultadoDeElevacoes ApagarElevacoesSemVinculo(Document doc)
        {
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var ids = ServicoDeElevacoes.ElevacoesSemVinculo(doc, dados).Select(vista => vista.Id.Value).ToList();
            // Uma nova ainda pode ser de detalhe: apagar todas só depois de conferir.
            var naoConferidas = ids.Count(dados.PrecisaConferir);
            if (naoConferidas > 0)
                return ResultadoDeElevacoes.Aviso("Nada foi apagado", new[] { EtapasDasElevacoes.BloqueioDeConferir(new(0, 0, 0, 0, naoConferidas))! });
            return ApagarElevacoes(doc, ids);
        }

        /// <summary>Anexa as paredes como <see cref="PlanejarAnexo"/> descreve (depois da confirmação, se havia pergunta).</summary>
        public static ResultadoDeElevacoes Anexar(Document doc, View? vistaAtiva, OperacaoDeConjunto operacao)
        {
            var plano = PlanejarAnexo(doc, operacao);
            return Executar(doc, vistaAtiva, operacao, plano.Desconectar, apagarElevacoesSemParedes: true, plano.SemVinculo);
        }

        /// <summary>
        /// Faz a operação, desconectando só as paredes marcadas; as outras em conflito ficam onde estão. Uma elevação que
        /// fica sem paredes (o conjunto dela é desfeito) é apagada com o marcador se <paramref name="apagarElevacoesSemParedes"/>;
        /// senão, fica no modelo sem vínculo.
        /// </summary>
        private static ResultadoDeElevacoes Executar(
            Document doc, View? vistaAtiva, OperacaoDeConjunto operacao, IReadOnlyCollection<long> desconectar, bool apagarElevacoesSemParedes,
            ElevacoesSemVinculoDasParedes? semVinculo = null)
        {
            var novo = operacao.Tipo == TipoDeOperacaoDeConjunto.Novo;
            using var transacao = new Transaction(doc, novo ? "Elevações · novo conjunto" : "Elevações · adicionar paredes");
            transacao.Start();
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var detalhes = new List<string>();
            string titulo;

            var alvo = novo ? null : Conjunto(dados, operacao.Conjunto);
            var conflitos = dados.Conflitos(operacao.Escolhidas, alvo?.Id);
            var presas = conflitos.Where(conflito => !desconectar.Contains(conflito.Parede)).ToList();

            if (operacao.Referencia is { } referencia && presas.FirstOrDefault(conflito => conflito.Parede == referencia) is { } referenciaPresa)
            {
                transacao.RollBack();
                return ResultadoDeElevacoes.Aviso("Conjunto não criado", new[] { $"A referência continua como {Onde(doc, referenciaPresa)}." });
            }

            var afetados = conflitos.Where(conflito => desconectar.Contains(conflito.Parede)).Select(conflito => conflito.Conjunto).ToHashSet();
            var semParedes = dados.ConjuntosQueEsvaziam(conflitos.Where(conflito => desconectar.Contains(conflito.Parede)).Select(conflito => conflito.Parede), alvo?.Id)
                .Select(conjunto => ServicoDeElevacoes.Vista(doc, conjunto))
                .OfType<ViewSection>()
                .ToList();
            var livres = operacao.Paredes.Where(id => presas.All(conflito => conflito.Parede != id)).ToList();
            if (alvo != null)
            {
                dados.AdicionarParedes(alvo, livres);
                if (ServicoDeElevacoes.Vista(doc, alvo) != null)
                    detalhes.Add(DescreverAjuste(ServicoDeElevacoes.AjustarCrop(doc, dados, alvo)));
                titulo = $"{livres.Count} parede(s) adicionada(s)";
            }
            else
            {
                var conjunto = dados.Criar(operacao.Referencia!.Value, livres);
                detalhes.Add($"{conjunto.Paredes.Count} parede(s): {string.Join(", ", conjunto.Paredes.Select(id => Rotulo(doc, id)))}");
                if (semVinculo?.DaPrincipal is { } daPrincipal)
                {
                    // A elevação que a principal já tinha (feita à mão ou antes do plugin) vira a do conjunto.
                    conjunto.Elevacao = daPrincipal.Id.Value;
                    detalhes.Add($"Elevação {daPrincipal.Name} vinculada ao conjunto.");
                    detalhes.Add(DescreverAjuste(ServicoDeElevacoes.AjustarCrop(doc, dados, conjunto)));
                }
                else if (operacao.CriarElevacao)
                    detalhes.Add(CriarElevacaoDoConjunto(doc, dados, conjunto, vistaAtiva) is { } vista
                        ? $"Elevação criada: {vista.Name}"
                        : "Elevação não criada: nenhuma planta do pavimento da referência.");
                titulo = "Conjunto criado";
            }

            // Quem perdeu paredes: o crop se ajusta ao que sobrou.
            foreach (var conjunto in afetados.Where(conjunto => dados.Conjuntos.Contains(conjunto) && ServicoDeElevacoes.Vista(doc, conjunto) != null))
                detalhes.Add(DescreverAjuste(ServicoDeElevacoes.AjustarCrop(doc, dados, conjunto)));

            foreach (var vista in semVinculo?.DasAnexadas ?? new List<ViewSection>())
            {
                var nome = vista.Name;
                ServicoDeElevacoes.ApagarElevacao(doc, vista);
                detalhes.Add($"Elevação {nome} (sem vínculo) apagada: a parede dela foi anexada.");
            }

            foreach (var vista in semParedes)
            {
                var nome = vista.Name;
                if (apagarElevacoesSemParedes)
                {
                    ServicoDeElevacoes.ApagarElevacao(doc, vista);
                    detalhes.Add($"Elevação {nome} apagada: ficou sem paredes.");
                }
                else
                {
                    detalhes.Add($"Elevação {nome} ficou sem paredes e sem vínculo.");
                }
            }

            RepositorioDeElevacoes.Gravar(doc, dados);
            transacao.Commit();

            detalhes.AddRange(presas.Select(conflito => $"Pulada — {Rotulo(doc, conflito.Parede)}: {Onde(doc, conflito)}"));
            return ResultadoDeElevacoes.SucessoOuAviso(presas.Count > 0, titulo, detalhes);
        }

        public static void RemoverParede(Document doc, string conjunto, long parede)
        {
            using var transacao = new Transaction(doc, "Elevações · tirar parede do conjunto");
            transacao.Start();
            var dados = RepositorioDeElevacoes.Carregar(doc);
            var alvo = Conjunto(dados, conjunto);
            if (!dados.RemoverParede(alvo, parede))
            {
                transacao.RollBack();
                return;
            }

            if (ServicoDeElevacoes.Vista(doc, alvo) != null)
                ServicoDeElevacoes.AjustarCrop(doc, dados, alvo);
            RepositorioDeElevacoes.Gravar(doc, dados);
            transacao.Commit();
        }

        /// <summary>Cria as elevações dos conjuntos pedidos (nenhum = todos) que ainda não têm.</summary>
        public static ResultadoDeElevacoes CriarElevacoesDosConjuntos(Document doc, View? vistaAtiva, IReadOnlyCollection<string> conjuntos)
        {
            // Mesma regra do Criar todas: sem limpar e vincular antes, uma parede com elevação sem vínculo ganharia outra.
            if (GestaoDeElevacoes.Bloqueios(doc, RepositorioDeElevacoes.Carregar(doc)).CriarTodas is { } bloqueio)
                return ResultadoDeElevacoes.Aviso("Nenhuma elevação criada", new[] { bloqueio });

            var criadas = new List<string>();
            var puladas = new List<string>();
            RepositorioDeElevacoes.NaTransacao(doc, "Elevações · criar elevações", dados =>
            {
                foreach (var conjunto in ConjuntosPedidos(dados, conjuntos))
                {
                    var situacao = ServicoDeElevacoes.Situacao(doc, conjunto);
                    if (situacao == SituacaoDoConjunto.Ok)
                        continue; // já tem elevação
                    if (situacao == SituacaoDoConjunto.ReferenciaExcluida)
                    {
                        puladas.Add($"Conjunto da parede {conjunto.ParedeDeReferencia}: a referência foi excluída");
                        continue;
                    }

                    // Paredes excluídas saem do conjunto antes de criar.
                    conjunto.Paredes.RemoveAll(id => doc.GetElement(new ElementId(id)) is not Wall);
                    if (CriarElevacaoDoConjunto(doc, dados, conjunto, vistaAtiva) is { } vista)
                        criadas.Add(vista.Name);
                    else
                        puladas.Add($"Parede {conjunto.ParedeDeReferencia}: nenhuma planta do pavimento dela para pôr o marcador");
                }

                return 0;
            });

            return ResultadoDeElevacoes.SucessoOuAviso(puladas.Count > 0, $"{criadas.Count} elevação(ões) criada(s)", criadas.Concat(puladas));
        }

        /// <summary>Liga ao conjunto a elevação do marcador (que deve ter uma só) e ajusta o crop.</summary>
        public static ResultadoDeElevacoes VincularElevacao(Document doc, string conjunto, ElevationMarker marcador)
        {
            var vistas = ServicoDeElevacoes.VistasDoMarcador(doc, marcador).ToList();
            if (vistas.Count != 1)
                return ResultadoDeElevacoes.Aviso("Marcador com mais de uma elevação", new[] { "Selecione um marcador com uma elevação só." });
            if (RepositorioDeElevacoes.Carregar(doc).DetalhePeloNome(vistas[0].Name))
                return ResultadoDeElevacoes.Aviso("Elevação de detalhe", new[] { $"{vistas[0].Name} é de detalhe pelo nome (regras de detalhe): renomeie antes de vincular." });

            var ajuste = RepositorioDeElevacoes.NaTransacao(doc, "Elevações · vincular elevação", dados =>
            {
                var alvo = Conjunto(dados, conjunto);
                dados.Vincular(alvo, vistas[0].Id.Value);
                return ServicoDeElevacoes.AjustarCrop(doc, dados, alvo);
            });

            return ResultadoDeElevacoes.Sucesso($"Elevação {vistas[0].Name} vinculada",
                new[] { ajuste.Problema ?? $"Crop ajustado ({ajuste.Elementos} elementos)." });
        }

        public static void DesfazerConjunto(Document doc, string conjunto) =>
            RepositorioDeElevacoes.NaTransacao(doc, "Elevações · desfazer conjunto", dados =>
            {
                dados.Remover(Conjunto(dados, conjunto));
                return 0;
            });

        // ===== Apoio =====

        /// <summary>Cria a elevação do conjunto na planta do pavimento da referência (transação aberta); null sem planta.</summary>
        private static ViewSection? CriarElevacaoDoConjunto(Document doc, DadosDasElevacoes dados, ConjuntoDeElevacao conjunto, View? vistaAtiva)
        {
            var tipo = CriadorDeElevacao.TipoDeElevacao(doc) ?? throw new InvalidOperationException("O projeto não tem um tipo de vista de elevação.");
            var referencia = (Wall)doc.GetElement(new ElementId(conjunto.ParedeDeReferencia));
            var planta = GestaoDeElevacoes.PlantaDoNivel(doc, referencia.LevelId, vistaAtiva);
            return planta == null ? null : ServicoDeElevacoes.CriarElevacao(doc, dados, conjunto, tipo, planta);
        }

        private static ConjuntoDeElevacao Conjunto(DadosDasElevacoes dados, string? id) =>
            (id is null ? null : dados.Conjunto(id))
            ?? throw new InvalidOperationException("O conjunto não existe mais (a lista foi atualizada).");

        /// <summary>Os conjuntos pedidos; nenhum pedido = todos.</summary>
        private static List<ConjuntoDeElevacao> ConjuntosPedidos(DadosDasElevacoes dados, IReadOnlyCollection<string> ids) =>
            ids.Count == 0 ? dados.Conjuntos.ToList() : dados.Conjuntos.Where(conjunto => ids.Contains(conjunto.Id)).ToList();

        private static string DescreverAjuste(AjusteFeito ajuste) =>
            ajuste.Problema == null ? $"Crop de {ajuste.Elevacao} ajustado." : $"{ajuste.Elevacao}: {ajuste.Problema}";

        /// <summary>
        /// Elevações sem vínculo (feitas à mão ou antes do plugin) que mostram as paredes de uma operação: a da principal
        /// (que pode virar a do conjunto) e as das paredes anexadas (que ficariam duplicadas).
        /// </summary>
        private static ElevacoesSemVinculoDasParedes ElevacoesSemVinculoDe(Document doc, DadosDasElevacoes dados, OperacaoDeConjunto operacao)
        {
            var escolhidas = operacao.Escolhidas.ToHashSet();
            var mostradas = ServicoDeElevacoes.ElevacoesSemVinculo(doc, dados)
                .Select(vista => (Vista: vista, Parede: ServicoDeElevacoes.ParedeInferida(doc, dados, vista)?.Id.Value))
                .Where(item => item.Parede is { } parede && escolhidas.Contains(parede))
                .ToList();

            // Só um conjunto novo adota uma elevação: a escolhida na lista ou a sem vínculo da principal.
            var escolhida = operacao.Elevacao is { } id ? ServicoDeElevacoes.ElevacaoSemParede(doc, dados, id) : null;
            var daPrincipal = escolhida ?? (operacao.Tipo == TipoDeOperacaoDeConjunto.Novo
                ? mostradas.FirstOrDefault(item => item.Parede == operacao.Referencia).Vista
                : null);
            var dasAnexadas = mostradas
                .Where(item => item.Vista.Id != daPrincipal?.Id)
                .Select(item => item.Vista)
                .ToList();
            return new ElevacoesSemVinculoDasParedes(daPrincipal, dasAnexadas, mostradas.ToDictionary(item => item.Vista.Id.Value, item => item.Parede!.Value));
        }

        /// <summary>Lista curta de nomes: os primeiros e "e mais N".</summary>
        public static string Resumir(IReadOnlyList<string> nomes, int maximo = 12) =>
            nomes.Count <= maximo ? string.Join(", ", nomes) : $"{string.Join(", ", nomes.Take(maximo))} e mais {nomes.Count - maximo}";

        /// <summary>Onde a parede está: "conexão da elevação PAR1 (referência P01 (3101))".</summary>
        public static string Onde(Document doc, ConflitoDeConexao conflito)
        {
            var elevacao = ServicoDeElevacoes.Vista(doc, conflito.Conjunto) is { } vista ? $"da elevação {vista.Name}" : "de um conjunto sem elevação";
            return conflito.EhReferencia
                ? $"referência {elevacao}"
                : $"conexão {elevacao} (referência {Rotulo(doc, conflito.Conjunto.ParedeDeReferencia)})";
        }

        /// <summary>A marca da parede com o ID, ou "Parede ID".</summary>
        public static string Rotulo(Document doc, long id)
        {
            var marca = (doc.GetElement(new ElementId(id)) as Wall)?.get_Parameter(BuiltInParameter.ALL_MODEL_MARK)?.AsString();
            return string.IsNullOrWhiteSpace(marca) ? $"Parede {id}" : $"{marca} ({id})";
        }
    }
}
