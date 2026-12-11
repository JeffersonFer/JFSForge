namespace JFSForge.Core.Agrupador
{
    /// <summary>
    /// Tudo o que o projeto guarda sobre o agrupador avançado (docs/agrupador.md). Os estados das paredes (mestra, membro,
    /// divergente…) <b>não</b> são gravados: são recalculados das assinaturas a cada uso (G6). Ids são UniqueId do Revit.
    /// </summary>
    public sealed class DadosDoAgrupador
    {
        public int Versao { get; set; } = 1;

        /// <summary>G1: desligado por padrão. Desligado = todas as ferramentas tratam cada parede como única.</summary>
        public bool Ligado { get; set; }

        public List<FamiliaGravada> Familias { get; set; } = new();

        /// <summary>G8: de onde veio cada elemento replicado (para atualizar em vez de apagar e recriar).</summary>
        public List<VinculoReplicado> Vinculos { get; set; } = new();

        /// <summary>G11.6: modo de edição aberto; sobrevive a uma queda do Revit para a limpeza na reabertura.</summary>
        public EdicaoEmAndamento? EdicaoEmAndamento { get; set; }

        public FamiliaGravada? FamiliaDaFonte(string chaveDaFonte) =>
            Familias.FirstOrDefault(f => f.ChaveDaFonte == chaveDaFonte);
    }

    /// <summary>G3: de onde vem a família. Só o grupo nativo por enquanto; as outras são o plano B.</summary>
    public enum FonteDaFamilia { GrupoNativo, Assinatura, Manual }

    /// <summary>Uma família de paredes iguais. Só a mestra escolhida é gravada; os membros vêm da fonte.</summary>
    public sealed class FamiliaGravada
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public FonteDaFamilia Fonte { get; set; } = FonteDaFamilia.GrupoNativo;

        /// <summary>Identifica a família na fonte (no grupo nativo: UniqueId do tipo de grupo).</summary>
        public string ChaveDaFonte { get; set; } = "";

        /// <summary>Parede mestra (G7); null até a primeira parede ser trabalhada.</summary>
        public string? MestraId { get; set; }
    }

    /// <summary>Elemento de um membro gerado a partir de um elemento da mestra.</summary>
    public sealed class VinculoReplicado
    {
        public string ElementoId { get; set; } = "";
        public string OrigemId { get; set; } = "";
        public string FamiliaId { get; set; } = "";
        public string ParedeId { get; set; } = "";
    }

    /// <summary>Estados temporários do modo de edição que precisam ser desfeitos (G11.5/G11.6).</summary>
    public sealed class EdicaoEmAndamento
    {
        public string FamiliaId { get; set; } = "";

        /// <summary>Só os elementos que o agrupador pinou — os pins do usuário nunca são tocados.</summary>
        public List<string> PinadosPeloAgrupador { get; set; } = new();

        public DateTime Inicio { get; set; } = DateTime.UtcNow;
    }
}
