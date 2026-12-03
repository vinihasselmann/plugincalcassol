using System.Text.Json;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.SemProtensao;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>
/// Regra "Testar viga sem protensão" (último recurso, L e T — 2026-12-03): paridade com tests/golden/sem_protensao.json
/// em TODOS os casos dos goldens do otimizador L e T + V08 (quem passa hoje fica idêntico; quem muda bate com o Python),
/// opção desligada = otimizador de sempre, e a marca inteira (pior caso) sem mudança quando a rodada 1 passa.
/// </summary>
public class SemProtensaoTests
{
    private static readonly JsonObject G = JsonNode.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "golden", "sem_protensao.json")))!.AsObject();

    public static IEnumerable<object[]> CasosL() => Enumerable.Range(0, G["L"]!.AsArray().Count).Select(i => new object[] { i });
    public static IEnumerable<object[]> CasosT() => Enumerable.Range(0, G["T"]!.AsArray().Count).Select(i => new object[] { i });

    private static void Conferir(JsonNode g, bool passou, string modo, string? secao, string msg, IEnumerable<string> avisos,
                                 IEnumerable<string> testadas, int[]? cord, int[]? barras, double[]? phis,
                                 double? msd, double? mru, double? txCa, double? txCp, string rot)
    {
        Assert.Equal(g["passou"]!.GetValue<bool>(), passou);
        Assert.Equal(g["modo"]!.GetValue<string>(), modo);
        Assert.Equal(g["secao"]?.GetValue<string>(), secao);
        Assert.Equal(g["mensagem"]!.GetValue<string>(), msg);
        Assert.Equal(g["avisos"]!.AsArray().Select(x => x!.GetValue<string>()), avisos);
        Assert.Equal(g["secoes_testadas"]!.AsArray().Select(x => x!.GetValue<string>()), testadas);
        if (g["layout"] is JsonObject lay)
        {
            Assert.Equal(lay["cord"]!.AsArray().Select(x => x!.GetValue<int>()), cord!);
            Assert.Equal(lay["barras"]!.AsArray().Select(x => x!.GetValue<int>()), barras!);
            Assert.Equal(lay["phi_barras"]!.AsArray().Select(x => x!.GetValue<double>()), phis!);
            var c = g["calc"]!;
            Assert.True(Golden.Proximo(msd!.Value, c["Msd"]!.GetValue<double>()), $"{rot} Msd");
            Assert.True(Golden.Proximo(mru!.Value, c["MRU"]!.GetValue<double>()), $"{rot} MRU");
            Assert.True(Golden.Proximo(txCa!.Value, c["TX_passiva"]!.GetValue<double>()), $"{rot} TX CA");
            Assert.True(Golden.Proximo(txCp!.Value, c["TX_prot"]!.GetValue<double>()), $"{rot} TX CP");
        }
        else Assert.Null(cord);
    }

    private static void ConferirL(JsonNode g, ResultadoOtimizacao r, string rot) =>
        Conferir(g, r.Passou, r.Modo, r.Secao?.Nome, r.Mensagem, r.Avisos, r.SecoesTestadas, r.Layout?.Cord, r.Layout?.Barras,
                 r.Layout?.PhiBarras, r.Calc?.Msd, r.Calc?.MRU, r.Calc?.TxPassiva, r.Calc?.TxProt, rot);

    private static void ConferirT(JsonNode g, ResultadoOtimizacaoT r, string rot) =>
        Conferir(g, r.Passou, r.Modo, r.Secao?.Nome, r.Mensagem, r.Avisos, r.SecoesTestadas, r.Layout?.Cord, r.Layout?.Barras,
                 r.Layout?.PhiBarras, r.Calc?.Msd, r.Calc?.MRU, r.Calc?.TxPassiva, r.Calc?.TxProt, rot);

    [Theory]
    [MemberData(nameof(CasosL))]
    public void L_com_opcao_igual_ao_python(int i)
    {
        var c = G["L"]![i]!;
        var e = Golden.Entrada(c["entrada"]!);
        ConferirL(c["com_opcao"]!, SemProtensaoL.Dimensionar(e), $"L {i}");
        if (c["rodada1"]!["passou"]!.GetValue<bool>())        // quem passa hoje: idêntico ao otimizador de sempre
            Assert.Equal(c["rodada1"]!.ToJsonString(), c["com_opcao"]!.ToJsonString());
    }

    [Theory]
    [MemberData(nameof(CasosT))]
    public void T_com_opcao_igual_ao_python(int i)
    {
        var c = G["T"]![i]!;
        var e = c["entrada"].Deserialize<EntradaVPT>(Golden.Opcoes)!;
        ConferirT(c["com_opcao"]!, SemProtensaoT.Dimensionar(e), $"T {c["rotulo"]}");
        if (c["rodada1"]!["passou"]!.GetValue<bool>())
            Assert.Equal(c["rodada1"]!.ToJsonString(), c["com_opcao"]!.ToJsonString());
    }

    [Fact]
    public void Opcao_desligada_e_o_otimizador_de_sempre()
    {
        var c = G["T"]!.AsArray().First(x => x!["rotulo"]!.GetValue<string>() == "V08_rampa")!;
        var e = c["entrada"].Deserialize<EntradaVPT>(Golden.Opcoes)!;
        ConferirT(c["rodada1"]!, SemProtensaoT.Dimensionar(e, testarSemProtensao: false), "V08 desligada");
        ConferirT(c["rodada1"]!, OtimizadorVPT.Dimensionar(e), "V08 rodada 1");
        var r = SemProtensaoT.Dimensionar(e);
        Assert.True(r.Passou);
        Assert.Equal("T45/25x40", r.Secao!.Nome);
        Assert.True(SemProtensaoComum.EhSemProtensao(r.Mensagem));
    }

    [Fact]
    public void Config_relaxada_so_tira_montagem_inf_e_a_faixa()
    {
        var l = new ConfigOtimizador(); var rl = SemProtensaoL.Relaxada(l);
        Assert.Equal(new[] { "montagem_inf" }, l.Checks.Except(rl.Checks));
        Assert.Equal(double.PositiveInfinity, rl.TolC143);
        var t = new ConfigOtimizadorT(); var rt = SemProtensaoT.Relaxada(t);
        Assert.Equal(new[] { "montagem_inf" }, t.Checks.Except(rt.Checks));
        Assert.Equal(double.PositiveInfinity, rt.TolFaixa);
        Assert.Equal(10.0, l.TolC143);                     // a config original não muda
        Assert.Contains("montagem_inf", t.Checks);
    }

    // ---------------------------------------------------------------- marca inteira (pior caso)
    private static string Config(string arq) => Path.Combine(AppContext.BaseDirectory, "config", arq);
    private static readonly PadroesProjeto Obra = PadroesProjeto.CarregarArquivo(Config(PadroesProjeto.NomeArquivo));

    private static GrupoVigaT Grupo(double compCm, double sobrecarga) => Assert.Single(AgrupadorVigasT.Agrupar(new[] { new VigaLidaT
    {
        Id = 1, Marca = "V08", NomeTipo = "T55-40x35cm-V08", Hp = 55, Bw = 40, H3 = 10, H2 = 10, Hc = 0, ComprimentoCm = compCm,
        LajeEsquerda = new LajeLida { Id = 2, Marca = "LA02", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = sobrecarga, CapaCm = 5, EstruturaCm = 20 },
        LajeDireita = new LajeLida { Id = 3, Marca = "LA03", Modelo = "LP20", VaoLajeCm = 780, SobrecargaTotal = sobrecarga, CapaCm = 5, EstruturaCm = 20 },
    } }, Obra, PadroesVPT.CarregarArquivo(Config(PadroesVPT.NomeArquivo))));

    private static string Texto(ResultadoGrupoT rg) =>
        string.Join("|", rg.Avisos) + "#" + string.Join("#", rg.Avaliacoes.Select(a =>
            $"{a.Resultado.Passou};{a.Resultado.Modo};{a.Resultado.Secao?.Nome};{a.Resultado.Mensagem};{string.Join(",", a.Resultado.Avisos)};" +
            $"{(a.Resultado.Layout is { } L ? string.Join(",", L.Cord) + "/" + string.Join(",", L.Barras) + "/" + string.Join(",", L.PhiBarras) : "")};" +
            $"{a.Resultado.Calc?.Msd:R};{a.Resultado.Calc?.MRU:R}"));

    [Fact]
    public void Marca_V08_passa_so_com_barras_e_desligada_fica_como_antes()
    {
        var g = Grupo(247.5, 1000);
        var antes = DimensionadorGrupoT.Dimensionar(g);
        Assert.False(antes.Escolhido!.Resultado.Passou);
        Assert.Equal(Texto(antes), Texto(SemProtensaoT.DimensionarGrupo(g, testarSemProtensao: false)));
        var com = SemProtensaoT.DimensionarGrupo(g);
        var r = com.Escolhido!.Resultado;
        Assert.True(r.Passou);
        Assert.Equal("CA", r.Modo);
        Assert.Equal(0, r.Layout!.NCord);
        var linha = ResumoResultadoT.De(g, com);
        Assert.Equal(StatusLinha.Passa, linha.Status);
        Assert.StartsWith(SemProtensaoComum.Rotulo, linha.Mensagem);
    }

    [Fact]
    public void Marca_que_ja_passa_fica_identica_com_a_opcao_ligada()
    {
        var g = Grupo(700, 500);
        var antes = DimensionadorGrupoT.Dimensionar(g);
        Assert.True(antes.Escolhido!.Resultado.Passou);
        Assert.Equal(Texto(antes), Texto(SemProtensaoT.DimensionarGrupo(g)));
    }
}
