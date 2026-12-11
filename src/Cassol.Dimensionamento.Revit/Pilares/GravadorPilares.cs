using System.IO;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Pilares.Escrita;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.Pilares;

/// <summary>Resumo do que foi gravado nos pilares.</summary>
public sealed record ResultadoGravacaoPilares(bool Ok, int Tipos, int TiposCriados, int InstanciasTrocadas, string Log,
                                              IReadOnlyList<string> Avisos, string Erro = "");

/// <summary>
/// PI6c (docs/21) — grava o plano dos pilares numa TransactionGroup "Cassol - Dimensionamento de pilares" (Ctrl+Z desfaz tudo):
/// TAXA-CA no tipo; seção nova → tipo "R-{Largura}x{Altura}cm[ Ø{d}mm]-{marca}" (duplicado do atual ou reaproveitado) com
/// SEÇÃO-Largura/SEÇÃO-Altura/Marca de tipo, e só os pilares do pórtico trocam de tipo. Qualquer erro desfaz tudo.
/// Log CSV ao lado do .rvt ("… - Cassol pilares.csv").
/// </summary>
public static class GravadorPilares
{
    public const string NomeGrupo = "Cassol - Dimensionamento de pilares";
    private const string PLargura = "SEÇÃO-Largura", PAltura = "SEÇÃO-Altura", PTaxa = "TAXA-CA";

    /// <summary>Estado dos tipos dos pilares Cassol no modelo (nº de instâncias e TAXA-CA), por "família|tipo".</summary>
    public static Dictionary<string, TipoPilarModelo> TiposModelo(Document doc)
    {
        var cont = new Dictionary<long, int>();
        foreach (var fi in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralColumns)
                     .WhereElementIsNotElementType().OfType<FamilyInstance>())
            if (fi.Symbol is { } s) cont[s.Id.Value] = cont.GetValueOrDefault(s.Id.Value) + 1;
        var r = new Dictionary<string, TipoPilarModelo>();
        foreach (var s in new FilteredElementCollector(doc).OfCategory(BuiltInCategory.OST_StructuralColumns)
                     .WhereElementIsElementType().OfType<FamilySymbol>())
        {
            if (!s.FamilyName.StartsWith(LeitorPilares.PrefixoPilares, StringComparison.Ordinal)) continue;
            r[PlanoGravacaoPilares.Chave(s.FamilyName, s.Name)] = new TipoPilarModelo(cont.GetValueOrDefault(s.Id.Value), LerTaxa(s));
        }
        return r;
    }

    public static string CaminhoLog(Document doc)
    {
        string pasta = string.IsNullOrEmpty(doc.PathName) ? Path.GetTempPath() : Path.GetDirectoryName(doc.PathName)!;
        string nome = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileNameWithoutExtension(doc.PathName);
        return Path.Combine(pasta, $"{nome} - Cassol pilares.csv");
    }

    public static ResultadoGravacaoPilares Gravar(Document doc, PlanoPilares plano, string portico)
    {
        var avisos = new List<string>();
        var linhasLog = new List<string>();
        int criados = 0, trocadas = 0;
        var agora = DateTime.Now;

        using var tg = new TransactionGroup(doc, NomeGrupo);
        tg.Start();
        try
        {
            foreach (var a in plano.Alteracoes)
            {
                string rot = $"{a.Marca} ({a.TipoDestino})";
                using var t = new Transaction(doc, $"Cassol - pilar {a.TipoDestino}");
                var coletor = new ColetorAvisos(rot);
                t.SetFailureHandlingOptions(t.GetFailureHandlingOptions().SetFailuresPreprocessor(coletor));
                t.Start();

                var inst = a.Instancias.Select(id => doc.GetElement(new ElementId(id)) as FamilyInstance)
                                       .Where(f => f is not null).Cast<FamilyInstance>().ToList();
                if (inst.Count < a.Instancias.Count)
                    avisos.Add($"{rot}: {a.Instancias.Count - inst.Count} pilar(es) não encontrados no modelo (apagados?)");
                if (inst.Count == 0) throw new InvalidOperationException($"{rot}: nenhum pilar encontrado no modelo");

                var atual = inst[0].Symbol;
                FamilySymbol destino = atual;
                bool criado = false;
                if (a.TrocaSecao)
                {
                    var alvo = atual.Family.GetFamilySymbolIds().Select(doc.GetElement).OfType<FamilySymbol>()
                                       .FirstOrDefault(s => s.Name == a.TipoDestino);
                    if (alvo is null)
                    {
                        alvo = (FamilySymbol)atual.Duplicate(a.TipoDestino);
                        criado = true;
                        criados++;
                    }
                    DefinirCm(alvo, PLargura, a.LarguraCm, rot);
                    DefinirCm(alvo, PAltura, a.AlturaCm, rot);
                    var marca = alvo.get_Parameter(BuiltInParameter.ALL_MODEL_TYPE_MARK);
                    if (marca is { IsReadOnly: false } && !string.IsNullOrWhiteSpace(a.Marca) && marca.AsString() != a.Marca) marca.Set(a.Marca);
                    if (!alvo.IsActive) alvo.Activate();
                    foreach (var fi in inst.Where(fi => fi.Symbol.Id != alvo.Id)) { fi.Symbol = alvo; trocadas++; }
                    destino = alvo;
                }
                else if (inst.Any(fi => fi.Symbol.Id != atual.Id))
                    avisos.Add($"{rot}: pilares do grupo em tipos diferentes — TAXA-CA gravada em {atual.Name}");

                DefinirTaxa(destino, a.TaxaCA, rot);

                if (t.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException($"{rot}: o Revit não aceitou as alterações ({string.Join("; ", coletor.Erros)})");
                avisos.AddRange(coletor.Avisos);
                linhasLog.Add(PlanoGravacaoPilares.LinhaCsv(agora, portico, a, criado,
                    avisos.Where(x => x.StartsWith(rot + ":", StringComparison.Ordinal))));
            }
            tg.Assimilate();
        }
        catch (Exception ex)
        {
            if (tg.HasStarted()) tg.RollBack();
            return new ResultadoGravacaoPilares(false, 0, 0, 0, "", avisos, ex.Message);
        }

        string log = CaminhoLog(doc);
        try { PlanoGravacaoPilares.AcrescentarLog(log, linhasLog); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            avisos.Add($"modelo gravado, mas o log não pôde ser escrito em {log}: {ex.Message}");
            log = "";
        }
        return new ResultadoGravacaoPilares(true, plano.Alteracoes.Count, criados, trocadas, log, avisos);
    }

    private static Parameter Parametro(Element tipo, string nome, string rot)
    {
        var (par, _) = RevitParametros.Localizar(tipo, nome, null, "tipo");
        if (par is null) throw new InvalidOperationException($"{rot}: o tipo {tipo.Name} não tem o parâmetro {nome}");
        if (par.IsReadOnly) throw new InvalidOperationException($"{rot}: {nome} é somente leitura no tipo {tipo.Name} (fórmula na família?)");
        return par;
    }

    private static void DefinirCm(Element tipo, string nome, double cm, string rot)
    {
        if (!Parametro(tipo, nome, rot).Set(RevitParametros.CmParaPes(cm)))
            throw new InvalidOperationException($"{rot}: não foi possível gravar {nome} = {cm} cm em {tipo.Name}");
    }

    private static void DefinirTaxa(Element tipo, double kgM3, string rot)
    {
        if (!Parametro(tipo, PTaxa, rot).Set(UnitUtils.ConvertToInternalUnits(kgM3, UnitTypeId.KilogramsPerCubicMeter)))
            throw new InvalidOperationException($"{rot}: não foi possível gravar {PTaxa} em {tipo.Name}");
    }

    private static double? LerTaxa(Element tipo)
    {
        var (par, _) = RevitParametros.Localizar(tipo, PTaxa, null, "tipo");
        return par is { StorageType: StorageType.Double, HasValue: true }
            ? Math.Round(UnitUtils.ConvertFromInternalUnits(par.AsDouble(), UnitTypeId.KilogramsPerCubicMeter), 3)
            : null;
    }

    private sealed class ColetorAvisos : IFailuresPreprocessor
    {
        private readonly string _rot;
        public List<string> Avisos { get; } = new();
        public List<string> Erros { get; } = new();
        public ColetorAvisos(string rot) => _rot = rot;

        public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
        {
            foreach (var f in fa.GetFailureMessages())
            {
                if (f.GetSeverity() == FailureSeverity.Warning) { Avisos.Add($"{_rot}: aviso do Revit — {f.GetDescriptionText()}"); fa.DeleteWarning(f); }
                else Erros.Add(f.GetDescriptionText());
            }
            return FailureProcessingResult.Continue;
        }
    }
}
