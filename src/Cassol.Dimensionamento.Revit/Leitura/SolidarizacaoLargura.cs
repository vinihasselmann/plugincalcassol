using Autodesk.Revit.DB;
using Cassol.Dimensionamento.Core.Mapeamento;

namespace Cassol.Dimensionamento.Revit.Leitura;

/// <summary>
/// CA7 (usuário 2026-12-04, docs/14): SOLIDARIZAÇÃO-Largura dos tipos T e I = largura da alma (bw da T, ba da I), sempre.
/// Usado pelos gravadores T/I (Aplicar do "Dimensionar vigas"). Não falha a gravação: tipo sem o parâmetro é ignorado;
/// somente leitura vira aviso. Chamar dentro de uma Transaction aberta.
/// </summary>
public static class SolidarizacaoLargura
{
    public const double Tol = 0.05;

    /// <returns>Mensagem para o log/avisos quando ajustou (ou não pôde ajustar); null se já estava certa ou não existe.</returns>
    public static string? Ajustar(Element tipo, ParametroMapeado m, double larguraCm)
    {
        var (par, onde) = RevitParametros.Localizar(tipo, m.Parametro, m.BuiltIn, "tipo");
        if (par is null || onde == "ausente" || par.StorageType != StorageType.Double) return null;
        double atual = RevitParametros.PesParaCm(par.AsDouble());
        if (Math.Abs(atual - larguraCm) <= Tol) return null;
        if (par.IsReadOnly)
            return $"{m.Parametro} de {tipo.Name} é somente leitura ({RevitParametros.F(atual)} ≠ {RevitParametros.F(larguraCm)} cm) — não ajustada";
        par.Set(RevitParametros.CmParaPes(larguraCm));
        return $"{m.Parametro} de {tipo.Name}: {RevitParametros.F(atual)} → {RevitParametros.F(larguraCm)} cm (= alma)";
    }
}
