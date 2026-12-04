using System.IO;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.VPT.Escrita;
using Cassol.Dimensionamento.Revit.Escrita;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.VPT;

/// <summary>
/// T7b — grava as marcas T aprovadas numa TransactionGroup própria (Ctrl+Z desfaz tudo): TAXA-CA/TAXA-CP no tipo;
/// seção trocada → reaproveita ou duplica o tipo "T{h}-{bw}x{hinf}cm-{marca}", ajusta SEÇÃO-Altura, ALMA-Largura e
/// MESA SUPERIOR-Altura e a Marca de tipo, e troca todas as peças da marca. Log CSV próprio da T.
/// (Cópia adaptada do GravadorResultados da L, que não foi alterado.)
/// </summary>
public static class GravadorResultadosT
{
    public const string NomeGrupo = "Cassol - Dimensionamento de vigas T";

    public static string CaminhoLog(Document doc)
    {
        string pasta = string.IsNullOrEmpty(doc.PathName) ? Path.GetTempPath() : Path.GetDirectoryName(doc.PathName)!;
        string nome = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileNameWithoutExtension(doc.PathName);
        return Path.Combine(pasta, $"{nome} - Cassol dimensionamento VPT.csv");
    }

    public static ResultadoGravacao Gravar(Document doc, MapeamentoParametros mapa, IReadOnlyList<AlteracaoMarcaT> alteracoes)
    {
        ParametroMapeado C(string campo) => mapa.Campo("viga", campo)
            ?? throw new InvalidOperationException($"mapeamento da T sem o campo \"{campo}\"");
        var pHp = C("hp"); var pBw = C("bw"); var pH3 = C("h3"); var pMarca = C("marca_tipo");
        var pCA = C("taxa_passiva"); var pCP = C("taxa_protendida");
        var avisos = new List<string>();
        var linhasLog = new List<string>();
        int criados = 0, trocadas = 0;
        var agora = DateTime.Now;

        using var tg = new TransactionGroup(doc, NomeGrupo);
        tg.Start();
        try
        {
            foreach (var a in alteracoes)
            {
                using var t = new Transaction(doc, $"Cassol - {a.Marca} (T)");
                var coletor = new ColetorAvisosT(a.Marca);
                t.SetFailureHandlingOptions(t.GetFailureHandlingOptions().SetFailuresPreprocessor(coletor));
                t.Start();

                var inst = a.Instancias.Select(id => doc.GetElement(new ElementId(id)) as FamilyInstance)
                                       .Where(f => f is not null).Cast<FamilyInstance>().ToList();
                if (inst.Count < a.Instancias.Count)
                    avisos.Add($"{a.Marca}: {a.Instancias.Count - inst.Count} peça(s) não encontradas no modelo (apagadas?)");
                if (inst.Count == 0) throw new InvalidOperationException($"{a.Marca}: nenhuma peça encontrada no modelo");

                var tipoAntes = inst[0].Symbol;
                double? caAntes = LerTaxa(tipoAntes, pCA), cpAntes = LerTaxa(tipoAntes, pCP);
                var destinos = new List<FamilySymbol>();
                bool criado = false;

                if (a.TrocaSecao)
                {
                    var alvo = tipoAntes.Family.GetFamilySymbolIds().Select(doc.GetElement).OfType<FamilySymbol>()
                                        .FirstOrDefault(s => s.Name == a.NomeTipoNovo);
                    if (alvo is null) { alvo = (FamilySymbol)tipoAntes.Duplicate(a.NomeTipoNovo); criado = true; criados++; }
                    else avisos.Add($"{a.Marca}: tipo {a.NomeTipoNovo} já existia — reaproveitado (seção conferida/ajustada)");

                    DefinirCm(alvo, pHp, a.Hp, a.Marca);
                    DefinirCm(alvo, pBw, a.Bw, a.Marca);
                    DefinirCm(alvo, pH3, a.H3, a.Marca);
                    if (!string.IsNullOrWhiteSpace(a.Marca))
                    {
                        var pm = Parametro(alvo, pMarca, a.Marca);
                        if (pm.AsString() != a.Marca) pm.Set(a.Marca);
                    }
                    if (!alvo.IsActive) alvo.Activate();

                    var lidas = inst.Select(fi => fi.Id).ToHashSet();
                    var tiposAntes = inst.Select(fi => fi.Symbol.Id).ToHashSet();
                    int fora = new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>()
                        .Count(fi => tiposAntes.Contains(fi.Symbol.Id) && !lidas.Contains(fi.Id));
                    if (fora > 0)
                        avisos.Add($"{a.Marca}: {fora} peça(s) do mesmo tipo fora da seleção/vista NÃO foram trocadas — " +
                                   "rode de novo com elas selecionadas (ou numa vista que mostre todas)");
                    foreach (var fi in inst.Where(fi => fi.Symbol.Id != alvo.Id)) { fi.Symbol = alvo; trocadas++; }
                    destinos.Add(alvo);
                }
                else
                {
                    destinos.AddRange(inst.Select(fi => fi.Symbol).GroupBy(s => s.Id).Select(g => g.First()));
                    if (destinos.Count > 1)
                        avisos.Add($"{a.Marca}: taxas gravadas nos {destinos.Count} tipos da marca ({string.Join(", ", destinos.Select(d => d.Name))})");
                }

                foreach (var d in destinos) { DefinirTaxa(d, pCA, a.TaxaCA, a.Marca); DefinirTaxa(d, pCP, a.TaxaCP, a.Marca); }
                // CA7 (usuário 2026-12-04): SOLIDARIZAÇÃO-Largura = bw, sempre
                if (mapa.Campo("viga", "solidarizacao_largura") is { } pSolL)
                    foreach (var d in destinos)
                        if (SolidarizacaoLargura.Ajustar(d, pSolL, a.Bw) is { } msg) avisos.Add($"{a.Marca}: {msg}");

                if (t.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException($"{a.Marca}: o Revit não aceitou as alterações ({string.Join("; ", coletor.Erros)})");
                avisos.AddRange(coletor.Avisos);
                linhasLog.Add(PlanoGravacaoT.LinhaCsv(agora, a, string.Join(" | ", destinos.Select(d => d.Name)), criado,
                                                      caAntes, cpAntes, avisos.Where(x => x.StartsWith(a.Marca + ":", StringComparison.Ordinal))));
            }
            tg.Assimilate();
        }
        catch (Exception ex)
        {
            if (tg.HasStarted()) tg.RollBack();
            return new ResultadoGravacao(false, 0, 0, 0, "", avisos, ex.Message);
        }

        string log = CaminhoLog(doc);
        try { PlanoGravacaoT.AcrescentarLog(log, linhasLog); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            avisos.Add($"modelo gravado, mas o log não pôde ser escrito em {log}: {ex.Message}");
            log = "";
        }
        return new ResultadoGravacao(true, alteracoes.Count, criados, trocadas, log, avisos);
    }

    private static Parameter Parametro(Element tipo, ParametroMapeado m, string marca)
    {
        var (par, _) = RevitParametros.Localizar(tipo, m.Parametro, m.BuiltIn, "tipo");
        if (par is null) throw new InvalidOperationException($"{marca}: o tipo {tipo.Name} não tem o parâmetro {m.Parametro}");
        if (par.IsReadOnly) throw new InvalidOperationException($"{marca}: {m.Parametro} é somente leitura no tipo {tipo.Name} (fórmula na família?)");
        return par;
    }

    private static void DefinirCm(Element tipo, ParametroMapeado m, double cm, string marca)
    {
        if (!Parametro(tipo, m, marca).Set(RevitParametros.CmParaPes(cm)))
            throw new InvalidOperationException($"{marca}: não foi possível gravar {m.Parametro} = {cm} cm em {tipo.Name}");
    }

    private static void DefinirTaxa(Element tipo, ParametroMapeado m, double kgM3, string marca)
    {
        if (!Parametro(tipo, m, marca).Set(UnitUtils.ConvertToInternalUnits(kgM3, UnitTypeId.KilogramsPerCubicMeter)))
            throw new InvalidOperationException($"{marca}: não foi possível gravar {m.Parametro} em {tipo.Name}");
    }

    private static double? LerTaxa(Element tipo, ParametroMapeado m)
    {
        var (par, _) = RevitParametros.Localizar(tipo, m.Parametro, m.BuiltIn, "tipo");
        return par is { StorageType: StorageType.Double, HasValue: true }
            ? Math.Round(UnitUtils.ConvertFromInternalUnits(par.AsDouble(), UnitTypeId.KilogramsPerCubicMeter), 3) : null;
    }

    private sealed class ColetorAvisosT : IFailuresPreprocessor
    {
        private readonly string _marca;
        public List<string> Avisos { get; } = new();
        public List<string> Erros { get; } = new();
        public ColetorAvisosT(string marca) => _marca = marca;

        public FailureProcessingResult PreprocessFailures(FailuresAccessor fa)
        {
            foreach (var f in fa.GetFailureMessages())
            {
                if (f.GetSeverity() == FailureSeverity.Warning)
                {
                    Avisos.Add($"{_marca}: aviso do Revit — {f.GetDescriptionText()}");
                    fa.DeleteWarning(f);
                }
                else Erros.Add(f.GetDescriptionText());
            }
            return FailureProcessingResult.Continue;
        }
    }
}
