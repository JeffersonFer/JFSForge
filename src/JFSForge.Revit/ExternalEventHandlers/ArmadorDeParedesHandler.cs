using System.Collections.Concurrent;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Autodesk.Revit.UI.Selection;
using JFSForge.Core.PrimeiraFiada.Nos;
using JFSForge.Revit.Commands;
using JFSForge.Revit.Services.ArmadorDeParedes;
using JFSForge.Revit.Services.Agrupador;
using JFSForge.Revit.Application;
using JFSForge.UI.Windows;

namespace JFSForge.Revit.ExternalEventHandlers
{
    /// <summary>
    /// Ponte entre a janela "Armador de Paredes" (modeless) e a API do Revit. Cada mensagem da janela vira um pedido
    /// numa fila, executado em ordem na thread do Revit (a janela pode mandar várias antes de o evento rodar).
    /// O trabalho fica nos serviços de Services/ArmadorDeParedes; aqui só se lê a mensagem, chama e responde.
    /// <para>Janela → Revit: pronto · salvarEstado (só memória) · lerParedesDoModelo · selecionarParedes · conferirParedes ·
    /// descreverParedes · selecionarCintas · mostrar · colorir · processar · limpar · fechar.</para>
    /// <para>Revit → janela: inicio · paredes · paredesConferidas · paredesDescritas · cintas · selecaoCancelada · processado ·
    /// limpo · erro.</para>
    /// </summary>
    internal class ArmadorDeParedesHandler : IHandlerDeJanela
    {
        private static readonly JsonSerializerOptions OpcoesJson = new() { PropertyNameCaseInsensitive = true };

        /// <summary>Ações em que o Revit toma o foco (seleção, processamento): a janela volta para frente ao terminar.</summary>
        private static readonly HashSet<string> AcoesQueDevolvemOFoco = new() { "selecionarParedes", "selecionarCintas", "processar", "limpar" };

        private readonly ConcurrentQueue<JsonElement> _pedidos = new();
        private readonly CoresDosCasos _cores = new();

        /// <summary>Projeto em que a janela foi aberta: tudo o que ela faz vale para ele.</summary>
        private Document? _documento;
        private DadosDoArmador _dados = new();

        /// <summary>Último estado mandado pela janela (gravado no projeto ao processar e ao fechar).</summary>
        private volatile string? _estadoDaJanela;

        public ReactWindow? Janela { get; set; }

        /// <summary>
        /// Paredes escolhidas no botão "Aço Horizontal Seleção" (null = Geral): a janela abre só com os casos delas e
        /// processa só elas.
        /// </summary>
        public IReadOnlyList<ElementId>? Selecao { get; set; }

        /// <summary>Guarda a mensagem da janela; true se ela precisa do Revit (Raise do evento).</summary>
        public bool Preparar(string mensagemJson)
        {
            using var documento = JsonDocument.Parse(mensagemJson);
            var pedido = documento.RootElement.Clone();

            if (Tipo(pedido) == "salvarEstado")
            {
                _estadoDaJanela = pedido.GetProperty("estado").GetRawText();
                return false;
            }

            _pedidos.Enqueue(pedido);
            return true;
        }

        /// <summary>A janela fechou: tira as cores e grava o estado (o evento ainda precisa ser disparado).</summary>
        public void PrepararFechamento() => _pedidos.Enqueue(JsonDocument.Parse("{\"tipo\":\"fechar\"}").RootElement.Clone());

        public void Execute(UIApplication app)
        {
            while (_pedidos.TryDequeue(out var pedido))
                Atender(app, pedido);
        }

        public string GetName() => "Armador de Paredes";

        private void Atender(UIApplication app, JsonElement pedido)
        {
            var tipo = Tipo(pedido);
            var casoId = Texto(pedido, "casoId");

            if (tipo == "fechar")
            {
                Fechar();
                return;
            }

            var uidoc = app.ActiveUIDocument;
            if (uidoc == null)
            {
                EnviarErro("Abra um projeto para usar o Armador de Paredes.");
                return;
            }

            if (tipo == "pronto")
                _documento = uidoc.Document;

            if (_documento == null || !_documento.IsValidObject || !uidoc.Document.Equals(_documento))
            {
                EnviarErro($"Esta janela é do projeto \"{(_documento?.IsValidObject == true ? _documento.Title : "?")}\". Volte a ele para continuar.", casoId);
                return;
            }

            try
            {
                switch (tipo)
                {
                    case "pronto": EnviarInicio(); break;
                    case "selecionarParedes": SelecionarParedes(uidoc, pedido, casoId); break;
                    case "lerParedesDoModelo": LerParedesDoModelo(pedido); break;
                    case "conferirParedes": ConferirParedes(pedido); break;
                    case "descreverParedes": DescreverParedes(pedido); break;
                    case "selecionarCintas": SelecionarCintas(uidoc, pedido, casoId!); break;
                    case "mostrar": Mostrar(uidoc, Ids(pedido, "ids")); break;
                    case "colorir": Colorir(uidoc, pedido); break;
                    case "processar": Processar(uidoc, pedido); break;
                    case "limpar": Limpar(pedido, casoId); break;
                }
            }
            catch (Autodesk.Revit.Exceptions.OperationCanceledException)
            {
                Janela?.EnviarMensagemParaReact(new { tipo = "selecaoCancelada", casoId });
            }
            catch (Exception e)
            {
                EnviarErro(e.Message, casoId);
            }
            finally
            {
                if (AcoesQueDevolvemOFoco.Contains(tipo))
                    Janela?.Dispatcher.Invoke(() => Janela.TrazerParaFrente());
            }
        }

        // ===================== Início e fim =====================

        private void EnviarInicio()
        {
            var doc = _documento!;
            _dados = RepositorioDoArmador.Carregar(doc);
            _estadoDaJanela = _dados.EstadoDaJanela;

            var tiposDeAco = new FilteredElementCollector(doc)
                .OfClass(typeof(FamilySymbol))
                .OfCategory(BuiltInCategory.OST_StructuralFraming)
                .Cast<FamilySymbol>()
                .Select(tipo => tipo.Name)
                .Distinct()
                .OrderBy(nome => nome)
                .ToList();

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "inicio",
                nomeDoProjeto = doc.Title,
                tiposDeAco,
                // A cinta é chamada pela cota um módulo acima do bloco escolhido (bloco a 80 cm, módulo 20 = cinta de 100).
                moduloCm = JFSForge.Revit.Services.PrimeiraFiada.RepositorioDeConfiguracao.Carregar(doc).Configuracao.AlturaDaFiadaCm,
                estado = LerJson(_dados.EstadoDaJanela),
                selecao = Selecao?.Select(id => id.Value).ToList(),
            });
        }

        private void Fechar()
        {
            var doc = _documento;
            if (doc == null || !doc.IsValidObject || doc.IsReadOnly)
                return;

            try
            {
                _cores.Limpar(doc);
                if (_estadoDaJanela != null && _estadoDaJanela != _dados.EstadoDaJanela)
                    Gravar(doc);
            }
            catch (Exception)
            {
                // Janela fechada: não há para quem avisar; o pior caso é o estado não ser gravado.
            }
        }

        /// <summary>Grava o estado da janela no projeto.</summary>
        private void Gravar(Document doc)
        {
            _dados.EstadoDaJanela = _estadoDaJanela;
            RepositorioDoArmador.Salvar(doc, _dados);
        }

        // ===================== Paredes =====================

        private void SelecionarParedes(UIDocument uidoc, JsonElement pedido, string? casoId)
        {
            var doc = uidoc.Document;
            var comentario = (Texto(pedido, "comentario") ?? "Estrutural").Trim();
            var filtro = new ElementSelectionFilter(elemento => elemento is Wall parede && DescritorDeParedes.TemComentario(parede, comentario));

            // Começa com o que já estava escolhido (ou com a seleção atual do Revit): o usuário só acrescenta ou tira.
            var preSelecionadas = Ids(pedido, "preSelecionadas");
            var inicio = preSelecionadas.Count > 0 ? preSelecionadas : uidoc.Selection.GetElementIds().ToList();
            var referencias = inicio
                .Select(doc.GetElement)
                .Where(elemento => elemento != null && filtro.AllowElement(elemento))
                .Select(elemento => new Reference(elemento))
                .ToList();

            var pedidoAoUsuario = casoId == null
                ? $"Selecione as paredes (comentário de tipo \"{comentario}\") e clique em Concluir"
                : $"Selecione as paredes deste caso (comentário de tipo \"{comentario}\") e clique em Concluir";

            // Com isolamento: a vista 3D do Armador só com as paredes do comentário (sem blocos: fica leve).
            var doModelo = DescritorDeParedes.ParedesDoModelo(doc, comentario);
            var isolar = Booleano(pedido, "isolar") ? doModelo.Select(parede => parede.Id).ToList() : new List<ElementId>();
            var paredes = VistaDeSelecao.Selecionar(uidoc, isolar, () => uidoc.Selection.PickObjects(ObjectType.Element, filtro, pedidoAoUsuario, referencias))
                .Select(referencia => doc.GetElement(referencia))
                .OfType<Wall>()
                .ToList();

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "paredes",
                casoId,
                paredes = DescritorDeParedes.Descrever(doc, paredes, comentario, LerBaseDoPerimetro(pedido)),
                doModelo = doModelo.Select(parede => parede.Id.Value).ToList(),
            });
        }

        /// <summary>Todas as paredes do modelo com o comentário de tipo, sem seleção (a janela começa com elas).</summary>
        private void LerParedesDoModelo(JsonElement pedido)
        {
            var doc = _documento!;
            var comentario = (Texto(pedido, "comentario") ?? "Estrutural").Trim();
            var paredes = DescritorDeParedes.ParedesDoModelo(doc, comentario);

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "paredes",
                casoId = (string?)null,
                paredes = DescritorDeParedes.Descrever(doc, paredes, comentario, LerBaseDoPerimetro(pedido)),
                doModelo = paredes.Select(parede => parede.Id.Value).ToList(),
            });
        }

        /// <summary>
        /// Relê as paredes guardadas (o modelo pode ter mudado com a janela fechada): as que existem, com altura e
        /// posição de agora; as que sumiram; e as paredes novas do comentário que a janela ainda não conhecia.
        /// </summary>
        private void ConferirParedes(JsonElement pedido)
        {
            var doc = _documento!;
            var comentario = (Texto(pedido, "comentario") ?? "Estrutural").Trim();
            var ids = Ids(pedido, "ids");
            var conhecidas = new HashSet<long>(Ids(pedido, "conhecidas").Select(id => id.Value));

            var atuais = ids.Select(doc.GetElement).OfType<Wall>().ToList();
            var removidas = ids.Where(id => doc.GetElement(id) is not Wall).Select(id => id.Value).ToList();
            var doModelo = DescritorDeParedes.ParedesDoModelo(doc, comentario);
            var novas = doModelo.Where(parede => !conhecidas.Contains(parede.Id.Value)).ToList();

            var descritas = DescritorDeParedes.Descrever(doc, atuais.Concat(novas).ToList(), comentario, LerBaseDoPerimetro(pedido));
            var idsAtuais = new HashSet<long>(atuais.Select(parede => parede.Id.Value));

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "paredesConferidas",
                atuais = descritas.Where(parede => idsAtuais.Contains(parede.Id)).ToList(),
                removidas,
                novas = descritas.Where(parede => !idsAtuais.Contains(parede.Id)).ToList(),
                doModelo = doModelo.Select(parede => parede.Id.Value).ToList(),
            });
        }

        /// <summary>Descreve paredes já conhecidas por id (o modo Seleção começa com elas).</summary>
        private void DescreverParedes(JsonElement pedido)
        {
            var doc = _documento!;
            var comentario = (Texto(pedido, "comentario") ?? "Estrutural").Trim();
            var paredes = Ids(pedido, "ids").Select(doc.GetElement).OfType<Wall>().ToList();

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "paredesDescritas",
                paredes = DescritorDeParedes.Descrever(doc, paredes, comentario, LerBaseDoPerimetro(pedido)),
            });
        }

        // ===================== Cintas =====================

        private void SelecionarCintas(UIDocument uidoc, JsonElement pedido, string casoId)
        {
            var doc = uidoc.Document;
            var paredes = Ids(pedido, "paredes").Select(doc.GetElement).OfType<Wall>().ToList();
            var idsPreSelecionados = Ids(pedido, "preSelecionados").Where(id => doc.GetElement(id) != null).ToList();
            var preSelecionados = idsPreSelecionados.Select(id => new Reference(doc.GetElement(id))).ToList();

            var isolar = BlocosParaIsolar(doc, paredes, Texto(pedido, "isolamento"));
            if (isolar.Count > 0)
                isolar.AddRange(idsPreSelecionados); // os já escolhidos continuam à vista

            var blocos = VistaDeSelecao.Selecionar(uidoc, isolar, () => uidoc.Selection.PickObjects(ObjectType.Element, new BlocoSelectionFilter(),
                    "Selecione um bloco de cada cinta de amarração (um por altura basta) e clique em Concluir", preSelecionados))
                .Select(referencia => doc.GetElement(referencia))
                .ToList();

            // Cotas medidas da base da parede de cada bloco; blocos na mesma altura (±0,5 cm) viram uma cinta só.
            var cotas = new List<(double cm, List<long> blocos)>();
            var foraDoCaso = 0;
            foreach (var bloco in blocos)
            {
                var cota = CotaNoCaso(bloco, paredes);
                if (cota == null)
                {
                    foraDoCaso++;
                    continue;
                }

                var indice = cotas.FindIndex(existente => Math.Abs(existente.cm - cota.Value) <= 0.5);
                if (indice >= 0)
                    cotas[indice].blocos.Add(bloco.Id.Value);
                else
                    cotas.Add((cota.Value, new List<long> { bloco.Id.Value }));
            }

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "cintas",
                casoId,
                cotas = cotas.OrderByDescending(cota => cota.cm).Select(cota => new { cm = cota.cm, blocos = cota.blocos }).ToList(),
                foraDoCaso,
            });
        }

        /// <summary>
        /// Blocos a deixar à vista na vista 3D ao escolher as cintas. Só os blocos (sem a parede, que os cobriria e
        /// atrapalharia o clique), achados pela detecção do plugin. Vazio = não isolar.
        /// </summary>
        private static List<ElementId> BlocosParaIsolar(Document doc, List<Wall> paredes, string? isolamento) => isolamento switch
        {
            "umaParede" => VistaDeSelecao.ParedeRepresentativa(paredes) is { } parede
                ? BlocosDaParede.Das(doc, new[] { parede })
                : new List<ElementId>(),
            "todasAsParedes" => BlocosDaParede.Das(doc, paredes),
            _ => new List<ElementId>(),
        };

        /// <summary>Cota do bloco (cm) medida da base da parede do caso que o contém; null se nenhuma parede do caso o contém.</summary>
        private static double? CotaNoCaso(Element bloco, List<Wall> paredes)
        {
            if (bloco.Location is not LocationPoint ponto)
                return null;

            var folga = UnitUtils.ConvertToInternalUnits(5, UnitTypeId.Centimeters);
            var p = ponto.Point;
            var parede = paredes.FirstOrDefault(parede =>
            {
                var caixa = parede.get_BoundingBox(null);
                return caixa != null
                    && p.X >= caixa.Min.X - folga && p.X <= caixa.Max.X + folga
                    && p.Y >= caixa.Min.Y - folga && p.Y <= caixa.Max.Y + folga
                    && p.Z >= caixa.Min.Z - folga && p.Z <= caixa.Max.Z + folga;
            });

            return parede == null
                ? null
                : UnitUtils.ConvertFromInternalUnits(p.Z - ArmadorDeParedesMotor.BaseDaParede(parede), UnitTypeId.Centimeters);
        }

        // ===================== Mostrar e colorir =====================

        private static void Mostrar(UIDocument uidoc, List<ElementId> ids)
        {
            var existentes = ids.Where(id => uidoc.Document.GetElement(id) != null).ToList();
            if (existentes.Count == 0)
                return;

            uidoc.Selection.SetElementIds(existentes);
            uidoc.ShowElements(existentes);
        }

        private void Colorir(UIDocument uidoc, JsonElement pedido)
        {
            var casos = pedido.GetProperty("casos").EnumerateArray()
                .Select(caso => (Texto(caso, "cor") ?? "#808080", (IReadOnlyList<ElementId>)Ids(caso, "paredes")))
                .ToList();

            _cores.Aplicar(uidoc.Document, uidoc.ActiveView, casos);
        }

        // ===================== Processar =====================

        /// <summary>
        /// Processa os casos num só desfazer. Cada parede é limpa antes de armar (aço horizontal apagado, SP_CANALETA = 0):
        /// processar e reprocessar são a mesma coisa, e a parede fica com um aço só. Parede com aço em grupo é pulada.
        /// </summary>
        private void Processar(UIDocument uidoc, JsonElement pedido)
        {
            var doc = _documento!;
            var regras = pedido.GetProperty("regras").Deserialize<RegrasDoArmador>(OpcoesJson) ?? new RegrasDoArmador();
            var casos = pedido.GetProperty("casos").EnumerateArray().Select(LerCaso).ToList();

            // Uma parede por grupo (como 1ª e 2ª fiada), no Geral e na Seleção: as outras recebem o aço pela replicação
            // no OK do editor de grupos. Cancelado (ou grupo divergente) → nada é armado.
            var todas = casos.SelectMany(caso => caso.Paredes).Distinct().Select(doc.GetElement).OfType<Wall>().ToList();
            // Lote (docs/fluxo-por-lote.md): só representantes do lote → sem editor; o lote replica depois de armar.
            var lote = SessaoDoLote.Ativa;
            var doLote = lote != null && todas.Count > 0 && todas.All(parede => lote.EhRepresentante(parede.Id));
            var ficam = doLote ? todas : PortaoDoAgrupador.ResolverParaFiadas(uidoc, todas, "Armador de Paredes");
            if (ficam == null)
            {
                Janela?.EnviarMensagemParaReact(new { tipo = "processado", resultados = Array.Empty<object>() });
                return;
            }
            var idsQueFicam = ficam.Select(parede => parede.Id).ToHashSet();
            casos = casos.Select(caso => caso with { Paredes = caso.Paredes.Where(idsQueFicam.Contains).ToList() }).ToList();

            var simbolo = ArmadorDeParedesMotor.ObterTipoDoAco(doc, regras.NomeDoTipoDoAco);
            var simboloDoLintel = ArmadorDeParedesMotor.ObterTipoDoAco(doc, regras.NomeDoTipoDoAcoLintel);
            if (simbolo == null)
            {
                EnviarErro($"O tipo de aço horizontal \"{regras.NomeDoTipoDoAco}\" não existe no projeto (Configurações › Identificação).");
                return;
            }

            var motor = new ArmadorDeParedesMotor(doc, regras);
            var faixasParciais = FaixasParciais(doc, pedido, regras, casos);
            var resultados = new List<ResultadoDoCaso>();

            using (var grupo = new TransactionGroup(doc, casos.Count == 1 ? $"Armador de Paredes · {casos[0].Nome}" : "Armador de Paredes"))
            {
                grupo.Start();
                foreach (var caso in casos)
                    resultados.Add(ProcessarCaso(doc, motor, simbolo, simboloDoLintel, caso, faixasParciais));

                Gravar(doc);
                grupo.Assimilate();
            }
            if (doLote)
                lote!.DepoisDeArmar(todas.Where(parede => idsQueFicam.Contains(parede.Id)));

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "processado",
                resultados = resultados.Select(resultado => new
                {
                    casoId = resultado.Id,
                    impedido = resultado.Impedido,
                    cintas = resultado.Cintas,
                    vergas = resultado.Vergas,
                    contravergas = resultado.Contravergas,
                    linteis = resultado.Linteis,
                    blocosMarcados = resultado.BlocosMarcados,
                    blocosEmGrupo = resultado.BlocosEmGrupo,
                    aberturasNaCotaDaCinta = resultado.AberturasNaCotaDaCinta,
                    acosApagados = resultado.AcosApagados,
                    emendas = resultado.Emendas,
                    processado = !resultado.Impedido && resultado.Cintas + resultado.Vergas + resultado.Contravergas + resultado.Linteis > 0,
                    erros = resultado.Erros,
                }).ToList(),
            });
        }

        private ResultadoDoCaso ProcessarCaso(Document doc, ArmadorDeParedesMotor motor, FamilySymbol simbolo, FamilySymbol? simboloDoLintel, CasoDoArmador caso,
            IReadOnlyDictionary<ElementId, IReadOnlyList<FaixaExterna>>? faixasParciais)
        {
            try
            {
                var paredes = caso.Paredes.Select(doc.GetElement).OfType<Wall>().ToList();
                var limpeza = LimpadorDeParedes.Limpar(doc, paredes);
                var livres = paredes.Where(parede => !limpeza.Impedidas.Contains(parede.Id)).Select(parede => parede.Id).ToList();

                var resultado = livres.Count > 0
                    ? motor.Armar(caso with { Paredes = livres }, simbolo, simboloDoLintel, faixasParciais)
                    : new ResultadoDoCaso(caso.Id) { Impedido = true };
                resultado.AcosApagados = limpeza.AcosApagados;
                resultado.Erros.InsertRange(0, limpeza.Erros);
                return resultado;
            }
            catch (Exception e)
            {
                var falha = new ResultadoDoCaso(caso.Id);
                falha.Erros.Add(e.Message);
                return falha;
            }
        }

        /// <summary>
        /// Faixas externas das paredes dos casos que estão só em parte no perímetro; null se nenhuma cinta fica só no trecho
        /// externo. O perímetro sai como na leitura das paredes (comentário e base do pedido).
        /// </summary>
        private static Dictionary<ElementId, IReadOnlyList<FaixaExterna>>? FaixasParciais(
            Document doc, JsonElement pedido, RegrasDoArmador regras, IEnumerable<CasoDoArmador> casos)
        {
            var casosComRecorte = casos.Where(caso => caso.CintasSoNoTrechoExternoCm.Count > 0).ToList();
            if (casosComRecorte.Count == 0)
                return null;

            var comentario = (Texto(pedido, "comentario") ?? "Estrutural").Trim();
            var paredes = casosComRecorte.SelectMany(caso => caso.Paredes).Distinct().Select(doc.GetElement).OfType<Wall>().ToList();
            return ClassificadorDePerimetro.FaixasParciais(doc, paredes, parede => DescritorDeParedes.TemComentario(parede, comentario), LerBaseDoPerimetro(pedido));
        }

        // ===================== Limpar =====================

        /// <summary>Limpa a armação horizontal das paredes pedidas (aço apagado, SP_CANALETA = 0), num só desfazer.</summary>
        private void Limpar(JsonElement pedido, string? casoId)
        {
            var doc = _documento!;
            var paredes = Ids(pedido, "paredes").Select(doc.GetElement).OfType<Wall>().ToList();
            var limpeza = LimpadorDeParedes.Limpar(doc, paredes);

            Janela?.EnviarMensagemParaReact(new
            {
                tipo = "limpo",
                casoId,
                paredes = paredes.Where(parede => !limpeza.Impedidas.Contains(parede.Id)).Select(parede => parede.Id.Value).ToList(),
                acosApagados = limpeza.AcosApagados,
                blocosDesmarcados = limpeza.BlocosDesmarcados,
                blocosEmGrupo = limpeza.BlocosEmGrupo,
                erros = limpeza.Erros,
            });
        }

        private static CasoDoArmador LerCaso(JsonElement caso)
        {
            var vergas = caso.GetProperty("vergas");
            return new CasoDoArmador(
                Id: caso.GetProperty("id").GetString() ?? "",
                Nome: caso.GetProperty("nome").GetString() ?? "",
                Paredes: Ids(caso, "paredes"),
                CintasCm: caso.GetProperty("cintasCm").EnumerateArray().Select(cota => cota.GetDouble()).ToList(),
                CintasSoNoTrechoExternoCm: caso.TryGetProperty("cintasSoNoTrechoExternoCm", out var soExterno) && soExterno.ValueKind == JsonValueKind.Array
                    ? soExterno.EnumerateArray().Select(cota => cota.GetDouble()).ToList()
                    : new List<double>(),
                ReferenciaCm: caso.GetProperty("referenciaCm").GetDouble(),
                VergasEmPortas: vergas.GetProperty("portas").GetBoolean(),
                VergasEmJanelas: vergas.GetProperty("janelas").GetBoolean(),
                Contravergas: vergas.GetProperty("contravergas").GetBoolean(),
                MarcarCanaleta: caso.GetProperty("marcarCanaleta").GetBoolean());
        }

        // ===================== Utilitários =====================

        private static BaseDoPerimetro LerBaseDoPerimetro(JsonElement pedido) => ClassificadorDePerimetro.Ler(Texto(pedido, "perimetro"));

        private static string Tipo(JsonElement pedido) => Texto(pedido, "tipo") ?? string.Empty;

        private static bool Booleano(JsonElement raiz, string nome) =>
            raiz.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.True;

        private static string? Texto(JsonElement raiz, string nome) =>
            raiz.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

        private static List<ElementId> Ids(JsonElement raiz, string nome) =>
            raiz.TryGetProperty(nome, out var lista) && lista.ValueKind == JsonValueKind.Array
                ? lista.EnumerateArray().Select(id => new ElementId(id.GetInt64())).ToList()
                : new List<ElementId>();

        private static JsonElement? LerJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;

            try
            {
                using var documento = JsonDocument.Parse(json);
                return documento.RootElement.Clone();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private void EnviarErro(string mensagem, string? casoId = null) =>
            Janela?.EnviarMensagemParaReact(new { tipo = "erro", mensagem, casoId });
    }
}
