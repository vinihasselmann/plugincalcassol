using System.IO;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Escrita;
using Cassol.Dimensionamento.Revit.Escrita;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.VPJ;

/// <summary>
/// CL5 — grava as marcas J aprovadas numa TransactionGroup própria (Ctrl+Z desfaz tudo): TAXA-CA/TAXA-CP no tipo;
/// seção (ou canal) trocada → reaproveita ou duplica o tipo "J{h}-{bw}x{lado menor}cm-{marca}", grava SEÇÃO-Largura,
/// SEÇÃO-Altura do Lado Menor/Maior, CALHA-Largura do Topo/Fundo e CALHA-Altura do Fundo (família paramétrica) e a Marca de
/// tipo, e troca todas as peças da marca. Log CSV próprio da J. (Cópia adaptada do GravadorResultadosR.)
/// </summary>
public static class GravadorResultadosJ
{
    public const string NomeGrupo = "Cassol - Dimensionamento de vigas J";

    public static string CaminhoLog(Document doc)
    {
        string pasta = string.IsNullOrEmpty(doc.PathName) ? Path.GetTempPath() : Path.GetDirectoryName(doc.PathName)!;
        string nome = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileNameWithoutExtension(doc.PathName);
        return Path.Combine(pasta, $"{nome} - Cassol dimensionamento VPJ.csv");
    }

    public static ResultadoGravacao Gravar(Document doc, MapeamentoParametros mapa, IReadOnlyList<AlteracaoMarcaJ> alteracoes,
                                           MapeamentoParametros? mapaU = null)
    {
        // U1: viga U grava SEÇÃO-Largura/SEÇÃO-Altura + canal em degrau (topo, meio, fundo, profundidade, profundidade da borda),
        // marca e taxas.
        var pU = mapaU is null ? null : new
        {
            Bw = mapaU.Campo("viga", "bw"), H = mapaU.Campo("viga", "h"), Marca = mapaU.Campo("viga", "marca_tipo"),
            CA = mapaU.Campo("viga", "taxa_passiva"), CP = mapaU.Campo("viga", "taxa_protendida"),
            Topo = mapaU.Campo("viga", "canal_topo"), Meio = mapaU.Campo("viga", "canal_meio"), Fundo = mapaU.Campo("viga", "canal_fundo"),
            Prof = mapaU.Campo("viga", "canal_prof"), Borda = mapaU.Campo("viga", "canal_prof_borda"),
        };
        if (alteracoes.Any(a => a.EhU) && (pU is null || pU.Bw is null || pU.H is null || pU.Marca is null || pU.CA is null || pU.CP is null
                                           || pU.Topo is null || pU.Meio is null || pU.Fundo is null || pU.Prof is null || pU.Borda is null))
            return new ResultadoGravacao(false, 0, 0, 0, "", Array.Empty<string>(), "mapeamento da viga U (mapeamento_parametros_vpu.json) ausente ou incompleto");
        ParametroMapeado C(string campo) => mapa.Campo("viga", campo)
            ?? throw new InvalidOperationException($"mapeamento da J sem o campo \"{campo}\"");
        var pBw = C("bw"); var pHMenor = C("h_menor"); var pHMaior = C("h_maior"); var pMarca = C("marca_tipo");
        var pTopo = C("canal_topo"); var pFundo = C("canal_fundo"); var pAltFundo = C("altura_fundo");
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
                using var t = new Transaction(doc, $"Cassol - {a.Marca} (J)");
                var coletor = new ColetorAvisosJ(a.Marca);
                t.SetFailureHandlingOptions(t.GetFailureHandlingOptions().SetFailuresPreprocessor(coletor));
                t.Start();

                var inst = a.Instancias.Select(id => doc.GetElement(new ElementId(id)) as FamilyInstance)
                                       .Where(f => f is not null).Cast<FamilyInstance>().ToList();
                if (inst.Count < a.Instancias.Count)
                    avisos.Add($"{a.Marca}: {a.Instancias.Count - inst.Count} peça(s) não encontradas no modelo (apagadas?)");
                if (inst.Count == 0) throw new InvalidOperationException($"{a.Marca}: nenhuma peça encontrada no modelo");

                var tipoAntes = inst[0].Symbol;
                var (mCA, mCP, mMarca) = a.EhU ? (pU!.CA!, pU.CP!, pU.Marca!) : (pCA, pCP, pMarca);
                double? caAntes = LerTaxa(tipoAntes, mCA), cpAntes = LerTaxa(tipoAntes, mCP);
                var destinos = new List<FamilySymbol>();
                bool criado = false;

                if (a.TrocaSecao)
                {
                    var alvo = tipoAntes.Family.GetFamilySymbolIds().Select(doc.GetElement).OfType<FamilySymbol>()
                                        .FirstOrDefault(s => s.Name == a.NomeTipoNovo);
                    if (alvo is null) { alvo = (FamilySymbol)tipoAntes.Duplicate(a.NomeTipoNovo); criado = true; criados++; }
                    else avisos.Add($"{a.Marca}: tipo {a.NomeTipoNovo} já existia — reaproveitado (seção conferida/ajustada)");

                    if (a.EhU)
                    {
                        DefinirCm(alvo, pU!.Bw!, a.Bw, a.Marca);
                        DefinirCm(alvo, pU.H!, a.HMenor, a.Marca);
                        DefinirCm(alvo, pU.Topo!, a.CanalTopo, a.Marca);
                        DefinirCm(alvo, pU.Meio!, a.CanalMeio, a.Marca);
                        DefinirCm(alvo, pU.Fundo!, a.CanalFundo, a.Marca);
                        DefinirCm(alvo, pU.Prof!, a.CanalProf, a.Marca);
                        DefinirCm(alvo, pU.Borda!, a.CanalProfBorda, a.Marca);
                    }
                    else
                    {
                        DefinirCm(alvo, pBw, a.Bw, a.Marca);
                        DefinirCm(alvo, pTopo, a.CanalTopo, a.Marca);
                        DefinirCm(alvo, pFundo, a.CanalFundo, a.Marca);
                        DefinirCm(alvo, pHMenor, a.HMenor, a.Marca);
                        DefinirCm(alvo, pHMaior, a.HMaior, a.Marca);
                        DefinirCm(alvo, pAltFundo, a.AlturaFundo, a.Marca);
                    }
                    if (!string.IsNullOrWhiteSpace(a.Marca))
                    {
                        var pm = Parametro(alvo, mMarca, a.Marca);
                        if (pm.AsString() != a.Marca) pm.Set(a.Marca);
                    }
                    if (!alvo.IsActive) alvo.Activate();

                    var lidas = inst.Select(fi => fi.Id).ToHashSet();
                    var tiposAntes = inst.Select(fi => fi.Symbol.Id).ToHashSet();
                    int fora = new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>()
                        .Count(fi => tiposAntes.Contains(fi.Symbol.Id) && !lidas.Contains(fi.Id));
                    if (fora > 0)
                        avisos.Add($"{a.Marca}: {fora} peça(s) do mesmo tipo fora da seleção NÃO foram trocadas — " +
                                   "rode de novo com elas selecionadas (ou sem seleção, para o modelo inteiro)");
                    foreach (var fi in inst.Where(fi => fi.Symbol.Id != alvo.Id)) { fi.Symbol = alvo; trocadas++; }
                    destinos.Add(alvo);
                }
                else
                {
                    destinos.AddRange(inst.Select(fi => fi.Symbol).GroupBy(s => s.Id).Select(g => g.First()));
                    if (destinos.Count > 1)
                        avisos.Add($"{a.Marca}: taxas gravadas nos {destinos.Count} tipos da marca ({string.Join(", ", destinos.Select(d => d.Name))})");
                }

                foreach (var d in destinos) { DefinirTaxa(d, mCA, a.TaxaCA, a.Marca); DefinirTaxa(d, mCP, a.TaxaCP, a.Marca); }

                if (t.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException($"{a.Marca}: o Revit não aceitou as alterações ({string.Join("; ", coletor.Erros)})");
                avisos.AddRange(coletor.Avisos);
                linhasLog.Add(PlanoGravacaoJ.LinhaCsv(agora, a, string.Join(" | ", destinos.Select(d => d.Name)), criado,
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
        try { PlanoGravacaoJ.AcrescentarLog(log, linhasLog); }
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

    private sealed class ColetorAvisosJ : IFailuresPreprocessor
    {
        private readonly string _marca;
        public List<string> Avisos { get; } = new();
        public List<string> Erros { get; } = new();
        public ColetorAvisosJ(string marca) => _marca = marca;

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
