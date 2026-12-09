using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Revit.LajeAlveolar;
using Cassol.Dimensionamento.Revit.Telhas;
using Cassol.Dimensionamento.Revit.UI.Unificada;

namespace Cassol.Dimensionamento.Revit.Persistencia;

/// <summary>
/// P1 (2026-12-09): o que cada janela guarda no projeto. Usado pelos comandos de dimensionar (reaplica + grava) e pelo
/// "Gerar memoriais" (só reaplica — W4, 2026-12-09: os memoriais saem com as entradas salvas, não com as padrão).
/// </summary>
public static class SessoesJanelas
{
    /// <summary>Vigas: obra, configuração de cada aba e as marcas (com marca) de L/T/I/R/J. Já restaurada.</summary>
    public static SessaoEntradas Vigas(Document doc, VmTodas vm)
    {
        var s = new SessaoEntradas(doc);
        s.Add(new RastreadorPropriedades(vm, "obra", "obra:vigas", config: true, incluirBool: false, "Caa", "Fck", "Fckj", "FckCp"));
        if (vm.L is { } l)
        {
            s.Add(new RastreadorPropriedades(l.Config, "L", "config:L", true, true));
            foreach (var m in l.Marcas.Where(m => m.Grupo.Marca.Length > 0))
                s.Add(new RastreadorRegistro<Core.Vigas.Leitura.EntradasMarca>("L", m.Grupo.Marca, m.Entradas, m.Carregar));
        }
        if (vm.T is { } t)
        {
            s.Add(new RastreadorPropriedades(t.Config, "T", "config:T", true, true));
            foreach (var m in t.Marcas.Where(m => m.Grupo.Marca.Length > 0))
                s.Add(new RastreadorRegistro<Core.Vigas.VPT.Leitura.EntradasMarcaT>("T", m.Grupo.Marca, m.Entradas, m.Carregar));
        }
        if (vm.I is { } i)
        {
            s.Add(new RastreadorPropriedades(i.Config, "I", "config:I", true, true));
            foreach (var m in i.Marcas.Where(m => m.Grupo.Marca.Length > 0))
                s.Add(new RastreadorRegistro<Core.Vigas.VPI.Leitura.EntradasMarcaI>("I", m.Grupo.Marca, m.Entradas, m.Carregar));
        }
        if (vm.R is { } r)
        {
            s.Add(new RastreadorPropriedades(r.Config, "R", "config:R", true, true));
            foreach (var m in r.Marcas.Where(m => m.Grupo.Marca.Length > 0))
                s.Add(new RastreadorRegistro<Core.Vigas.VPR.Leitura.EntradasMarcaR>("R", m.Grupo.Marca, m.Entradas, m.Carregar));
        }
        if (vm.J is { } j)
        {
            s.Add(new RastreadorPropriedades(j.Config, "J", "config:J", true, true));
            foreach (var m in j.Marcas.Where(m => m.Grupo.Marca.Length > 0))
                s.Add(new RastreadorRegistro<Core.Vigas.VPJ.Leitura.EntradasMarcaJ>("J", m.Grupo.Marca, m.Entradas, m.Carregar));
        }
        s.Restaurar();
        return s;
    }

    /// <summary>Lajes LP: vão, SC, capa, γM, P1, g3, fck capa por marca (γM/P1 só quando digitados). Já restaurada.</summary>
    public static SessaoEntradas Lajes(Document doc, VmLajes vm)
    {
        var s = new SessaoEntradas(doc);
        foreach (var m in vm.Marcas.Where(m => m.Marca.Marca.Length > 0))
            s.Add(new RastreadorPropriedades(m, VmLajes.GrupoSalvo, m.Marca.Marca, config: false, incluirBool: false)
            {
                Automatico = k => (k is nameof(VmMarcaLaje.GamaA) or nameof(VmMarcaLaje.GamaB) && m.GamaAutomatico)
                                  || (k == nameof(VmMarcaLaje.P1) && m.P1Automatico),
            });
        s.Restaurar();
        return s;
    }

    /// <summary>Telhas W: vão, tipo, peso, cargas por marca. Já restaurada.</summary>
    public static SessaoEntradas Telhas(Document doc, VmTelhasW vm)
    {
        var s = new SessaoEntradas(doc);
        foreach (var l in vm.Linhas.Where(l => l.Grupo.Marca.Length > 0))
            s.Add(new RastreadorPropriedades(l, VmTelhasW.GrupoSalvo, l.Grupo.Marca, config: false, incluirBool: false));
        s.Restaurar();
        return s;
    }
}
