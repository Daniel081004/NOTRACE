using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Timers;
using System.Windows.Input;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using NØTRACE.Helpers;
using NØTRACE.Models;
using NØTRACE.Views;

namespace NØTRACE.ViewModels;

public class AplicacionViewModel : INotifyPropertyChanged
{
    /*Services*/
    private TorService _torService = new();
    /*ViewModel*/
    public ObservableCollection<ChatModel> Chats { get; set; } = [];
    public UserControl Chat { get; set; } = new NoChatView();
    public ChatModel ChatSeleccionado
    {
        get;
        set
        {
            field = value;
            PropertyChanged?.Invoke(this,new(nameof(ChatSeleccionado)));
            Chat = new ChatView();
            PropertyChanged?.Invoke(this,new(nameof(Chat)));
            Mensaje = "";
            PropertyChanged?.Invoke(this,new(nameof(Mensaje)));
            IsEnabledBtnEnviarMensaje = value.EstadoConexion == "Connected";
            PropertyChanged?.Invoke(this,new(nameof(IsEnabledBtnEnviarMensaje)));
        }
    }
    public ChatModel ChatEditable { get; set; } = new();
    public string Mensaje { get; set; } = "";
    public string MensajeError { get; set; } = "";
    public bool IsAgregarChatModalVisible { get; set; } = false;
    public bool IsEliminarChatModalVisible { get; set; } = false;
    public bool IsEnabledBtnEnviarMensaje { get; set; } = false;
    private Timer _timer = new()
    {
        AutoReset = true,
        Interval = 1000,
        Enabled = true
    };
    public ICommand AgregarChatCommand { get; set; }
    public ICommand CancelarModalCommand { get; set; }
    public ICommand VerAgregarChatModalCommand { get; set; }
    public ICommand BorrarChatCommand { get; set; }
    public ICommand EnviarMensajeCommand { get; set; }
    public ICommand EliminarChatCommand { get; set; }
    
    ~ AplicacionViewModel()
    {
        _ = _torService.DisposeAsync();
        _timer.Dispose();
    }
    public AplicacionViewModel()
    {
        AgregarChatCommand = new RelayCommand(AgregarChat);
        CancelarModalCommand = new RelayCommand(CancelarModal);
        VerAgregarChatModalCommand = new RelayCommand(VerAgregarChatModal);
        EnviarMensajeCommand = new RelayCommand(EnviarMensaje);
        EliminarChatCommand = new RelayCommand<MqttConexionModel>(EliminarChat);
        
        _timer.Start();
        _timer.Elapsed += TimerOnElapsed;

        _ = _torService.InitializeAsync();
    }

    private void EliminarChat(MqttConexionModel c)
    {
        Chats.Remove(Chats.Where(x => x.MqttConexion == c).First());
        Chat = new NoChatView();
        PropertyChanged?.Invoke(this,new(nameof(Chat)));
    }

    private void TimerOnElapsed(object? sender, ElapsedEventArgs e)
    {
        foreach (var chat in Chats)
        {
            chat.EstadoConexion = chat.MqttConexion.ObtenerEstado();
            PropertyChanged?.Invoke(this,new(nameof(chat.EstadoConexion)));
        }
        
        try
        {
            IsEnabledBtnEnviarMensaje = ChatSeleccionado.EstadoConexion == "Connected";
            PropertyChanged?.Invoke(this,new(nameof(IsEnabledBtnEnviarMensaje)));
        }
        catch { }
    }

    private void EnviarMensaje()
    {
        if (Mensaje != "")
        {
            string m = CryptoHelper.Encrypt($"[{ChatSeleccionado.NombreUsuario}]{Mensaje}", ChatSeleccionado.Contrasena);
            ChatSeleccionado.MqttConexion.EnviarMensajeAsync(m);
            Mensaje = "";
            PropertyChanged?.Invoke(this,new(nameof(Mensaje)));
        }
    }
    private void VerAgregarChatModal()
    {
        ChatEditable = new();
        PropertyChanged?.Invoke(this,new(nameof(ChatEditable)));
        IsAgregarChatModalVisible = true;
        PropertyChanged?.Invoke(this,new(nameof(IsAgregarChatModalVisible)));
        ChatEditable = new();
        PropertyChanged?.Invoke(this,new(nameof(ChatEditable)));
        MensajeError = "";
        PropertyChanged?.Invoke(this,new(nameof(MensajeError)));
    }
    private void CancelarModal()
    {
        if (IsAgregarChatModalVisible)
        {
            IsAgregarChatModalVisible = false;
            PropertyChanged?.Invoke(this,new(nameof(IsAgregarChatModalVisible)));
        }
        else
        {
            IsEliminarChatModalVisible = false;
            PropertyChanged?.Invoke(this,new(nameof(IsEliminarChatModalVisible)));
        }
    }
    private void AgregarChat()
    {
        ChatEditable.MqttConexion.ConectarAsync(ChatEditable.NombreUsuario, ChatEditable.Broker, int.Parse(ChatEditable.Puerto), ChatEditable.IdChat);
        Chats.Add(ChatEditable);
        ChatEditable.MqttConexion.MensajeRecibido += (topic, mensaje) =>
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                ChatModel? c = Chats.FirstOrDefault(x => x.IdChat == topic);

                if (c == null)
                    return;

                string desencriptado = CryptoHelper.Decrypt(mensaje, c.Contrasena);

                int inicio = desencriptado.IndexOf('[');
                int fin = desencriptado.IndexOf(']');

                if (inicio != -1 && fin != -1 && fin > inicio)
                {
                    string persona = desencriptado.Substring(
                        inicio + 1,
                        fin - inicio - 1
                    );

                    string contenido = desencriptado.Remove(
                        inicio,
                        fin - inicio + 1
                    );

                    c.Mensajes.Add(new()
                    {
                        Autor = persona,
                        Color = ColorChatHelper.GetColorByAutor(persona),
                        Contenido = contenido
                    });
                }
            });
        };
        CancelarModal();
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}