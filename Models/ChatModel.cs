using System.Collections.ObjectModel;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace NØTRACE.Models;

public partial class ChatModel : ObservableObject
{
    public string NombreUsuario { get; set; } = "";
    public string Broker { get; set; } = "";
    public string Puerto { get; set; } = "";
    public string IdChat { get; set; } = "";
    public string Contrasena { get; set; } = "";

    [ObservableProperty]
    private string estadoConexion = "Without Connection";

    public IBrush ColorConexion => EstadoConexion switch
    {
        "Connected" => Brushes.LimeGreen,
        "Connecting" => Brushes.Gold,
        "Without Connection" => Brushes.IndianRed,
        _ => Brushes.Gray
    };

    partial void OnEstadoConexionChanged(string value)
    {
        OnPropertyChanged(nameof(ColorConexion));
    }

    public MqttConexionModel MqttConexion { get; set; } = new();

    public ObservableCollection<MensajeModel> Mensajes { get; set; } = [];
}

public class MensajeModel
{
    public string Autor { get; set; } = "";
    public IBrush Color { get; set; } = new SolidColorBrush(Colors.Black);
    public string Contenido { get; set; } = "";
}