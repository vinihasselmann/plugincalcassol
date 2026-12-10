using System.Reflection;
using System.Text.Json.Nodes;
using Cassol.Dimensionamento.Core.Persistencia;
using Cassol.Dimensionamento.Core.Vigas.Escrita;
using Cassol.Dimensionamento.Core.Vigas.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPI;
using Cassol.Dimensionamento.Core.Vigas.VPI.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPI.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPJ;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPJ.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPL;
using Cassol.Dimensionamento.Core.Vigas.VPR;
using Cassol.Dimensionamento.Core.Vigas.VPR.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPR.Leitura;
using Cassol.Dimensionamento.Core.Vigas.VPT;
using Cassol.Dimensionamento.Core.Vigas.VPT.Escrita;
using Cassol.Dimensionamento.Core.Vigas.VPT.Leitura;

namespace Cassol.Dimensionamento.Core.Vigas.Manual;

/// <summary>
/// AM-V3 (docs/22): gravação da solução manual. Os <c>PlanoGravacao*</c> das tipologias só gravam o que passa e não mudam (a
/// do L está na trava) — aqui o plano da marca em manual é montado por eles sobre uma CÓPIA do resultado marcada "aprovada"
/// (AM1: grava com aviso); o resultado exibido continua NÃO PASSA. A seção no plano/log leva "[MANUAL]" ou
/// "[MANUAL — NÃO PASSA]". Também a forma gravada no .rvt (AM4).
/// </summary>
public static class GravacaoManual
{
    public const string Rotulo = " [MANUAL]", RotuloNaoPassa = " [MANUAL — NÃO PASSA]";
    private static string Sufixo(bool passa) => passa ? Rotulo : RotuloNaoPassa;

    private static readonly MethodInfo Clonar = typeof(object).GetMethod("MemberwiseClone", BindingFlags.NonPublic | BindingFlags.Instance)!;
    private static T Copia<T>(T r) where T : class => (T)Clonar.Invoke(r, null)!;

    private static ResultadoOtimizacao Aprovado(ResultadoOtimizacao r) { var c = Copia(r); c.Passou = true; return c; }
    private static ResultadoOtimizacaoT Aprovado(ResultadoOtimizacaoT r) { var c = Copia(r); c.Passou = true; return c; }
    private static ResultadoOtimizacaoI Aprovado(ResultadoOtimizacaoI r) { var c = Copia(r); c.Passou = true; return c; }
    private static ResultadoOtimizacaoR Aprovado(ResultadoOtimizacaoR r) { var c = Copia(r); c.Passou = true; return c; }
    private static ResultadoOtimizacaoJ Aprovado(ResultadoOtimizacaoJ r) { var c = Copia(r); c.Passou = true; return c; }

    public static AlteracaoMarca? PlanoL(GrupoViga g, ResultadoGrupo rg)
    {
        if (rg.Escolhido is not { } esc) return null;
        bool passa = esc.Resultado.Passou;
        var a = PlanoGravacao.Montar(g, passa ? rg : rg with { Escolhido = esc with { Resultado = Aprovado(esc.Resultado) } });
        return a is null ? null : a with { SecaoDepois = a.SecaoDepois + Sufixo(passa) };
    }

    public static AlteracaoMarcaT? PlanoT(GrupoVigaT g, ResultadoGrupoT rg)
    {
        if (rg.Escolhido is not { } esc) return null;
        bool passa = esc.Resultado.Passou;
        var a = PlanoGravacaoT.Montar(g, passa ? rg : rg with { Escolhido = esc with { Resultado = Aprovado(esc.Resultado) } });
        return a is null ? null : a with { SecaoDepois = a.SecaoDepois + Sufixo(passa) };
    }

    public static AlteracaoMarcaI? PlanoI(GrupoVigaI g, ResultadoGrupoI rg)
    {
        if (rg.Escolhido is not { } esc) return null;
        bool passa = esc.Resultado.Passou;
        var a = PlanoGravacaoI.Montar(g, passa ? rg : rg with { Escolhido = esc with { Resultado = Aprovado(esc.Resultado) } });
        return a is null ? null : a with { SecaoDepois = a.SecaoDepois + Sufixo(passa) };
    }

    public static AlteracaoMarcaR? PlanoR(GrupoVigaR g, ResultadoGrupoR rg)
    {
        if (rg.Resultado is not { } r) return null;
        var a = PlanoGravacaoR.Montar(g, r.Passou ? rg : rg with { Resultado = Aprovado(r) });
        return a is null ? null : a with { SecaoDepois = a.SecaoDepois + Sufixo(r.Passou) };
    }

    public static AlteracaoMarcaJ? PlanoJ(GrupoVigaJ g, ResultadoGrupoJ rg)
    {
        if (rg.Resultado is not { } r) return null;
        var a = PlanoGravacaoJ.Montar(g, r.Passou ? rg : rg with { Resultado = Aprovado(r) });
        return a is null ? null : a with { SecaoDepois = a.SecaoDepois + Sufixo(r.Passou) };
    }

    // ------------------------------------------------------------------ AM4: gravado no projeto (Extensible Storage do P1)
    /// <summary>Grupo no documento de entradas salvas: "manual:L", "manual:T"… (chave = marca).</summary>
    public static string Grupo(string tipologia) => "manual:" + tipologia;

    public static JsonObject ParaJson(SolucaoManual s) => DiffJson.ParaObjeto(s);

    /// <summary>Solução gravada; null se ilegível.</summary>
    public static SolucaoManual? DeJson(JsonObject? o)
    {
        if (o is null) return null;
        try
        {
            var s = DiffJson.DeObjeto<SolucaoManual>(o);
            return s.Armadura is { Cord.Length: 3, Barras.Length: 3, PhiBarras.Length: 3 } ? s : null;
        }
        catch (Exception) { return null; }
    }
}
