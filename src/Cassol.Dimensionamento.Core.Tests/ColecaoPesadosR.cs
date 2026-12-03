namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// Testes pesados da R (otimizador com Parallel.For) rodam numa coleção sem paralelismo: o xUnit a executa depois das demais,
/// para não disputar CPU com o teste de tempo da L (OtimizadorVPLTests.Pior_caso_do_golden_roda_em_menos_de_1_s) — 2026-12-03.
/// </summary>
[CollectionDefinition(Nome, DisableParallelization = true)]
public sealed class ColecaoPesadosR
{
    public const string Nome = "Pesados R (sem paralelismo)";
}
