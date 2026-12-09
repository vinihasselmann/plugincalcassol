using Cassol.Dimensionamento.Core.Renumerar;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>"Renumerar elementos" (N1, docs/11-renumerar.md): nomes = rotina RenomearElementos.dyn (+ D1), conflitos (D5)
/// e marca automática (D3/D4). Casos com tipos reais do modelo 30.352-01.</summary>
public class RenumeradorTests
{
    private static TipoLido T(long id, string familia, CategoriaElemento cat, string modelo, string nome, string marca, params (string, double?)[] ps) => new()
    {
        Id = id, Familia = familia, Categoria = cat, Modelo = modelo, NomeAtual = nome, Marca = marca, NPecas = 1,
        Parametros = ps.ToDictionary(p => p.Item1, p => p.Item2),
    };

    private static TipoLido L(long id, string nome, string marca, double h, double bw, double assento) =>
        T(id, "CASSOL-PREO-Viga-L", CategoriaElemento.Viga, "L", nome, marca, ("SEÇÃO-Altura", h), ("SEÇÃO-Largura", bw), ("ASSENTO-Altura", assento));
    private static TipoLido Laje(long id, string nome, string marca, double esp, double sc) =>
        T(id, "Piso", CategoriaElemento.Laje, "LP", nome, marca, ("Espessura-padrão", esp), ("LAJE-Sobrecarga", sc));

    [Theory]
    [InlineData(20.0, "20")]
    [InlineData(58.5, "58.5")]
    [InlineData(22.25, "22.25")]
    [InlineData(0.125, "0.12")]       // round(0.125, 2) do Python = 0.12 (meio para o par)
    [InlineData(2.675, "2.67")]       // binário abaixo de 2,675
    [InlineData(64.999999, "65")]
    [InlineData(0.005, "0.01")]
    [InlineData(1.005, "1")]          // binário 1,00499…
    public void Fmt_igual_ao_da_rotina(double v, string esperado) => Assert.Equal(esperado, Renumerador.Fmt(v));

    [Fact]
    public void Viga_J_U_e_pilar_com_condutor_pluvial()   // D9–D11 (2026-12-08, modelo 30.362 Paletrans)
    {
        var j = T(10, "CASSOL-PREO-Viga-J", CategoriaElemento.Viga, "J", "J60-40x60cm", "V01",
                  ("SEÇÃO-Altura", 150), ("SEÇÃO-Largura", 60), ("SEÇÃO-Altura do Lado Menor", 110));
        Assert.Equal("J150-60x110cm-V01", Renumerador.Nome(j, "V01").Nome);
        var j2 = T(11, "CASSOL-PREO-Viga-J", CategoriaElemento.Viga, "J", "x", "", ("SEÇÃO-Altura", 60), ("SEÇÃO-Largura", 40));
        Assert.Contains("SEÇÃO-Altura do Lado Menor", Renumerador.Nome(j2, "V01").Erro);
        var u = T(12, "CASSOL-PREO-Viga-U", CategoriaElemento.Viga, "U", "x", "", ("SEÇÃO-Altura", 70), ("SEÇÃO-Largura", 40));
        Assert.Equal("U70-40x70cm-V02", Renumerador.Nome(u, "V02").Nome);
        var p = T(13, "CASSOL-PREO-Pilar-R+PL", CategoriaElemento.Pilar, "R+PL", "R-00x00cm Ø000mm_PILAR 01", "P02",
                  ("SEÇÃO-Altura", 50), ("SEÇÃO-Largura", 50), ("CONDUTOR PLUVIAL-Diâmetro", 15));
        Assert.Equal("R-50x50cm Ø150mm-P02", Renumerador.Nome(p, "P02").Nome);
        var p2 = T(14, "CASSOL-PREO-Pilar-R+PL", CategoriaElemento.Pilar, "R+PL", "x", "", ("SEÇÃO-Altura", 50), ("SEÇÃO-Largura", 40));
        Assert.Contains("CONDUTOR PLUVIAL-Diâmetro", Renumerador.Nome(p2, "P03").Erro);
        Assert.DoesNotContain(Renumerador.Familias, f => f.Nome.Contains("Viga-W"));      // telha W = cobertura, fora
        Assert.Equal(new[] { "SEÇÃO-Altura", "SEÇÃO-Largura", "CONDUTOR PLUVIAL-Diâmetro" },
                     Renumerador.ParametrosDe(Renumerador.Familias.Single(f => f.Modelo == "R+PL")));
        // marca automática: J/U na numeração única das vigas (depois de L/T/I/R), pilar R+PL com os pilares
        var auto = Renumerador.MarcasAutomaticas(new[] { (u, ""), (j, ""), (L(15, "x", "", 90, 40, 25), ""), (p, "") }, soVazias: false);
        Assert.Equal(new[] { "V01", "V02", "V03" }, new[] { auto[15], auto[10], auto[12] });
        Assert.Equal("P01", auto[13]);
    }

    [Fact]
    public void Nomes_de_vigas_pilar_e_laje_iguais_aos_da_rotina()
    {
        Assert.Equal("L90-40x65cm-V05", Renumerador.Nome(L(1, "x", "", 90, 40, 25), "V05").Nome);
        Assert.Equal("L90-40x58.5cm-V06", Renumerador.Nome(L(1, "x", "", 90, 40, 31.5), "V06").Nome);
        Assert.Equal("L90-40x65cm", Renumerador.Nome(L(1, "x", "", 90, 40, 25), "  ").Nome);                 // sem marca
        var t = T(2, "CASSOL-PREO-Viga-T", CategoriaElemento.Viga, "T", "x", "", ("SEÇÃO-Altura", 55), ("ALMA-Largura", 40),
                  ("MESA SUPERIOR-Altura", 10), ("ABA SUPERIOR-Altura", 10));
        Assert.Equal("T55-40x35cm-V08", Renumerador.Nome(t, "V08").Nome);
        var r = T(3, "CASSOL-PREO-Viga-R", CategoriaElemento.Viga, "R", "x", "", ("SEÇÃO-Altura", 90), ("SEÇÃO-Largura", 30));
        Assert.Equal("R90-30x90cm-V10", Renumerador.Nome(r, "V10").Nome);
        var i = T(4, "CASSOL-PREO-Viga-I", CategoriaElemento.Viga, "I", "I90-50x90cm-V01", "", ("SEÇÃO-Altura", 90), ("MESA INFERIOR-Largura", 50));
        Assert.Equal("I90-50x90cm-V01", Renumerador.Nome(i, "V01").Nome);
        var p = T(5, "CASSOL-PREO-Pilar-R", CategoriaElemento.Pilar, "R", "x", "", ("SEÇÃO-Altura", 50), ("SEÇÃO-Largura", 40));
        Assert.Equal("R-40x50cm-P03", Renumerador.Nome(p, "P03").Nome);
        Assert.Equal("LA02-LP20 SC=1000", Renumerador.Nome(Laje(6, "Laje 25", "", 25, 1000), "LA02").Nome);
        // D7 (2026-12-04): LP = espessura − capa REAL. LA01 do 30.352-01: 26,5 + capa 7 = 33,5 → LP26.5 (a rotina dava LP28.5)
        var la01 = T(7, "Piso", CategoriaElemento.Laje, "LP", "LA01-LP28.5 SC=2000", "LA01",
                     ("Espessura-padrão", 33.5), ("LAJE-Sobrecarga", 2000), (Renumerador.CapaLaje, 7));
        Assert.Equal("LA01-LP26.5 SC=2000", Renumerador.Nome(la01, "LA01").Nome);
        var capa5 = T(8, "Piso", CategoriaElemento.Laje, "LP", "x", "LA02",
                      ("Espessura-padrão", 25), ("LAJE-Sobrecarga", 1000), (Renumerador.CapaLaje, 5));
        Assert.Equal("LA02-LP20 SC=1000", Renumerador.Nome(capa5, "LA02").Nome);
    }

    [Fact]
    public void Viga_I_mantem_o_sufixo_MS_D1()
    {
        var i = T(4, "CASSOL-PREO-Viga-I", CategoriaElemento.Viga, "I", "I100-40x100cm_MS22cm-V05", "V05",
                  ("SEÇÃO-Altura", 100), ("MESA INFERIOR-Largura", 40), ("MESA SUPERIOR-Altura", 22), ("MESA SUPERIOR-Largura", 40));
        Assert.Equal("I100-40x100cm_MS22cm-V07", Renumerador.Nome(i, "V07").Nome);
        Assert.Equal("I100-40x100cm_MS24cm-V05", Renumerador.Nome(i with { Parametros = new Dictionary<string, double?>
        {
            ["SEÇÃO-Altura"] = 100, ["MESA INFERIOR-Largura"] = 40, ["MESA SUPERIOR-Altura"] = 24,
        } }, "V05").Nome);                                                                                   // recalculado com h.5
        Assert.Equal("I100-40x100cm-V05", Renumerador.Nome(i with { NomeAtual = "qualquer" }, "V05").Nome);    // sem sufixo no nome atual
    }

    [Fact]
    public void Erros_da_rotina()
    {
        Assert.Equal("Marca de tipo vazia", Renumerador.Nome(Laje(6, "Laje", "", 25, 1000), "").Erro);
        Assert.Contains("ASSENTO-Altura", Renumerador.Nome(T(1, "CASSOL-PREO-Viga-L", CategoriaElemento.Viga, "L", "x", "",
                                                             ("SEÇÃO-Altura", 90), ("SEÇÃO-Largura", 40)), "V1").Erro);
        Assert.Contains("secao ausente", Renumerador.Nome(T(1, "CASSOL-PREO-Viga-R", CategoriaElemento.Viga, "R", "x", ""), "V1").Erro);
    }

    [Fact]
    public void Conflitos_de_nome_e_marca_repetida_D5()
    {
        var a = L(1, "L90-40x65cm-V05", "V05", 90, 40, 25);
        var b = L(2, "L90-40x65cm", "", 90, 40, 25);
        var c = L(3, "L90-40x58.5cm-V06", "V06", 90, 40, 31.5);
        var r = Renumerador.Avaliar(new[] { (a, "V05"), (b, "V05"), (c, "V06") });
        Assert.Contains("repetido", r[0].Erro);
        Assert.Contains("repetido", r[1].Erro);
        Assert.Null(r[2].Erro);
        Assert.False(r[2].Muda);
        Assert.Contains(r[0].Avisos, x => x.StartsWith("marca V05 também em"));
        var ocup = new Dictionary<string, IReadOnlyCollection<string>> { ["CASSOL-PREO-Viga-L"] = new[] { "L90-40x65cm-V09" } };
        var r2 = Renumerador.Avaliar(new[] { (a, "V09") }, ocup);
        Assert.Contains("já existe um tipo", r2[0].Erro);
        var r3 = Renumerador.Avaliar(new[] { (a, "V07") }, ocup);
        Assert.True(r3[0].Muda);
        Assert.Equal("L90-40x65cm-V07", r3[0].NomeNovo);
    }

    [Fact]
    public void Caractere_proibido_pelo_Revit_vira_erro()
    {
        var a = L(1, "L90-40x65cm-V05", "V05", 90, 40, 25);
        Assert.Contains("caractere não aceito", Renumerador.Avaliar(new[] { (a, "V0;5") })[0].Erro);
        Assert.Contains("caractere não aceito", Renumerador.Avaliar(new[] { (a, "V~1") })[0].Erro);
        Assert.Null(Renumerador.Avaliar(new[] { (a, "V15") })[0].Erro);
        Assert.Null(Renumerador.Avaliar(new[] { (Laje(6, "x", "LA01", 33.5, 2000), "LA01") })[0].Erro);   // "=" e espaço são aceitos
    }

    [Fact]
    public void Marca_automatica_so_vazias_e_tudo_D3_D4()
    {
        var a = L(1, "a", "V05", 90, 40, 25);
        var b = L(2, "b", "", 75, 40, 25);
        var c = L(3, "c", "", 90, 40, 31.5);
        var r = T(4, "CASSOL-PREO-Viga-R", CategoriaElemento.Viga, "R", "r", "", ("SEÇÃO-Altura", 50), ("SEÇÃO-Largura", 20));
        var la = Laje(5, "laje", "", 25, 1000);
        var linhas = new[] { (a, "V05"), (b, ""), (c, ""), (r, ""), (la, "") };
        var vazias = Renumerador.MarcasAutomaticas(linhas, soVazias: true);
        Assert.Equal(new Dictionary<long, string> { [2] = "V01", [3] = "V02", [4] = "V03", [5] = "LA01" }, vazias);
        var tudo = Renumerador.MarcasAutomaticas(linhas, soVazias: false);
        Assert.Equal("V01", tudo[2]);     // L h 75 primeiro
        Assert.Equal("V02", tudo[1]);     // L h 90 bw 40, nome "a"
        Assert.Equal("V03", tudo[3]);
        Assert.Equal("V04", tudo[4]);     // R depois das L
        Assert.Equal("LA01", tudo[5]);
        var comV01 = Renumerador.MarcasAutomaticas(new[] { (a, "V01"), (b, "") }, soVazias: true);
        Assert.Equal("V02", comV01[2]);   // pula número já usado
    }

    [Fact]
    public void Laje_com_alveolos_preenchidos_tem_nome_proprio()
    {
        // JA5 (usuário, 2026-12-08): "LA01-LP26.5+2AP69cm"; quantidade não inteira ou 0 = laje normal
        var baseLaje = new TipoLido
        {
            Id = 1, Familia = Renumerador.FamiliaPiso, Categoria = CategoriaElemento.Laje, Modelo = "LP", NomeAtual = "x", Marca = "LA01",
            Parametros = new Dictionary<string, double?>
            {
                [Renumerador.Espessura] = 33.5, [Renumerador.Sobrecarga] = 2000, [Renumerador.CapaLaje] = 7,
                [Renumerador.AlvQuantidade] = 2, [Renumerador.AlvComprimento] = 69,
            },
        };
        Assert.Equal("LA01-LP26.5+2AP69cm", Renumerador.Nome(baseLaje, "LA01").Nome);
        var p = new Dictionary<string, double?>(baseLaje.Parametros) { [Renumerador.AlvQuantidade] = 0 };
        Assert.Equal("LA01-LP26.5 SC=2000", Renumerador.Nome(baseLaje with { Parametros = p }, "LA01").Nome);
        p[Renumerador.AlvQuantidade] = 2.675;
        Assert.Equal("LA01-LP26.5 SC=2000", Renumerador.Nome(baseLaje with { Parametros = p }, "LA01").Nome);
    }
}
