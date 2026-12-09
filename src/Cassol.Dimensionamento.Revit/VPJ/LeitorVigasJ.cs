using System.IO;
using System.Text.Json;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.VPJ;

/// <summary>Leitura das calhas J: grupos por Marca de tipo + contexto.</summary>
public sealed record ResultadoLeituraJ(IReadOnlyList<GrupoVigaJ> Grupos, int NVigas, string Origem, int NTercas,
                                       IReadOnlyList<string> AvisosGerais);

/// <summary>Terças W (família, parâmetros e tolerância de apoio) — seção "tercas" de mapeamento_parametros_vpj.json.</summary>
public sealed record ConfigTercas(string Familia, string Comprimento, string Largura, string Altura, double ToleranciaCm);

/// <summary>Configuração da J: mapeamento da J (vigas + terças W), mapeamento da L (pisos, só leitura — J2), obra e
/// mapeamento da viga U (U1; null = arquivo ausente → U não lida).</summary>
public sealed record ConfigJ(MapeamentoParametros MapaJ, ConfigTercas Tercas, PadroesProjeto Obra, MapeamentoParametros MapaPisos,
                             MapeamentoParametros? MapaU = null);

/// <summary>
/// CL5 — leitura das calhas VP-J (família CASSOL-PREO-Viga-J, Modelo "J") da seleção ou do modelo. Seção e canal pelo tipo;
/// terças W apoiadas (RCL3) por geometria: uma ponta da W sobre o eixo da calha (distância ≤ bw/2 + tolerância, dentro do
/// comprimento) e o fundo da W na altura do topo da calha (± tolerância). Lado = de que lado do eixo fica a outra ponta.
/// </summary>
public static class LeitorVigasJ
{
    public const string NomeMapa = "mapeamento_parametros_vpj.json";
    public const string NomeMapaU = "mapeamento_parametros_vpu.json";

    public static ConfigJ CarregarConfig()
    {
        var (mapaL, obra) = LeitorVigas.CarregarConfig();   // obra + tetos do usuário; mapa da L só para pisos (J2)
        string caminho = Path.Combine(LeitorVigas.PastaAddin, NomeMapa);
        string json = File.ReadAllText(caminho);
        var mapa = MapeamentoParametros.Carregar(json);
        var t = new ConfigTercas("CASSOL-PREO-Viga-W", "PEÇA-Comprimento", "SEÇÃO-Largura", "SEÇÃO-Altura", 30);
        using (var doc = JsonDocument.Parse(json))
            if (doc.RootElement.TryGetProperty("tercas", out var x))
            {
                string S(string k, string padrao) => x.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString()! : padrao;
                t = new ConfigTercas(S("familia", t.Familia), S("comprimento", t.Comprimento), S("largura", t.Largura), S("altura", t.Altura),
                                     x.TryGetProperty("tolerancia_cm", out var tol) && tol.ValueKind == JsonValueKind.Number ? tol.GetDouble() : t.ToleranciaCm);
            }
        string caminhoU = Path.Combine(LeitorVigas.PastaAddin, NomeMapaU);
        var mapaU = File.Exists(caminhoU) ? MapeamentoParametros.CarregarArquivo(caminhoU) : null;
        return new ConfigJ(mapa, t, obra, mapaL, mapaU);
    }

    public static bool EhVPJ(FamilyInstance fi, MapeamentoParametros mapa, string valorModelo = "J")
    {
        var modelo = mapa.Campo("viga", "modelo");
        return fi.Symbol?.FamilyName == mapa.FamiliaVPL
               && (modelo is null || string.Equals(RevitParametros.Texto(fi, modelo.Parametro, modelo.BuiltIn, modelo.Nivel).Trim(),
                                                   valorModelo, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>U1: viga U (família CASSOL-PREO-Viga-U, Modelo "U").</summary>
    public static bool EhVPU(FamilyInstance fi, MapeamentoParametros? mapaU) => mapaU is not null && EhVPJ(fi, mapaU, "U");

    public static ResultadoLeituraJ Ler(UIDocument uidoc, ConfigJ cfg, bool modeloInteiro = false)
    {
        var doc = uidoc.Document;
        var (vigas, origem) = Coletar(uidoc, cfg, modeloInteiro);
        if (vigas.Count == 0) return new ResultadoLeituraJ(Array.Empty<GrupoVigaJ>(), 0, origem, 0, Array.Empty<string>());
        var tercas = ColetarTercas(doc, cfg.Tercas);
        var pisos = LeitorPisos.Coletar(doc, cfg.MapaPisos);   // J2: mesmo LeitorPisos/DetectorPisos da L/T, sem alteração
        var lidas = vigas.Select(v => LerViga(v, cfg, tercas, pisos)).ToList();
        return new ResultadoLeituraJ(AgrupadorVigasJ.Agrupar(lidas, cfg.Obra), vigas.Count, origem, tercas.Count, Array.Empty<string>());
    }

    private static (List<FamilyInstance> Vigas, string Origem) Coletar(UIDocument uidoc, ConfigJ cfg, bool modeloInteiro)
    {
        var doc = uidoc.Document;
        bool EhViga(Element e) => e is FamilyInstance { Category.BuiltInCategory: BuiltInCategory.OST_StructuralFraming };
        var sel = uidoc.Selection.GetElementIds().Select(doc.GetElement).Where(e => e is not null && EhViga(e))
                       .Cast<FamilyInstance>().ToList();
        string origem = "seleção";
        if (sel.Count == 0)
        {
            var col = modeloInteiro ? new FilteredElementCollector(doc) : new FilteredElementCollector(doc, doc.ActiveView.Id);
            sel = col.OfCategory(BuiltInCategory.OST_StructuralFraming)
                      .WhereElementIsNotElementType().Where(EhViga).Cast<FamilyInstance>().ToList();
            origem = modeloInteiro ? "modelo inteiro" : "vista ativa";
        }
        return (sel.Where(v => EhVPJ(v, cfg.MapaJ) || EhVPU(v, cfg.MapaU)).ToList(), origem);
    }

    /// <summary>Terça W do modelo inteiro (cm): pontas do eixo, z do fundo, comprimento, largura, telha.</summary>
    private sealed record TercaModelo(long Id, XYZ A, XYZ B, double ZFundoCm, double? VaoCm, double? LarguraCm, string Telha);

    private static List<TercaModelo> ColetarTercas(Document doc, ConfigTercas t)
    {
        var l = new List<TercaModelo>();
        foreach (var fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming)
                               .WhereElementIsNotElementType().OfType<FamilyInstance>())
        {
            if (fi.Symbol?.FamilyName != t.Familia || fi.Location is not LocationCurve { Curve: { } c }) continue;
            var bb = fi.get_BoundingBox(null);
            if (bb is null) continue;
            l.Add(new TercaModelo(fi.Id.Value, Cm(c.GetEndPoint(0)), Cm(c.GetEndPoint(1)), RevitParametros.PesParaCm(bb.Min.Z),
                                  RevitParametros.Numero(fi, t.Comprimento), RevitParametros.Numero(fi, t.Largura, null, "tipo"),
                                  PadroesVPJ.TelhaDoTipo(fi.Symbol.Name)));
        }
        return l;
    }

    private static XYZ Cm(XYZ p) => new(RevitParametros.PesParaCm(p.X), RevitParametros.PesParaCm(p.Y), RevitParametros.PesParaCm(p.Z));

    private static VigaLidaJ LerViga(FamilyInstance viga, ConfigJ cfg, IReadOnlyList<TercaModelo> tercas, IReadOnlyList<PisoInfo> pisos)
    {
        bool ehU = EhVPU(viga, cfg.MapaU);
        var mapa = ehU ? cfg.MapaU! : cfg.MapaJ;
        double? N(string campo)
        {
            var i = mapa.Campo("viga", campo);
            return i is null ? null : RevitParametros.Numero(viga, i.Parametro, i.BuiltIn, i.Nivel);
        }
        string T(string campo)
        {
            var i = mapa.Campo("viga", campo);
            return i is null ? "" : RevitParametros.Texto(viga, i.Parametro, i.BuiltIn, i.Nivel).Trim();
        }
        double? bw = N("bw");
        var det = DetectorPisos.Detectar(viga, pisos, (bw ?? 40) / 2);   // J2: sonda logo além da face da calha
        if (ehU)
        {
            // U1: altura única (SEÇÃO-Altura) = lados menor e maior; canal em degrau → trapézio equivalente no Core.
            double? h = N("h"), prof = N("canal_prof");
            return new VigaLidaJ
            {
                Id = viga.Id.Value, Marca = T("marca_tipo"), NomeTipo = viga.Symbol?.Name ?? T("nome_tipo"), Familia = "U",
                Bw = bw, HMenor = h, HMaior = h, CanalTopo = N("canal_topo"), CanalFundo = N("canal_fundo"),
                LarguraMeio = N("canal_meio"), ProfBorda = N("canal_prof_borda"),
                AlturaFundo = h is double hh && prof is double pp ? hh - pp : null, ComprimentoCm = N("vao"),
                Tercas = TercasApoiadas(viga, bw ?? 40, tercas, cfg.Tercas.ToleranciaCm),
                LajeEsquerda = Laje(det.Esquerda.Piso), LajeDireita = Laje(det.Direita.Piso),
                StatusPisos = det.Status, MensagemPisos = det.Mensagem,
            };
        }
        return new VigaLidaJ
        {
            Id = viga.Id.Value, Marca = T("marca_tipo"), NomeTipo = viga.Symbol?.Name ?? T("nome_tipo"),
            Bw = bw, HMenor = N("h_menor"), HMaior = N("h_maior"), CanalTopo = N("canal_topo"), CanalFundo = N("canal_fundo"),
            AlturaFundo = N("altura_fundo"), ComprimentoCm = N("vao"),
            Tercas = TercasApoiadas(viga, bw ?? 40, tercas, cfg.Tercas.ToleranciaCm),
            LajeEsquerda = Laje(det.Esquerda.Piso), LajeDireita = Laje(det.Direita.Piso),
            StatusPisos = det.Status, MensagemPisos = det.Mensagem,
        };
    }

    private static LajeLida? Laje(PisoInfo? p) => p is null ? null : new LajeLida
    {
        Id = p.Piso.Id.Value, Marca = p.Marca, Modelo = p.Modelo, VaoLajeCm = p.VaoLajeCm,
        SobrecargaTotal = p.SobrecargaTotal, CapaCm = p.CapaCm, EstruturaCm = p.EstruturaCm,
    };

    /// <summary>W com uma ponta sobre o eixo da calha e o fundo no topo da calha (RCL3).</summary>
    private static List<TercaLida> TercasApoiadas(FamilyInstance viga, double bw, IReadOnlyList<TercaModelo> tercas, double tol)
    {
        var r = new List<TercaLida>();
        if (viga.Location is not LocationCurve { Curve: { } c } || viga.get_BoundingBox(null) is not { } bb) return r;
        XYZ a = Cm(c.GetEndPoint(0)), b = Cm(c.GetEndPoint(1));
        double dx = b.X - a.X, dy = b.Y - a.Y, comp = Math.Sqrt(dx * dx + dy * dy);
        if (comp < 1) return r;
        double ux = dx / comp, uy = dy / comp;
        double zTopo = RevitParametros.PesParaCm(bb.Max.Z);
        foreach (var w in tercas)
        {
            foreach (var (p, outra) in new[] { (w.A, w.B), (w.B, w.A) })
            {
                // W inclinada: fundo na ponta = fundo mais baixo + desnível do eixo (como ApoiosTelhaW.Detectar)
                if (Math.Abs(w.ZFundoCm + (p.Z - Math.Min(w.A.Z, w.B.Z)) - zTopo) > tol) continue;
                double px = p.X - a.X, py = p.Y - a.Y;
                double s = px * ux + py * uy;                 // ao longo do eixo
                double d = Math.Abs(px * uy - py * ux);       // distância ao eixo
                if (s < -tol || s > comp + tol || d > bw / 2 + tol) continue;
                double lado = (outra.X - a.X) * uy - (outra.Y - a.Y) * ux;   // sinal: lado do eixo
                r.Add(new TercaLida
                {
                    Id = w.Id, Telha = w.Telha, VaoCm = w.VaoCm, LarguraCm = w.LarguraCm, Lado = lado >= 0 ? 1 : -1, PosicaoCm = s,
                });
                break;
            }
        }
        return r;
    }
}
