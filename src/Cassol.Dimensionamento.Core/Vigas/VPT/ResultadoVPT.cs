namespace Cassol.Dimensionamento.Core.Vigas.VPT;

/// <summary>
/// Resultado do motor VP-T. As grandezas usadas pelo otimizador ficam em propriedades; com
/// <c>completo: true</c> o dicionário <see cref="Celulas"/> traz todas as células replicadas (como o dict
/// do Python), para paridade com tests/golden/vpt_motor_completo.json.
/// </summary>
public sealed class ResultadoVPT
{
    public double Msd { get; init; }          // C248 = N123 (tf·m)
    public double MRU { get; init; }          // C307
    public double Vsd { get; init; }          // C315 = Q125
    public double VRd2 { get; init; }         // C319
    public double TxPassiva { get; init; }    // C344
    public double TxProt { get; init; }       // C346
    public double? Custo { get; init; }       // C352 (null = #N/D)
    public double C228 { get; init; }         // σinf ELS-D (faixa RT2)
    public double H223 { get; init; }         // −fctf·10
    public double H { get; init; }            // C45
    public double Hv { get; init; }           // C44
    public double MruMsd => MRU / Msd;

    /// <summary>Verificações da planilha por chave (ato_sup, montagem_inf, elsd_inf, dominio…).</summary>
    public required IReadOnlyDictionary<string, bool> Checks { get; init; }

    /// <summary>Textos das células de verificação (J169, E208, B300, B310, B321…).</summary>
    public required IReadOnlyDictionary<string, string> Textos { get; init; }

    /// <summary>Todas as células numéricas replicadas (só com completo = true).</summary>
    public IReadOnlyDictionary<string, double>? Celulas { get; init; }
}
