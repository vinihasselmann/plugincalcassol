using System.ComponentModel;
using System.Globalization;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace Cassol.Dimensionamento.Revit.UI;

/// <summary>Base de view-model (MVVM simples, sem framework externo).</summary>
public abstract class Observavel : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void Avisar([CallerMemberName] string? nome = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nome));

    protected bool Definir<T>(ref T campo, T valor, [CallerMemberName] string? nome = null)
    {
        if (EqualityComparer<T>.Default.Equals(campo, valor)) return false;
        campo = valor;
        Avisar(nome);
        return true;
    }
}

/// <summary>ICommand a partir de delegates.</summary>
public sealed class Comando : ICommand
{
    private readonly Action<object?> _executar;
    private readonly Func<object?, bool>? _pode;

    public Comando(Action<object?> executar, Func<object?, bool>? pode = null) { _executar = executar; _pode = pode; }
    public Comando(Action executar, Func<bool>? pode = null)
        : this(_ => executar(), pode is null ? null : _ => pode()) { }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? p) => _pode?.Invoke(p) ?? true;
    public void Execute(object? p) => _executar(p);
}

/// <summary>Números digitados na janela: aceita vírgula ou ponto como separador decimal.</summary>
public static class Num
{
    public static readonly CultureInfo Br = CultureInfo.GetCultureInfo("pt-BR");

    public static bool TryLer(string? texto, out double v)
    {
        v = 0;
        if (string.IsNullOrWhiteSpace(texto)) return false;
        return double.TryParse(texto.Trim().Replace('.', ','), NumberStyles.Float, Br, out v) && double.IsFinite(v);
    }

    /// <summary>Valor digitado ou NaN (inválido / vazio).</summary>
    public static double Ler(string? texto) => TryLer(texto, out var v) ? v : double.NaN;

    /// <summary>Vazio vale 0 (cargas opcionais).</summary>
    public static double LerOuZero(string? texto) => string.IsNullOrWhiteSpace(texto) ? 0 : Ler(texto);

    public static string Txt(double v) => v.ToString("0.###", Br);
    public static string Txt(double? v, string formato) => v is double d ? d.ToString(formato, Br) : "";
}
