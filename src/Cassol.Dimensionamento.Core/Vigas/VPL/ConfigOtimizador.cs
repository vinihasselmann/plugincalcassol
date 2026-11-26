namespace Cassol.Dimensionamento.Core.Vigas.VPL;

/// <summary>
/// Parâmetros do otimizador VP-L — mesmos valores padrão de engine/vpl_otimizador.py::Config
/// (regras do app existente, docs/03).
/// </summary>
public sealed record ConfigOtimizador
{
    /// <summary>Faixa H140 ± tol para C143 (kgf/cm²).</summary>
    public double TolC143 { get; init; } = 10.0;
    /// <summary>Ø da cordoalha inferior (mm) — só 12,7.</summary>
    public double PhiCord { get; init; } = 12.7;
    /// <summary>Ø permitidos para as barras inferiores (mm), na ordem de geração.</summary>
    public double[] PhiBarraInf { get; init; } = { 10.0, 12.5, 16.0, 20.0, 25.0 };
    /// <summary>Posição das barras (cm) nas camadas 1/2/3.</summary>
    public double[] YsBarras { get; init; } = { 5.0, 12.0, 18.0 };
    public int NCordSup { get; init; } = 2;
    public double PhiCordSup { get; init; } = 9.5;
    public int NBarraSup { get; init; } = 2;
    public double PhiBarraSup { get; init; } = 10.0;
    /// <summary>Verificações da planilha exigidas (E143/J143 fora).</summary>
    public string[] Checks { get; init; } =
    {
        "ato_sup", "ato_inf", "montagem_sup", "montagem_inf",
        "elsd_sup", "elsf_sup", "elu_flexao", "elu_biela", "dominio",
    };
    public double MruMsdMin { get; init; } = 1.10;
    public double TaxaPassivaMax { get; init; } = 200.0;
    public double TaxaPassivaMaxSemProtensao { get; init; } = 160.0;
    public double TaxaProtendidaMax { get; init; } = 40.0;
    public double[] CapasPermitidas { get; init; } = { 5, 7, 10 };
    /// <summary>P13: L acima do catálogo de N em N cm (0 = desliga).</summary>
    public double LPassoExtra { get; init; } = 5.0;
    /// <summary>P13/P16: altura máxima da L estendida (cm).</summary>
    public double LHMax { get; init; } = 120.0;
    /// <summary>P17: catálogo L só até L85.</summary>
    public double LHCatalogoMax { get; init; } = 85.0;
    /// <summary>Calcula as combinações de uma seção em paralelo (não altera o resultado).</summary>
    public bool Paralelo { get; init; } = true;
}
