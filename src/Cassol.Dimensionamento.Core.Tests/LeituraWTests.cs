using Cassol.Dimensionamento.Core.Telhas;

namespace Cassol.Dimensionamento.Core.Tests;

/// <summary>W2/W3 (docs/20): leitura das telhas W, apoios em vigas de qualquer tipologia, entradas editáveis e troca de tipo (RW2/RW3).</summary>
public class LeituraWTests
{
    // J ao longo de X (y = 0, topo z = 1000, bw 40) e L paralela em y = 2434 (topo 1000, bw 30); W ao longo de Y entre as duas
    private static readonly VigaApoioW J = new() { Id = 1, Tipologia = "J", Marca = "V01", A = new(0, 0, 0), B = new(1000, 0, 0), ZTopoCm = 1000, BwCm = 40 };
    private static readonly VigaApoioW L = new() { Id = 2, Tipologia = "L", Marca = "V05", A = new(0, 2434, 0), B = new(1000, 2434, 0), ZTopoCm = 1000, BwCm = 30 };

    private static TelhaLidaW W(long id, double x, double comp = 2434, string marca = "W02", string tipo = "W53E-125x53cm_TERÇA 02",
                                double zFundo = 1000, params VigaApoioW[] vigas)
    {
        PontoCm a = new(x, 0, zFundo), b = new(x, comp, zFundo);
        return new TelhaLidaW
        {
            Id = id, Marca = marca, NomeTipo = tipo, TipoId = 6355012, ComprimentoCm = comp, LarguraCm = 125, A = a, B = b, ZFundoCm = zFundo,
            Apoios = ApoiosTelhaW.Detectar(a, b, zFundo, vigas.Length > 0 ? vigas : new[] { J, L }),
        };
    }

    [Fact]
    public void Tipo_pelo_prefixo_do_nome()
    {
        Assert.Equal("W53E", TelhaLidaW.TipoDoNome("W53E-125x53cm_TERÇA 02"));
        Assert.Equal("W37", TelhaLidaW.TipoDoNome("w37-125x37cm_TELHA 01"));
        Assert.Equal("", TelhaLidaW.TipoDoNome("TERÇA 02"));
    }

    [Fact]
    public void Apoio_nas_duas_pontas_com_lado()
    {
        var w = W(10, 300);
        Assert.Equal(2, w.Apoios.Count);
        var aj = w.Apoios.Single(a => a.Tipologia == "J");
        var al = w.Apoios.Single(a => a.Tipologia == "L");
        // sinal do lado = convenção do leitor da J (produto vetorial eixo × outra ponta): lados opostos nas duas vigas
        Assert.Equal((0, -1, "V01"), (aj.Ponta, aj.Lado, aj.Marca));
        Assert.Equal((1, 1, "V05"), (al.Ponta, al.Lado, al.Marca));
    }

    [Fact]
    public void Sem_apoio_fora_da_cota_ou_do_comprimento()
    {
        Assert.Empty(W(11, 300, zFundo: 1100).Apoios);                    // 100 cm acima do topo
        Assert.Empty(W(12, 1200).Apoios);                                // além do fim das vigas (> comp + 30)
        Assert.Single(W(13, 300, comp: 1500).Apoios);                    // a outra ponta não chega na L
    }

    [Fact]
    public void Agrupa_por_marca_moda_do_vao_e_apoios()
    {
        var gs = AgrupadorTelhasW.Agrupar(new[] { W(1, 100), W(2, 400), W(3, 700, comp: 2430), W(4, 300, marca: "") });
        Assert.Equal(new[] { "W02", "" }, gs.Select(g => g.Marca));
        var g = gs[0];
        Assert.Equal(("W53E", 2434.0, 3), (g.Tipo, g.VaoCm!.Value, g.Instancias.Count));
        Assert.Equal(new[] { ("J", "V01", 3), ("L", "V05", 3) }, g.Apoios);
        Assert.Equal("J V01 ×3, L V05 ×3", g.ApoiosTexto);
        Assert.Contains(gs[1].Avisos, a => a.Contains("Marca de tipo vazia"));
        var meia = AgrupadorTelhasW.Agrupar(new[] { W(5, 300, comp: 1500) })[0];
        Assert.Contains(meia.Avisos, a => a.Contains("só numa ponta"));
    }

    [Fact]
    public void Entradas_validam_e_dimensionam()
    {
        var g = AgrupadorTelhasW.Agrupar(new[] { W(1, 100) })[0];
        var m = EditorEntradasW.Inicial(g);
        Assert.Equal((2434.0, "W53E", 0.015, 25.0), (m.VaoCm, m.Tipo, m.TelhaMet, m.Acidental));
        Assert.Empty(EditorEntradasW.Validar(m));
        Assert.Contains(EditorEntradasW.Validar(m with { Tipo = "W99" }), x => x.Contains("W99"));
        Assert.Contains(EditorEntradasW.Validar(m with { VaoCm = 0 }), x => x.Contains("vão"));
        Assert.Contains(EditorEntradasW.Validar(m with { PesoW = 0 }), x => x.Contains("peso"));
        Assert.Null(EditorEntradasW.Dimensionar(m with { Dutos = -1 }));
        var r = EditorEntradasW.Dimensionar(m)!;                          // 24,34 m ≤ 25 → W53E fica
        Assert.True(r.Passou);
        Assert.Equal("W53E", r.Tipo);
        Assert.Equal(MotorTelhaW.Calcular(new EntradaW { Vao = 24.34, Tipo = "W53E" }), r.Calc);
    }

    private static readonly TipoWExistente[] Tipos =
    {
        new(4956221, "W37-125x37cm_TELHA 01", 0), new(6235392, "W53-125x53cm_TELHA 03", 0), new(6355012, "W53E-125x53cm_TERÇA 02", 142),
    };

    [Fact]
    public void Troca_para_tipo_existente_so_quando_muda()
    {
        var g = AgrupadorTelhasW.Agrupar(new[] { W(1, 100, comp: 2050, tipo: "W37-125x37cm_TELHA 01"), W(2, 400, comp: 2050, tipo: "W37-125x37cm_TELHA 01") })[0];
        var r = EditorEntradasW.Dimensionar(EditorEntradasW.Inicial(g))!;  // 20,5 m > 20 do W37 → W53
        var a = PlanoGravacaoW.Montar(g, r, Tipos)!;
        Assert.True(a.Troca);
        Assert.Equal(("W37", "W53", 6235392L, "W53-125x53cm_TELHA 03"), (a.TipoDe, a.TipoPara, a.TipoParaId!.Value, a.NomeTipoPara));
        Assert.Equal(new long[] { 1, 2 }, a.Instancias);

        var semTipo = PlanoGravacaoW.Montar(g, r, Tipos.Where(t => t.Tipo != "W53").ToArray())!;
        Assert.False(semTipo.Troca);
        Assert.Contains("carregue", semTipo.Aviso);

        var fica = AgrupadorTelhasW.Agrupar(new[] { W(3, 100) })[0];
        Assert.Null(PlanoGravacaoW.Montar(fica, EditorEntradasW.Dimensionar(EditorEntradasW.Inicial(fica))!, Tipos));

        var nao = MotorTelhaW.Dimensionar(new EntradaW { Vao = 26, Tipo = "W53E" });   // > 25: não passa, nada a trocar
        Assert.Null(PlanoGravacaoW.Montar(fica, nao, Tipos));
    }

    [Fact]
    public void Varios_tipos_do_mesmo_W_usa_o_mais_usado()
    {
        var g = AgrupadorTelhasW.Agrupar(new[] { W(1, 100, comp: 2050, tipo: "W37-125x37cm_TELHA 01") })[0];
        var r = EditorEntradasW.Dimensionar(EditorEntradasW.Inicial(g))!;
        var tipos = Tipos.Append(new TipoWExistente(7, "W53-125x53cm_TELHA 09", 5)).ToArray();
        var a = PlanoGravacaoW.Montar(g, r, tipos)!;
        Assert.Equal(7L, a.TipoParaId);
        Assert.Contains("o mais usado", a.Aviso);
    }

    [Fact]
    public void Cargas_por_viga_somam_os_lados_e_por_marca_pegam_o_pior()
    {
        // V01 (J, y = 0) recebe W dos dois lados: W de 2434 do lado +y e uma de 2000 do lado −y
        PontoCm a = new(300, -2000, 1000), b = new(300, 0, 1000);
        var wNeg = new TelhaLidaW { Id = 20, Marca = "W01", NomeTipo = "W37-125x37cm_TELHA 01", ComprimentoCm = 2000, A = a, B = b, ZFundoCm = 1000,
                                    Apoios = ApoiosTelhaW.Detectar(a, b, 1000, new[] { J }) };
        var tel = new[] { W(1, 100), W(2, 400), wNeg };
        var pv = CargasW.PorViga(tel);
        var r53 = MotorTelhaW.Calcular(new EntradaW { Vao = 24.34, Tipo = "W53E" });
        var r37 = MotorTelhaW.Calcular(new EntradaW { Vao = 20, Tipo = "W37" });
        var j = pv[1];
        Assert.Equal((2, 3), (j.Lados, j.NW));
        Assert.True(Math.Abs(j.G1 - (r53.C16 + r37.C16)) < 1e-12 && Math.Abs(j.Q - (r53.C18 + r37.C18)) < 1e-12);
        var l = pv[2];                                                  // L só de um lado
        Assert.Equal((1, r53.C16), (l.Lados, l.G1));
        var m = CargasW.PorMarca(new long[] { 1, 2, 99 }, pv)!;
        Assert.Equal(j.G1, m.G1);
        Assert.StartsWith("cobertura: SC-G1/SC-G2/SC-Q", m.Texto);
        Assert.Null(CargasW.PorMarca(new long[] { 99 }, pv));
        Assert.Null(CargasW.Reacao(new TelhaLidaW { NomeTipo = "X", ComprimentoCm = 2000 }));
    }

    [Fact]
    public void W_inclinada_apoia_nas_duas_pontas_com_o_fundo_de_cada_ponta()   // 30.362: J a 1465, I a 1505 (2026-12-09)
    {
        var jb = new VigaApoioW { Id = 1, Tipologia = "J", Marca = "V02", A = new(0, 2434, 0), B = new(1000, 2434, 0), ZTopoCm = 1465, BwCm = 40 };
        var ia = new VigaApoioW { Id = 3, Tipologia = "I", Marca = "V01", A = new(0, 0, 0), B = new(1000, 0, 0), ZTopoCm = 1505, BwCm = 40 };
        PontoCm a = new(300, 2434, 1518), b = new(300, 0, 1558);          // eixo no topo da W (53 cm): sobe 40 cm até a I
        var apoios = ApoiosTelhaW.Detectar(a, b, 1465, new[] { jb, ia });
        Assert.Equal(new[] { "I", "J" }, apoios.Select(x => x.Tipologia).OrderBy(t => t));
        var porViga = CargasW.PorViga(new[] { new TelhaLidaW { Id = 9, NomeTipo = "W53E-125x53cm_TERÇA 02", ComprimentoCm = 2434, A = a, B = b,
                                                               ZFundoCm = 1465, Apoios = apoios } });
        Assert.True(porViga.ContainsKey(3) && porViga[3].G1 > 0);
    }
}
