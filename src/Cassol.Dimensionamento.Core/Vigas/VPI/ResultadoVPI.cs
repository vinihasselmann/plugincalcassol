namespace Cassol.Dimensionamento.Core.Vigas.VPI;

/// <summary>
/// Resultado do motor VP-I. As grandezas usadas pelo otimizador ficam em propriedades; com
/// <c>completo: true</c> o dicionário <see cref="Celulas"/> traz todas as células replicadas (como o dict
/// do Python), para paridade com tests/golden/vpi_motor_completo.json.
/// </summary>
public sealed class ResultadoVPI
{
    public double Msd { get; init; }          // C241 = N114 (tf·m)
    public double MRU { get; init; }          // C301
    public double Vsd { get; init; }          // C309 = Q116
    public double VRd2 { get; init; }         // C313
    public double TxPassiva { get; init; }    // C339
    public double TxProt { get; init; }       // C341
    public double C221 { get; init; }         // σinf ELS-D (faixa RI2)
    public double H { get; init; }            // C50
    public double Hv { get; init; }           // C49
    public double Ac { get; init; }           // C88 (cm²)
    /// <summary>H52 — largura colaborante máxima da capa (informativo; referência do b.capa na janela).</summary>
    public double BCapaMax { get; init; }
    public double MruMsd => MRU / Msd;

    /// <summary>Verificações da planilha por chave (ato_sup, montagem_inf, elsd_inf, dominio…).</summary>
    public required IReadOnlyDictionary<string, bool> Checks { get; init; }

    /// <summary>Textos das células de verificação (J163, E201, B295, B304, B315…) — só com completo = true.</summary>
    public required IReadOnlyDictionary<string, string> Textos { get; init; }

    /// <summary>Todas as células numéricas replicadas (só com completo = true).</summary>
    public IReadOnlyDictionary<string, double>? Celulas { get; init; }
}
