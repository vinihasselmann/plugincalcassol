using System.IO;
using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Mapeamento;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Revit.Leitura;

namespace Cassol.Dimensionamento.Revit.Escrita;

/// <summary>Resumo do que foi gravado.</summary>
public sealed record ResultadoGravacao(bool Ok, int Marcas, int TiposCriados, int InstanciasTrocadas,
                                       string Log, IReadOnlyList<string> Avisos, string Erro = "");

/// <summary>
/// Etapa 7 — grava as linhas marcadas "aplicar" numa TransactionGroup "Cassol - Dimensionamento de vigas"
/// (Ctrl+Z desfaz tudo): TAXA-CA/TAXA-CP no tipo; se a seção mudou, cria (duplicando o tipo atual) ou
/// reaproveita o tipo "L{h}-{bw}x{hinf}cm-{marca}", ajusta SEÇÃO-Altura/SEÇÃO-Largura/ASSENTO-Altura/
/// ASSENTO-Largura e a Marca de tipo, e troca o tipo de todas as peças da marca. Qualquer erro desfaz tudo.
/// Log CSV (antes/depois) ao lado do .rvt.
/// </summary>
public static class GravadorResultados
{
    public const string NomeGrupo = "Cassol - Dimensionamento de vigas";

    private sealed class Params
    {
        public required ParametroMapeado H, Bw, Hsup, AssentoLargura, Marca, TaxaCA, TaxaCP;
    }

    private static Params Carregar(MapeamentoParametros mapa)
    {
        ParametroMapeado C(string campo) => mapa.Campo("viga", campo)
            ?? throw new InvalidOperationException($"mapeamento sem o campo \"{campo}\"");
        var bw = C("bw");
        var assento = mapa.DoGrupo("viga").FirstOrDefault(i => i.Campo == "bf" && i.Parametro != bw.Parametro)
            ?? throw new InvalidOperationException("mapeamento sem ASSENTO-Largura (campo bf)");
        return new Params
        {
            H = C("h"), Bw = bw, Hsup = C("hsup"), AssentoLargura = assento, Marca = C("marca_tipo"),
            TaxaCA = C("taxa_passiva"), TaxaCP = C("taxa_protendida"),
        };
    }

    /// <summary>Caminho do log: ao lado do .rvt; modelo não salvo → %TEMP%.</summary>
    public static string CaminhoLog(Document doc)
    {
        string pasta = string.IsNullOrEmpty(doc.PathName) ? Path.GetTempPath() : Path.GetDirectoryName(doc.PathName)!;
        string nome = string.IsNullOrEmpty(doc.PathName) ? doc.Title : Path.GetFileNameWithoutExtension(doc.PathName);
        return Path.Combine(pasta, $"{nome} - Cassol dimensionamento.csv");
    }

    public static ResultadoGravacao Gravar(Document doc, MapeamentoParametros mapa, IReadOnlyList<AlteracaoMarca> alteracoes)
    {
        var p = Carregar(mapa);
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
                using var t = new Transaction(doc, $"Cassol - {a.Marca}");
                var opcoes = t.GetFailureHandlingOptions();
                var coletor = new ColetorAvisos(a.Marca);
                t.SetFailureHandlingOptions(opcoes.SetFailuresPreprocessor(coletor));
                t.Start();

                var inst = a.Instancias.Select(id => doc.GetElement(new ElementId(id)) as FamilyInstance)
                                       .Where(f => f is not null).Cast<FamilyInstance>().ToList();
                if (inst.Count < a.Instancias.Count)
                    avisos.Add($"{a.Marca}: {a.Instancias.Count - inst.Count} peça(s) não encontradas no modelo (apagadas?)");
                if (inst.Count == 0) throw new InvalidOperationException($"{a.Marca}: nenhuma peça encontrada no modelo");

                var tipoAntes = inst[0].Symbol;
                double? caAntes = LerTaxa(tipoAntes, p.TaxaCA), cpAntes = LerTaxa(tipoAntes, p.TaxaCP);
                var destinos = new List<FamilySymbol>();
                bool criado = false;

                if (a.TrocaSecao)
                {
                    var familia = tipoAntes.Family;
                    var alvo = familia.GetFamilySymbolIds().Select(doc.GetElement).OfType<FamilySymbol>()
                                      .FirstOrDefault(s => s.Name == a.NomeTipoNovo);
                    if (alvo is null)
                    {
                        alvo = (FamilySymbol)tipoAntes.Duplicate(a.NomeTipoNovo);
                        criado = true;
                        criados++;
                    }
                    else avisos.Add($"{a.Marca}: tipo {a.NomeTipoNovo} já existia — reaproveitado (seção conferida/ajustada)");

                    DefinirCm(alvo, p.H, a.H, a.Marca);
                    DefinirCm(alvo, p.Bw, a.Bw, a.Marca);
                    DefinirCm(alvo, p.Hsup, a.AssentoAltura, a.Marca);
                    DefinirCm(alvo, p.AssentoLargura, a.AssentoLargura, a.Marca);
                    DefinirTexto(alvo, p.Marca, a.Marca);
                    if (!alvo.IsActive) alvo.Activate();

                    // peças da marca que não estavam na leitura (seleção/vista parcial) ficam no tipo antigo
                    var lidas = inst.Select(fi => fi.Id).ToHashSet();
                    var tiposAntes = inst.Select(fi => fi.Symbol.Id).ToHashSet();
                    int fora = new FilteredElementCollector(doc).OfClass(typeof(FamilyInstance)).Cast<FamilyInstance>()
                        .Count(fi => tiposAntes.Contains(fi.Symbol.Id) && !lidas.Contains(fi.Id));
                    if (fora > 0)
                        avisos.Add($"{a.Marca}: {fora} peça(s) do mesmo tipo fora da seleção/vista NÃO foram trocadas — " +
                                   "rode de novo com elas selecionadas (ou numa vista que mostre todas)");

                    foreach (var fi in inst.Where(fi => fi.Symbol.Id != alvo.Id))
                    {
                        fi.Symbol = alvo;
                        trocadas++;
                    }
                    destinos.Add(alvo);
                    if (a.Incompativeis.Count > 0)
                        avisos.Add($"{a.Marca}: {a.Incompativeis.Count} peça(s) incompatíveis (laje mais alta que o assento) " +
                                   $"também trocadas para {a.NomeTipoNovo} — separar em outra marca: ids {string.Join(", ", a.Incompativeis)}");
                }
                else
                {
                    destinos.AddRange(inst.Select(fi => fi.Symbol).GroupBy(s => s.Id).Select(g => g.First()));
                    if (destinos.Count > 1)
                        avisos.Add($"{a.Marca}: taxas gravadas nos {destinos.Count} tipos da marca ({string.Join(", ", destinos.Select(d => d.Name))})");
                }

                foreach (var d in destinos)
                {
                    DefinirTaxa(d, p.TaxaCA, a.TaxaCA, a.Marca);
                    DefinirTaxa(d, p.TaxaCP, a.TaxaCP, a.Marca);
                }

                if (t.Commit() != TransactionStatus.Committed)
                    throw new InvalidOperationException($"{a.Marca}: o Revit não aceitou as alterações ({string.Join("; ", coletor.Erros)})");
                avisos.AddRange(coletor.Avisos);
                var marcaAvisos = avisos.Where(x => x.StartsWith(a.Marca + ":", StringComparison.Ordinal));
                linhasLog.Add(PlanoGravacao.LinhaCsv(agora, a, string.Join(" | ", destinos.Select(d => d.Name)), criado,
                                                     caAntes, cpAntes, marcaAvisos));
            }
            tg.Assimilate();
        }
        catch (Exception ex)
        {
            if (tg.HasStarted()) tg.RollBack();
            return new ResultadoGravacao(false, 0, 0, 0, "", avisos, ex.Message);
        }

        string log = CaminhoLog(doc);
        try { PlanoGravacao.AcrescentarLog(log, linhasLog); }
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
        var par = Parametro(tipo, m, marca);
        if (!par.Set(RevitParametros.CmParaPes(cm)))
            throw new InvalidOperationException($"{marca}: não foi possível gravar {m.Parametro} = {cm} cm em {tipo.Name}");
    }

    private static void DefinirTexto(Element tipo, ParametroMapeado m, string valor)
    {
        if (string.IsNullOrWhiteSpace(valor)) return;
        var par = Parametro(tipo, m, valor);
        if (par.AsString() != valor) par.Set(valor);
    }

    private static void DefinirTaxa(Element tipo, ParametroMapeado m, double kgM3, string marca)
    {
        var par = Parametro(tipo, m, marca);
        if (!par.Set(UnitUtils.ConvertToInternalUnits(kgM3, UnitTypeId.KilogramsPerCubicMeter)))
            throw new InvalidOperationException($"{marca}: não foi possível gravar {m.Parametro} em {tipo.Name}");
    }

    private static double? LerTaxa(Element tipo, ParametroMapeado m)
    {
        var (par, _) = RevitParametros.Localizar(tipo, m.Parametro, m.BuiltIn, "tipo");
        return par is { StorageType: StorageType.Double, HasValue: true }
            ? Math.Round(UnitUtils.ConvertFromInternalUnits(par.AsDouble(), UnitTypeId.KilogramsPerCubicMeter), 3)
            : null;
    }

    /// <summary>Engole os avisos do Revit (anotando no log) e guarda os erros para a mensagem.</summary>
    private sealed class ColetorAvisos : IFailuresPreprocessor
    {
        private readonly string _marca;
        public List<string> Avisos { get; } = new();
        public List<string> Erros { get; } = new();
        public ColetorAvisos(string marca) => _marca = marca;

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
