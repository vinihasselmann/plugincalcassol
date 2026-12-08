using System.Globalization;
using System.IO;
using System.Text;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.LajeAlveolar;

namespace Cassol.Dimensionamento.Revit.LajeAlveolar;

public sealed record ResultadoGravacaoLajes(bool Ok, int Tipos, string Log, string Erro = "");

/// <summary>Uma linha do log (marca dimensionada, gravada ou não).</summary>
public sealed record LinhaLogLaje(string Marca, string Lp, double Sc, double Capa, double VaoCm, string Resultado, string Sugestao,
                                  bool TrocaAceita, string Gravado, bool AlveolosAceitos = false);

/// <summary>
/// J7b — grava nos TIPOS de piso: LAJE-Número de Cabos, LAJE-Diâmetro dos Cabos, (se pedido) LAJE-Vão e (JA5) ALVEOLO-*, numa
/// TransactionGroup "Cassol - Dimensionar lajes" (um Ctrl+Z desfaz tudo). Log "… Cassol lajes.csv" ao lado do .rvt.
/// </summary>
public static class GravadorLajes
{
    public const string NomeGrupo = "Cassol - Dimensionar lajes";
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    public static string CaminhoLog(Document doc)
    {
        string pasta = string.IsNullOrEmpty(doc.PathName) ? Path.GetTempPath() : Path.GetDirectoryName(doc.PathName)!;
        string nome = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileNameWithoutExtension(doc.PathName);
        return Path.Combine(pasta, $"{nome} - Cassol lajes.csv");
    }

    private static void Definir(Element tipo, string nome, Action<Parameter> set)
    {
        var p = tipo.LookupParameter(nome) ?? throw new InvalidOperationException($"{tipo.Name}: sem o parâmetro {nome}");
        if (p.IsReadOnly) throw new InvalidOperationException($"{tipo.Name}: {nome} é somente leitura");
        set(p);
    }

    /// <summary>J17 — altera o próprio tipo: espessura da (única) camada Estrutura = LP nova; parâmetro Modelo = LP nova.
    /// O nome do tipo fica desatualizado (o Renumerar refaz); o assento das vigas não é alterado (só aviso).</summary>
    private static void TrocarLp(FloorType ft, string lp, double espCm)
    {
        var cs = ft.GetCompoundStructure() ?? throw new InvalidOperationException($"{ft.Name}: tipo sem camadas");
        var camadas = cs.GetLayers();
        var idx = Enumerable.Range(0, camadas.Count).Where(i => camadas[i].Function == MaterialFunctionAssignment.Structure).ToList();
        if (idx.Count != 1) throw new InvalidOperationException($"{ft.Name}: esperada 1 camada Estrutura, há {idx.Count}");
        cs.SetLayerWidth(idx[0], espCm / 30.48);
        ft.SetCompoundStructure(cs);
        var pm = ft.get_Parameter(BuiltInParameter.ALL_MODEL_MODEL) ?? throw new InvalidOperationException($"{ft.Name}: sem o parâmetro Modelo");
        pm.Set(lp);
    }

    /// <summary>JA5 (RA5) — ALVEOLO-Quantidade (nº), ALVEOLO-Comprimento (cm) e ALVEOLO-Tipo (= espessura da LP, cm), como na
    /// família (usuário, 2026-12-08). O armazenamento não foi conferido: aceita Comprimento (convertido de cm)/Número/Inteiro/Texto.</summary>
    private static void GravarAlveolos(Element tipo, int n, double compCm, double tipoCm)
    {
        void Medida(Parameter p, double cm)
        {
            if (p.StorageType == StorageType.Double)
                p.Set(p.Definition.GetDataType() == SpecTypeId.Length ? UnitUtils.ConvertToInternalUnits(cm, UnitTypeId.Centimeters) : cm);
            else if (p.StorageType == StorageType.Integer) p.Set((int)Math.Round(cm));
            else p.Set(cm.ToString("0.##", Inv).Replace('.', ','));
        }
        Definir(tipo, LeitorLajes.PAlvQuantidade, p =>
        {
            if (p.StorageType == StorageType.Integer) p.Set(n);
            else if (p.StorageType == StorageType.Double) p.Set((double)n);
            else p.Set(n.ToString(Inv));
        });
        Definir(tipo, LeitorLajes.PAlvComprimento, p => Medida(p, compCm));
        Definir(tipo, LeitorLajes.PAlvTipo, p => Medida(p, tipoCm));
    }

    /// <summary>JC5 (usuário 2026-12-08) — TAXA-CA (kg/m², número sem unidade) da continuidade: no tipo; se o tipo não tem o
    /// parâmetro, em cada piso da marca (parâmetro de instância).</summary>
    private static void GravarTaxaCa(Document doc, Element tipo, IEnumerable<long> pisos, double taxa)
    {
        void Set(Parameter p)
        {
            if (p.IsReadOnly) throw new InvalidOperationException($"{LeitorLajes.PTaxaCa} é somente leitura");
            if (p.StorageType == StorageType.Double) p.Set(taxa);
            else if (p.StorageType == StorageType.Integer) p.Set((int)Math.Round(taxa));
            else p.Set(taxa.ToString("0.##", Inv).Replace('.', ','));
        }
        if (tipo.LookupParameter(LeitorLajes.PTaxaCa) is { } pt) { Set(pt); return; }
        bool algum = false;
        foreach (var id in pisos)
            if (doc.GetElement(new ElementId(id))?.LookupParameter(LeitorLajes.PTaxaCa) is { } pi) { Set(pi); algum = true; }
        if (!algum) throw new InvalidOperationException($"{tipo.Name}: sem o parâmetro {LeitorLajes.PTaxaCa} (nem no tipo, nem nos pisos)");
    }

    /// <summary>JA5 (usuário, 2026-12-08) — tipo de piso que recebe a gravação. NomeDestino nulo = o próprio tipo. Senão: tipo com
    /// esse nome, se existir; na volta para "sem alvéolos", qualquer tipo da mesma marca e mesma LP sem alvéolos preenchidos
    /// (ex.: o tipo original); se nenhum existir, duplica o tipo atual com o nome de destino. O tipo antigo fica no modelo.</summary>
    private static FloorType Destino(Document doc, GravacaoTipoLP g, FloorType origem)
    {
        if (g.NomeDestino is not string nome || nome == origem.Name) return origem;
        var tipos = new FilteredElementCollector(doc).OfClass(typeof(FloorType)).Cast<FloorType>().ToList();
        if (tipos.FirstOrDefault(t => t.Name == nome) is { } porNome) return porNome;
        if (g.VoltarSemAlveolos)
        {
            string lpAlvo = MotorLP.NormalizarLp(g.LpNova ?? g.LpAntes);
            var semAlv = tipos.FirstOrDefault(t => t.Id != origem.Id
                && (t.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_MARK)?.AsString()?.Trim() ?? "") == g.Marca
                && (LeitorLajes.Inteiro(t.LookupParameter(LeitorLajes.PAlvQuantidade)) ?? 0) == 0
                && (g.LpNova is not null || MotorLP.NormalizarLp(t.get_Parameter(BuiltInParameter.ALL_MODEL_MODEL)?.AsString()) == lpAlvo));
            if (semAlv is not null) return semAlv;
        }
        return origem.Duplicate(nome) as FloorType ?? throw new InvalidOperationException($"{origem.Name}: não foi possível duplicar como {nome}");
    }

    public static ResultadoGravacaoLajes Gravar(Document doc, IReadOnlyList<GravacaoTipoLP> plano, IReadOnlyList<LinhaLogLaje> log)
    {
        int n = 0;
        using var tg = new TransactionGroup(doc, NomeGrupo);
        tg.Start();
        try
        {
            using (var t = new Transaction(doc, "Cassol - Lajes (cabos)"))
            {
                t.Start();
                foreach (var g in plano.Where(g => g.Muda))
                {
                    var origem = doc.GetElement(new ElementId(g.TipoId)) as FloorType ?? throw new InvalidOperationException($"tipo {g.Tipo} não encontrado");
                    var tipo = Destino(doc, g, origem);                                                        // JA5
                    Definir(tipo, LeitorLajes.PNumeroCabos, p =>
                    {
                        if (p.StorageType == StorageType.Integer) p.Set(g.NCabos);
                        else if (p.StorageType == StorageType.Double) p.Set((double)g.NCabos);
                        else p.Set(g.NCabos.ToString(Inv));
                    });
                    Definir(tipo, LeitorLajes.PDiametroCabos, p =>
                    {
                        if (p.StorageType == StorageType.Double) p.Set(UnitUtils.ConvertToInternalUnits(g.DiametroMm, UnitTypeId.Millimeters));
                        else p.Set(g.DiametroMm.ToString("0.0", Inv));
                    });
                    if (g.VaoCm is double v)
                        Definir(tipo, LeitorLajes.PVao, p => p.Set(UnitUtils.ConvertToInternalUnits(v, UnitTypeId.Centimeters)));
                    if (g.Sc is double sc && (g.ScAntes is not double sa || Math.Abs(sc - sa) > 1e-6))       // J19
                        Definir(tipo, LeitorLajes.PSobrecarga, p => p.Set(UnitUtils.ConvertToInternalUnits(sc, UnitTypeId.KilogramsForcePerSquareMeter)));
                    if (g.LpNova is string lp && g.EspessuraNovaCm is double esp)                              // J17
                        TrocarLp((FloorType)tipo, lp, esp);
                    if (g.ComAlveolos)                                                                         // JA5 (RA5)
                        GravarAlveolos(tipo, g.NAlveolos!.Value, g.CompAlveolosCm!.Value, g.TipoAlveolosCm!.Value);
                    else if (g.VoltarSemAlveolos)
                        GravarAlveolos(tipo, 0, 0, 0);
                    if (g.MudaTaxaCa)                                                                          // JC5 (RC4)
                        GravarTaxaCa(doc, tipo, g.Pisos ?? Array.Empty<long>(), g.TaxaCa!.Value);
                    if (tipo.Id != origem.Id)
                        foreach (var id in g.Pisos ?? Array.Empty<long>())
                            if (doc.GetElement(new ElementId(id)) is Floor f && f.GetTypeId() != tipo.Id) f.ChangeTypeId(tipo.Id);
                    n++;
                }
                if (t.Commit() != TransactionStatus.Committed) throw new InvalidOperationException("o Revit não aceitou as alterações");
            }
            tg.Assimilate();
        }
        catch (Exception ex)
        {
            if (tg.HasStarted()) tg.RollBack();
            return new ResultadoGravacaoLajes(false, 0, "", ex.Message);
        }

        string caminho = CaminhoLog(doc);
        try
        {
            bool novo = !File.Exists(caminho);
            var sb = new StringBuilder();
            if (novo) sb.AppendLine("data;marca;lp;sc;capa;vao_cm;resultado;sugestao;troca_lp_aceita;gravado;alveolos_aceitos");
            string agora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", Inv);
            foreach (var l in log)
                sb.AppendLine(string.Join(";", agora, Csv(l.Marca), l.Lp, l.Sc.ToString(Inv), l.Capa.ToString(Inv), l.VaoCm.ToString("0.#", Inv),
                                          Csv(l.Resultado), Csv(l.Sugestao), l.TrocaAceita ? "sim" : "não", Csv(l.Gravado),
                                          l.AlveolosAceitos ? "sim" : "não"));
            File.AppendAllText(caminho, sb.ToString(), new UTF8Encoding(novo));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { caminho = ""; }
        return new ResultadoGravacaoLajes(true, n, caminho);
    }

    private static string Csv(string s) => s.IndexOfAny(new[] { ';', '"', '\n' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
}
