using System.Globalization;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Revit.LajeAlveolar;

/// <summary>Um piso LP lido do modelo, com o vão medido na geometria.</summary>
public sealed class PisoLP
{
    public required long Id { get; init; }
    public required long TipoId { get; init; }
    public required string Tipo { get; init; }
    public int? NCabosAtual { get; init; }                // LAJE-Número de Cabos
    public double? DiametroAtualMm { get; init; }         // LAJE-Diâmetro dos Cabos
    public int? NAlveolosAtual { get; init; }             // ALVEOLO-Quantidade Preenchida
    public double? CompAlveolosAtualCm { get; init; }     // ALVEOLO-Comprimento Preenchido (cm, cada apoio)
    public double? TipoAlveolosAtualCm { get; init; }     // ALVEOLO-Tipo de Alveolo Preenchido (= espessura da LP)
    public double? TaxaCaAtual { get; init; }             // TAXA-CA (kg/m², continuidade — JC5)
    public required string Marca { get; init; }
    public required string Lp { get; init; }              // Modelo normalizado (LP26,5)
    public double? Sc { get; init; }                      // LAJE-Sobrecarga (kgf/m²)
    public double? VaoParametroCm { get; init; }          // LAJE-Vão (cm)
    public double? CapaCm { get; init; }                  // camada de capeamento
    public double? EstruturaCm { get; init; }             // camada estrutural (LP)
    public double AreaM2 { get; init; }
    public double CorteZCm { get; init; }                 // altura do corte das vigas (meio da LP)
    public required MedicaoVao Medicao { get; init; }
    /// <summary>Id → nome do tipo das vigas que cortam a laje (para o relatório).</summary>
    public IReadOnlyDictionary<long, string> NomesVigas { get; init; } = new Dictionary<long, string>();
    public List<string> Avisos { get; } = new();

    /// <summary>Par de tipos de viga mais comum nas pontas dos trechos de um comprimento (cm, arredondado).</summary>
    public string VigasDoComprimento(double cm)
    {
        string N(long id) => NomesVigas.TryGetValue(id, out var n) ? n : id.ToString();
        var pares = Medicao.Trechos.Where(t => Math.Round(t.Comprimento, MidpointRounding.AwayFromZero) == cm)
            .Select(t => string.CompareOrdinal(N(t.VigaInicio), N(t.VigaFim)) <= 0 ? $"{N(t.VigaInicio)} | {N(t.VigaFim)}" : $"{N(t.VigaFim)} | {N(t.VigaInicio)}")
            .GroupBy(x => x).OrderByDescending(g => g.Count()).Take(2).Select(g => $"{g.Key} ×{g.Count()}");
        return string.Join("; ", pares);
    }

    /// <summary>Alerta do vão fora do padrão (2026-12-10): onde está o trecho máximo e entre quais vigas.</summary>
    public string DescreverForaDoPadrao()
    {
        var md = Medicao; var t = md.TrechoMaximo!;
        string N(long id) => (NomesVigas.TryGetValue(id, out var n) ? n : "?") + $" (id {id})";
        string onde = t.Meio is P2 m ? $", perto de x = {m.X / 100:0.00} m, y = {m.Y / 100:0.00} m (coord. internas)" : "";
        return $"piso {Id}: vão máximo {Math.Round(t.Comprimento)} cm entre {N(t.VigaInicio)} e {N(t.VigaFim)}{onde}, só numa faixa de " +
               $"≈ {Math.Round(md.LarguraForaDoPadraoCm)} cm — o vão predominante é {Math.Round(md.VaoPredominanteCm ?? 0)} cm. " +
               "Provável viga de apoio faltando no modelo: corrija o modelo ou digite o vão na janela.";
    }
}

/// <summary>Marca de tipo de laje: pisos + resultado do otimizador (null = não dimensionável).</summary>
public sealed class MarcaLP
{
    public required string Marca { get; init; }
    public required List<PisoLP> Pisos { get; init; }
    public ResultadoMarcaLP? Resultado { get; init; }
    public List<string> Avisos { get; } = new();
}

/// <summary>
/// J7a (docs/12-plano-lajes.md) — leitura das lajes LP no Revit. Só leitura.
/// Laje = Piso cujo tipo tem Modelo LPxx e LAJE-Sobrecarga com valor (RJ1). Vão de cálculo = maior comprimento de peça
/// entre vigas na altura da laje (RJ2): contorno do piso (sketch) + vigas (Quadro estrutural) cortadas por uma fatia
/// horizontal no meio da espessura da LP → VaoGeometrico (Core). Arquivo próprio: não usa nada da leitura das vigas.
/// </summary>
public static class LeitorLajes
{
    public const string PSobrecarga = "LAJE-Sobrecarga";
    public const string PVao = "LAJE-Vão";
    public const string PNumeroCabos = "LAJE-Número de Cabos";
    public const string PDiametroCabos = "LAJE-Diâmetro dos Cabos";
    public const string PAlvQuantidade = "ALVEOLO-Quantidade Preenchida";
    public const string PAlvComprimento = "ALVEOLO-Comprimento Preenchido";
    public const string PAlvTipo = "ALVEOLO-Tipo de Alveolo Preenchido";
    public const string PTaxaCa = "TAXA-CA";

    /// <summary>Número sem unidade (Double/Inteiro/Texto "0,71").</summary>
    public static double? Numero(Parameter? p)
    {
        if (p is null || !p.HasValue) return null;
        return p.StorageType switch
        {
            StorageType.Double => p.AsDouble(),
            StorageType.Integer => p.AsInteger(),
            StorageType.String => double.TryParse((p.AsString() ?? "").Replace(',', '.'), System.Globalization.NumberStyles.Float,
                                                  System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : null,
            _ => null,
        };
    }
    private const double Cm = 30.48;                      // pés → cm
    private const double EspFatiaCm = 1.0;                // espessura da fatia de corte das vigas

    public static List<MarcaLP> Ler(Document doc, ICollection<ElementId>? selecao = null)
    {
        var pisos = new List<PisoLP>();
        var col = new FilteredElementCollector(doc).OfClass(typeof(Floor)).WhereElementIsNotElementType().Cast<Floor>();
        if (selecao is { Count: > 0 }) col = col.Where(f => selecao.Contains(f.Id));
        foreach (var f in col)
        {
            if (doc.GetElement(f.GetTypeId()) is not FloorType ft) continue;
            string lp = MotorLP.NormalizarLp(ft.get_Parameter(BuiltInParameter.ALL_MODEL_MODEL)?.AsString());
            if (!MotorLP.Tabelas.ContainsKey(lp)) continue;
            var psc = ft.LookupParameter(PSobrecarga);
            if (psc is null || !psc.HasValue) continue;                     // in loco / terreno (como o Renumerar, D6)
            pisos.Add(LerPiso(doc, f, ft, lp));
        }

        var marcas = new List<MarcaLP>();
        foreach (var g in pisos.GroupBy(p => p.Marca).OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var lista = g.ToList();
            var avisos = new List<string>();
            ResultadoMarcaLP? res = null;
            if (g.Key.Length == 0) avisos.Add("tipo sem Marca de tipo");
            var tipos = lista.Select(p => (p.Lp, p.Sc, p.CapaCm)).Distinct().ToList();
            if (tipos.Count > 1) avisos.Add("pisos da mesma marca com LP/sobrecarga/capa diferentes — vale o 1º; conferir a marca");
            var vaos = lista.Where(p => p.Medicao.VaoCm is not null).Select(p => p.Medicao.VaoCm!.Value / 100).ToList();
            var p0 = lista[0];
            foreach (var pf in lista.Where(p => p.Medicao.VaoForaDoPadrao && p.Medicao.TrechoMaximo is not null))
                avisos.Add(pf.DescreverForaDoPadrao());
            if (vaos.Count == 0) avisos.Add("nenhum vão medido (sem vigas de apoio na altura da laje)");
            else if (p0.Sc is null || p0.CapaCm is null) avisos.Add("sobrecarga ou capa não lidas");
            else res = OtimizadorLP.DimensionarMarca(g.Key, p0.Lp, p0.Sc.Value, p0.CapaCm.Value, vaos,
                                                       autoContinuidade: true);
            var m = new MarcaLP { Marca = g.Key, Pisos = lista, Resultado = res };
            m.Avisos.AddRange(avisos);
            marcas.Add(m);
        }
        return marcas;
    }

    private static double? Valor(Parameter? p, ForgeTypeId unidade)
    {
        if (p is null || !p.HasValue || p.StorageType != StorageType.Double) return null;
        try { return UnitUtils.ConvertFromInternalUnits(p.AsDouble(), unidade); }
        catch (Exception) { return null; }
    }

    /// <summary>Inteiro de um parâmetro de qualquer tipo de armazenamento (JA5 — o armazenamento dos ALVEOLO-* não foi conferido).</summary>
    public static int? Inteiro(Parameter? p)
    {
        if (p is null || !p.HasValue) return null;
        return p.StorageType switch
        {
            StorageType.Integer => p.AsInteger(),
            StorageType.Double => (int)Math.Round(p.AsDouble()),
            StorageType.String => int.TryParse(p.AsString()?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var i) ? i : null,
            _ => null,
        };
    }

    /// <summary>Medida em cm (ALVEOLO-Comprimento/Tipo — família, usuário 2026-12-08): parâmetro de Comprimento (unidade interna
    /// convertida), Número/Inteiro/Texto já em cm.</summary>
    public static double? MedidaCm(Parameter? p)
    {
        if (p is null || !p.HasValue) return null;
        switch (p.StorageType)
        {
            case StorageType.Double:
                return p.Definition.GetDataType() == SpecTypeId.Length
                    ? UnitUtils.ConvertFromInternalUnits(p.AsDouble(), UnitTypeId.Centimeters) : p.AsDouble();
            case StorageType.Integer: return p.AsInteger();
            case StorageType.String:
                return double.TryParse(p.AsString()?.Trim().Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d : null;
            default: return null;
        }
    }

    /// <summary>Capa = camada "Concreto, Capeamento*" ou função Substrato; estrutura = função Estrutura (cm).</summary>
    public static (double? Capa, double? Estrutura) Camadas(Document doc, FloorType ft)
    {
        var cs = ft.GetCompoundStructure();
        if (cs is null) return (null, null);
        double? capa = null, estr = null;
        foreach (var c in cs.GetLayers())
        {
            double cm = c.Width * Cm;
            string mat = (doc.GetElement(c.MaterialId) as Material)?.Name ?? "";
            if (mat.StartsWith("Concreto, Capeamento", StringComparison.OrdinalIgnoreCase) || c.Function == MaterialFunctionAssignment.Substrate)
                capa = (capa ?? 0) + cm;
            else if (c.Function == MaterialFunctionAssignment.Structure)
                estr = (estr ?? 0) + cm;
        }
        return (capa, estr);
    }

    private static PisoLP LerPiso(Document doc, Floor f, FloorType ft, string lp)
    {
        var avisos = new List<string>();
        var (capa, estr) = Camadas(doc, ft);
        var bb = f.get_BoundingBox(null);
        double espLp = estr ?? double.Parse(lp[2..].Replace(',', '.'), CultureInfo.InvariantCulture);
        if (estr is null) avisos.Add("camada estrutural não encontrada — corte pela espessura nominal da LP");
        double zCorteFt = bb.Min.Z + espLp / 2 / Cm;            // meio da LP (a capa fica por cima)

        var nomes = new Dictionary<long, string>();
        MedicaoVao med;
        double espTotalCm = (capa ?? 0) + espLp, alturaCaixaCm = (bb.Max.Z - bb.Min.Z) * Cm;
        if (alturaCaixaCm > espTotalCm + 2)
            med = VaoGeometrico.SemMedicao($"piso inclinado ou com desnível (altura {alturaCaixaCm:0.#} cm > espessura {espTotalCm:0.#} cm) — vão não medido");
        else
        {
            var contorno = Contorno(doc, f);
            if (contorno.Count == 0) avisos.Add("contorno do piso não lido");
            var (pegadas, falhas) = Pegadas(doc, bb, zCorteFt);
            if (falhas > 0) avisos.Add($"{falhas} viga(s) não puderam ser cortadas na altura da laje (geometria) — ignoradas");
            foreach (var pg in pegadas)
                if (doc.GetElement(new ElementId(pg.Id)) is { } ev) nomes[pg.Id] = ev.Name;
            med = VaoGeometrico.Medir(contorno, pegadas);
        }

        var p = new PisoLP
        {
            Id = f.Id.Value, TipoId = ft.Id.Value, Tipo = ft.Name,
            NCabosAtual = ft.LookupParameter(PNumeroCabos) is { HasValue: true, StorageType: StorageType.Integer } pn ? pn.AsInteger() : null,
            DiametroAtualMm = Valor(ft.LookupParameter(PDiametroCabos), UnitTypeId.Millimeters), Marca = ft.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_MARK)?.AsString()?.Trim() ?? "",
            NAlveolosAtual = Inteiro(ft.LookupParameter(PAlvQuantidade)), CompAlveolosAtualCm = MedidaCm(ft.LookupParameter(PAlvComprimento)),
            TipoAlveolosAtualCm = MedidaCm(ft.LookupParameter(PAlvTipo)),
            TaxaCaAtual = Numero(ft.LookupParameter(PTaxaCa)) ?? Numero(f.LookupParameter(PTaxaCa)),
            Lp = lp, Sc = Valor(ft.LookupParameter(PSobrecarga), UnitTypeId.KilogramsForcePerSquareMeter),
            VaoParametroCm = Valor(ft.LookupParameter(PVao), UnitTypeId.Centimeters), CapaCm = capa, EstruturaCm = estr,
            AreaM2 = UnitUtils.ConvertFromInternalUnits(f.get_Parameter(BuiltInParameter.HOST_AREA_COMPUTED)?.AsDouble() ?? 0, UnitTypeId.SquareMeters),
            CorteZCm = zCorteFt * Cm, Medicao = med, NomesVigas = nomes,
        };
        p.Avisos.AddRange(avisos);
        if (med.VaoCm is double v && p.VaoParametroCm is double vp && Math.Abs(v - vp) > 1)
            p.Avisos.Add($"vão medido {v:0.#} cm ≠ LAJE-Vão {vp:0.#} cm");
        return p;
    }

    /// <summary>Contorno do piso em planta (cm): laços do sketch (externo + furos), curvas tesseladas.</summary>
    private static List<IReadOnlyList<P2>> Contorno(Document doc, Floor f)
    {
        var r = new List<IReadOnlyList<P2>>();
        if (doc.GetElement(f.SketchId) is not Sketch sk) return r;
        foreach (CurveArray arr in sk.Profile)
        {
            var pts = new List<P2>();
            foreach (Curve c in arr)
            {
                var t = c.Tessellate();
                for (int i = 0; i < t.Count - 1; i++) pts.Add(new P2(t[i].X * Cm, t[i].Y * Cm));
            }
            if (pts.Count >= 3) r.Add(pts);
        }
        return r;
    }

    /// <summary>Vigas (Quadro estrutural) que cortam a altura zCorte dentro da caixa do piso → pegadas em planta (cm).</summary>
    private static (List<PegadaViga> Pegadas, int Falhas) Pegadas(Document doc, BoundingBoxXYZ bbPiso, double zCorteFt)
    {
        double meia = EspFatiaCm / 2 / Cm;
        var caixa = new Outline(new XYZ(bbPiso.Min.X, bbPiso.Min.Y, zCorteFt - meia), new XYZ(bbPiso.Max.X, bbPiso.Max.Y, zCorteFt + meia));
        var vigas = new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralFraming).WhereElementIsNotElementType()
            .WherePasses(new BoundingBoxIntersectsFilter(caixa)).ToElements();
        var r = new List<PegadaViga>();
        int falhas = 0;
        var opt = new Options { DetailLevel = ViewDetailLevel.Fine, ComputeReferences = false, IncludeNonVisibleObjects = false };
        foreach (var v in vigas)
        {
            var bb = v.get_BoundingBox(null);
            if (bb is null) continue;
            var pols = new List<IReadOnlyList<P2>>();
            bool falhou = false;
            foreach (var s in Solidos(v.get_Geometry(opt)))
            {
                try { pols.AddRange(Fatia(s, bb, zCorteFt, meia)); }
                catch (Exception) { falhou = true; }
            }
            if (pols.Count > 0) r.Add(new PegadaViga(v.Id.Value, pols));
            else if (falhou) falhas++;
        }
        return (r, falhas);
    }

    private static IEnumerable<Solid> Solidos(GeometryElement? ge)
    {
        if (ge is null) yield break;
        foreach (var o in ge)
        {
            if (o is Solid s && s.Volume > 1e-9) yield return s;
            else if (o is GeometryInstance gi)
                foreach (var s2 in Solidos(gi.GetInstanceGeometry())) yield return s2;
        }
    }

    /// <summary>Sólido ∩ fatia horizontal [z−meia, z+meia] → laços da face de baixo da interseção (cm).</summary>
    private static IEnumerable<IReadOnlyList<P2>> Fatia(Solid s, BoundingBoxXYZ bb, double z, double meia)
    {
        double f = 1.0 / Cm;                                  // folga de 1 cm em planta
        var a = new XYZ(bb.Min.X - f, bb.Min.Y - f, z - meia);
        var b = new XYZ(bb.Max.X + f, bb.Min.Y - f, z - meia);
        var c = new XYZ(bb.Max.X + f, bb.Max.Y + f, z - meia);
        var d = new XYZ(bb.Min.X - f, bb.Max.Y + f, z - meia);
        var laco = CurveLoop.Create(new List<Curve> { Line.CreateBound(a, b), Line.CreateBound(b, c), Line.CreateBound(c, d), Line.CreateBound(d, a) });
        var caixa = GeometryCreationUtilities.CreateExtrusionGeometry(new[] { laco }, XYZ.BasisZ, 2 * meia);
        var inter = BooleanOperationsUtils.ExecuteBooleanOperation(s, caixa, BooleanOperationsType.Intersect);
        if (inter is null || inter.Volume <= 1e-9) yield break;
        foreach (Face face in inter.Faces)
        {
            if (face is not PlanarFace pf || pf.FaceNormal.Z > -0.99) continue;
            foreach (var cl in pf.GetEdgesAsCurveLoops())
            {
                var pts = new List<P2>();
                foreach (var cv in cl)
                {
                    var t = cv.Tessellate();
                    for (int i = 0; i < t.Count - 1; i++) pts.Add(new P2(t[i].X * Cm, t[i].Y * Cm));
                }
                if (pts.Count >= 3) yield return pts;
            }
        }
    }
}
