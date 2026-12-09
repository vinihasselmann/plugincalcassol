// CÓPIA da VP-L (Core/Vigas/VPL/ResultadoVPL.cs) para a viga calha J — fase CL4, 2026-12-08. A L não pode mudar (usuário):
// duplicata independente, porte de engine/vpj_engine.py. Diferenças (marcadas "J:"): canal, lajes dos 2 lados (só carga), SC, água, bf.eq = bf.
namespace Cassol.Dimensionamento.Core.Vigas.VPJ;

/// <summary>
/// Saída do MotorVPJ. As chaves de <see cref="Valores"/> e <see cref="Checks"/> são exatamente as do
/// dicionário devolvido por engine/vpl_engine.py::calcular (ex.: "Msd", "C143", "TX_passiva").
/// Leve de propósito (vetor fixo; dicionários só quando pedidos): o otimizador mantém ~19 mil por seção.
/// </summary>
public sealed class ResultadoVPJ
{
    /// <summary>Nomes das grandezas, na ordem do vetor interno (= ordem do dicionário do Python).</summary>
    public static readonly IReadOnlyList<string> Nomes = new[]
    {
        "bf", "lp", "a_canal", "pp_e", "pp_d", "cap",   // J:
        "eci", "ecs", "fat_i", "fctm", "fcti", "fctf", "fat_cp",
        "hinf", "hsup", "ac", "cg", "ix", "ws", "wi", "cg_f", "ix_f",
        "pp_viga", "g1", "g2", "q", "Msd", "RE", "RD",
        "M_cqp", "M_cf", "M_cr", "asp", "yp", "Fpi", "TXp",
        "H109", "H110", "H112", "H113", "C115", "C116",
        "C121", "C122", "C128", "C129", "C131", "C132",
        "C139", "C140", "H140", "C142", "C143", "H142", "H143",
        "TXs", "C171", "C190", "MRU",
        "Vsd", "VRd2", "Vc0", "Asw", "TXasw",
        "TX_passiva", "TX_prot",
    };

    /// <summary>Verificações da planilha, na ordem do vetor interno.</summary>
    public static readonly IReadOnlyList<string> NomesChecks = new[]
    {
        "ato_sup",       // J112
        "ato_inf",       // J113
        "montagem_sup",  // E131
        "montagem_inf",  // E132
        "elsd_sup",      // E142
        "elsd_inf",      // E143
        "elsf_sup",      // J142
        "elsf_inf",      // J143
        "elu_flexao",    // B203
        "elu_biela",     // B212
        "dominio",       // B195
    };

    private static readonly Dictionary<string, int> _indice =
        Nomes.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i);
    private static readonly Dictionary<string, int> _indiceCheck =
        NomesChecks.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i);
    private static readonly int iMsd = _indice["Msd"], iMRU = _indice["MRU"], iVsd = _indice["Vsd"],
        iVRd2 = _indice["VRd2"], iC143 = _indice["C143"], iH140 = _indice["H140"],
        iTxPas = _indice["TX_passiva"], iTxProt = _indice["TX_prot"], iAc = _indice["ac"];

    private readonly double[] _v;
    private readonly bool[] _checks;
    private IReadOnlyDictionary<string, double>? _valores;
    private IReadOnlyDictionary<string, bool>? _checksDict;

    internal ResultadoVPJ(double[] valores, double? custo, int? dominio, bool[] checks)
    {
        if (valores.Length != Nomes.Count || checks.Length != NomesChecks.Count)
            throw new ArgumentException("tamanho do vetor de resultados inválido");
        _v = valores;
        _checks = checks;
        Custo = custo;
        Dominio = dominio;
    }

    /// <summary>Grandezas numéricas (sem custo e domínio, que podem ser nulos).</summary>
    public IReadOnlyDictionary<string, double> Valores =>
        _valores ??= Nomes.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => _v[x.i]);

    /// <summary>C241 — custo R$/m; null se a taxa passiva cai abaixo da tabela de custo.</summary>
    public double? Custo { get; }

    /// <summary>B195 — domínio 2 ou 3; null = "ERRO de domínio".</summary>
    public int? Dominio { get; }

    /// <summary>Verificações da planilha (chaves em <see cref="NomesChecks"/>).</summary>
    public IReadOnlyDictionary<string, bool> Checks =>
        _checksDict ??= NomesChecks.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => _checks[x.i]);

    /// <summary>Verificação pelo nome, sem alocar.</summary>
    public bool Check(string nome) =>
        _indiceCheck.TryGetValue(nome, out int i) ? _checks[i] : throw new KeyNotFoundException(nome);

    public double this[string chave] =>
        _indice.TryGetValue(chave, out int i) ? _v[i] : throw new KeyNotFoundException(chave);

    public double Msd => _v[iMsd];
    public double MRU => _v[iMRU];
    public double Vsd => _v[iVsd];
    public double VRd2 => _v[iVRd2];
    public double C143 => _v[iC143];
    public double H140 => _v[iH140];
    public double TxPassiva => _v[iTxPas];
    public double TxProt => _v[iTxProt];
    public double Ac => _v[iAc];
}
