namespace Cassol.Dimensionamento.Core.Vigas.VPL;

/// <summary>
/// Saída do MotorVPL. As chaves de <see cref="Valores"/> e <see cref="Checks"/> são exatamente as do
/// dicionário devolvido por engine/vpl_engine.py::calcular (ex.: "Msd", "C143", "TX_passiva").
/// </summary>
public sealed class ResultadoVPL
{
    internal ResultadoVPL(Dictionary<string, double> valores, double? custo, int? dominio,
                          Dictionary<string, bool> checks)
    {
        Valores = valores;
        Custo = custo;
        Dominio = dominio;
        Checks = checks;
    }

    /// <summary>Grandezas numéricas (sem custo e domínio, que podem ser nulos).</summary>
    public IReadOnlyDictionary<string, double> Valores { get; }

    /// <summary>C241 — custo R$/m; null se a taxa passiva cai abaixo da tabela de custo.</summary>
    public double? Custo { get; }

    /// <summary>B195 — domínio 2 ou 3; null = "ERRO de domínio".</summary>
    public int? Dominio { get; }

    /// <summary>Verificações da planilha: ato_sup, ato_inf, montagem_sup, montagem_inf, elsd_sup,
    /// elsd_inf, elsf_sup, elsf_inf, elu_flexao, elu_biela, dominio.</summary>
    public IReadOnlyDictionary<string, bool> Checks { get; }

    public double this[string chave] => Valores[chave];

    public double Msd => Valores["Msd"];
    public double MRU => Valores["MRU"];
    public double Vsd => Valores["Vsd"];
    public double VRd2 => Valores["VRd2"];
    public double C143 => Valores["C143"];
    public double H140 => Valores["H140"];
    public double TxPassiva => Valores["TX_passiva"];
    public double TxProt => Valores["TX_prot"];
    public double Ac => Valores["ac"];
}
