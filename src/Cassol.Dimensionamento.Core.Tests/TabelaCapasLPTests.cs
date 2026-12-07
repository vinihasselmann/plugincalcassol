using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>JQ10 (2026-12-07): tabela de esforços da Cassol na capa real — porte de lp_engine.capacidade (tests/test_lp.py).</summary>
public class TabelaCapasLPTests
{
    [Fact]
    public void Coluna_5_igual_a_planilha_exceto_LP32_que_usa_capa_7()
    {
        foreach (var t in MotorLP.Tabelas.Values)
            foreach (var c in t.Configs)
                Assert.Equal((c.MMax, c.VMax), MotorLP.TabelaCapas[t.Nome][c.Texto][t.Nome == "LP32" ? 7 : 5]);
    }

    [Fact]
    public void Exata_interpolada_e_regra_de_tres_acima_de_7()
    {
        Assert.Equal((22710.0, 8299.0), MotorLP.Capacidade("LP26,5", "10 x 12,7mm", 7));
        var (m65, v65) = MotorLP.Capacidade("LP26,5", "10 x 12,7mm", 6.5);
        Assert.Equal((21940 + 22710) / 2.0, m65, 9);
        Assert.Equal((8090 + 8299) / 2.0, v65, 9);
        var (m10, v10) = MotorLP.Capacidade("LP26,5", "10 x 12,7mm", 10);
        Assert.Equal(24000, m10, 9);
        Assert.Equal(8929, v10, 9);
        Assert.Throws<ArgumentOutOfRangeException>(() => MotorLP.Capacidade("LP20", "7 x 12,7mm", -1));
    }

    [Fact]
    public void Replica_da_planilha_nao_muda_e_otimizador_usa_a_capa_real()
    {
        var planilha = MotorLP.Calcular(new EntradaLP(2000, 7.8, 7))["LP26,5"];
        Assert.Equal(MotorLP.NaoPassa, planilha.Escolha);
        var r = OtimizadorLP.DimensionarMarca("LA01", "LP26.5", 2000, 7, new[] { 7.8 });
        Assert.Equal("cortante 10023 > 8299 kgf/m (10 x 12,7mm)", Assert.Single(r.Motivos));
    }
}
