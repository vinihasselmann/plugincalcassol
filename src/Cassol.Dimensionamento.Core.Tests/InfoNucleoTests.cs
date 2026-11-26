using Cassol.Dimensionamento.Core;

namespace Cassol.Dimensionamento.Core.Tests;

public class InfoNucleoTests
{
    [Fact]
    public void Versao_vem_do_assembly()
    {
        Assert.Equal("0.1.0", InfoNucleo.Versao);
    }

    [Fact]
    public void Golden_do_python_esta_disponivel_para_os_testes()
    {
        var pasta = Path.Combine(AppContext.BaseDirectory, "golden");
        Assert.True(File.Exists(Path.Combine(pasta, "vpl_casos.json")), "tests/golden/vpl_casos.json não foi copiado");
        Assert.True(File.Exists(Path.Combine(pasta, "otimizador_casos.json")), "tests/golden/otimizador_casos.json não foi copiado");
    }
}
