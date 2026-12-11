using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using JFSForge.Core.Seguranca;

namespace JFSForge.Revit.Application.Seguranca
{
    /// <summary>
    /// Camadas 1-4 (lado Revit): lê as cópias redundantes do estado, consolida (<see cref="ConsolidadorDeControle"/>),
    /// detecta cópia apagada (Camada 1) e relógio atrasado (Camada 4) e regrava. Cada uma só BLOQUEIA se a sua
    /// trava estiver ligada na <see cref="PoliticaDeSeguranca"/>; o estado é mantido se qualquer das duas estiver.
    /// A proteção do conteúdo (Camada 2) e a amarração à máquina (Camada 3) também seguem a política.
    ///
    /// Política de erro: FECHA só em adulteração detectada; ABRE em erro inesperado (não trava cliente legítimo por
    /// bug) — o teto duro é a data fixa e a licença assinada.
    /// </summary>
    internal sealed class GuardiaoDeControle
    {
        // Nomes ESTÁVEIS dos armazéns: são gravados no manifesto (RegistroControle.Participantes). Não renomeie.
        public const string NomeArquivo = "arquivo";
        public const string NomeRegistro = "registro";
        public const string NomeDiscreto = "discreto";

        public static readonly string CaminhoPrincipal = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "JFSForge", "estado.dat");

        // 3ª cópia discreta: pasta/arquivo de nome neutro, fora do caminho óbvio do plugin, oculta.
        public static readonly string CaminhoDiscreto = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "WinCfg", "dcfg.bin");

        public const string SubChaveRegistro = @"SOFTWARE\JFSForge";
        public const string ValorRegistro = "Estado";

        private readonly PoliticaDeSeguranca _politica;
        private readonly ParametrosDeRelogio _parametros;
        private readonly IReadOnlyList<IArmazenamentoControle> _armazens;

        public GuardiaoDeControle(PoliticaDeSeguranca politica, ParametrosDeRelogio parametros)
        {
            _politica = politica ?? throw new ArgumentNullException(nameof(politica));
            _parametros = parametros ?? throw new ArgumentNullException(nameof(parametros));

            // Camada 2 (DPAPI + HMAC) amarrada à Camada 3 (impressão da máquina) — cada uma pelo seu interruptor.
            IProtetorDeRegistro protetor = politica.Protecao
                ? new ProtetorDeRegistro(politica.Impressao ? ColetorDeImpressao.Obter() : string.Empty)
                : new ProtetorTransparente();

            _armazens = new IArmazenamentoControle[]
            {
                new ArmazenamentoArquivo(NomeArquivo, CaminhoPrincipal, ocultar: false, protetor),
                new ArmazenamentoRegistro(NomeRegistro, SubChaveRegistro, ValorRegistro, protetor),
                new ArmazenamentoArquivo(NomeDiscreto, CaminhoDiscreto, ocultar: true, protetor),
            };
        }

        public ResultadoDaTrava Verificar()
        {
            try
            {
                var leituras = _armazens.Select(a => new LeituraDeArmazem(a.Nome, a.Ler())).ToList();
                var resultado = ConsolidadorDeControle.Consolidar(leituras);
                var agora = DateTime.UtcNow;

                // Camada 4: piso de tempo do sistema (datas de arquivo), independente do estado guardado.
                var pisoSistema = _politica.Relogio ? ColetorDeArtefatos.PisoDoSistemaUtc(agora, _parametros) : null;

                if (resultado.Estado == EstadoRedundancia.InstalacaoNova)
                {
                    // Mesmo sem estado guardado, o sistema delata relógio atrasado antes de semear.
                    if (_politica.Relogio && DetectorDeRelogio.RelogioAtrasado(agora, null, pisoSistema, _parametros))
                        return ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.RelogioAtrasado,
                            $"instalação nova; agora {agora:o}; piso do sistema {pisoSistema:o}");

                    GravarTodos(new RegistroControle(agora, agora));
                    return ResultadoDaTrava.Ok;
                }

                if (resultado.Estado == EstadoRedundancia.Fraude && _politica.Redundancia)
                    return ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.CopiaApagada,
                        "faltando: " + string.Join(", ", resultado.Faltando ?? Array.Empty<string>()));

                // Ok (ou fraude com a redundância desligada: segue e regrava, restaurando a cópia).
                var consolidado = resultado.Consolidado!;
                if (_politica.Relogio &&
                    DetectorDeRelogio.RelogioAtrasado(agora, consolidado.UltimaDataVistaUtc, pisoSistema, _parametros))
                    return ResultadoDaTrava.Bloqueia(MotivoDeBloqueio.RelogioAtrasado,
                        $"agora {agora:o}; última vista {consolidado.UltimaDataVistaUtc:o}; piso do sistema {pisoSistema:o}");

                // A última vista avança só com fontes confiáveis (nunca com o piso do sistema, não autenticado).
                var vista = agora > consolidado.UltimaDataVistaUtc ? agora : consolidado.UltimaDataVistaUtc;
                GravarTodos(new RegistroControle(consolidado.InstaladoEmUtc, vista));
                return ResultadoDaTrava.Ok;
            }
            catch
            {
                return ResultadoDaTrava.Ok; // abre em erro inesperado
            }
        }

        /// <summary>
        /// Grava em todos os armazéns com o manifesto de quem GRAVOU DE FATO. 1º passo: todos com o manifesto cheio;
        /// se algum falhou (ex.: HKLM sem permissão), 2º passo: regrava os que deram certo só com eles no manifesto.
        /// Assim um armazém que nunca pôde ser gravado jamais é cobrado como "cópia apagada".
        /// </summary>
        private void GravarTodos(RegistroControle registro)
        {
            var nomes = _armazens.Select(a => a.Nome).ToList();
            var completo = registro.ComParticipantes(nomes);

            var gravaram = new List<IArmazenamentoControle>();
            foreach (var armazem in _armazens)
                if (Tentar(armazem, completo))
                    gravaram.Add(armazem);

            if (gravaram.Count == 0 || gravaram.Count == _armazens.Count)
                return;

            var corrigido = registro.ComParticipantes(gravaram.Select(a => a.Nome));
            foreach (var armazem in gravaram)
                Tentar(armazem, corrigido);
        }

        private static bool Tentar(IArmazenamentoControle armazem, RegistroControle registro)
        {
            try { return armazem.Gravar(registro); }
            catch { return false; }
        }
    }
}
