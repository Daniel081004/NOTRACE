using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Timers;
using System.Windows.Input;
using Avalonia.Controls;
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
    public bool IsTorServiceEnabled { get; set; } = false;
    private Timer _timer = new()
    {
        AutoReset = true,
        Interval = 1000,
        Enabled = true
    };
    public ICommand AgregarChatCommand { get; set; }
    public ICommand CancelarModalCommand { get; set; }
    public ICommand VerAgregarChatModalCommand { get; set; }
    public ICommand EnviarMensajeCommand { get; set; }
    public ICommand EliminarChatCommand { get; set; }
    public ICommand VerEliminarChatModalCommand { get; set; }
    
    ~ AplicacionViewModel()
    {
        foreach (var chatM in Chats)
        {
            chatM.MqttConexion.CerrarConexionAsync();
        }
        _ = _torService.DisposeAsync();
        _timer.Dispose();
    }
    public AplicacionViewModel()
    {
        AgregarChatCommand = new RelayCommand(AgregarChat);
        CancelarModalCommand = new RelayCommand(CancelarModal);
        VerAgregarChatModalCommand = new RelayCommand(VerAgregarChatModal);
        EnviarMensajeCommand = new RelayCommand(EnviarMensaje);
        EliminarChatCommand = new RelayCommand(EliminarChat);
        VerEliminarChatModalCommand = new RelayCommand<ChatModel>(VerEliminarChatModal);
        
        _timer.Start();
        _timer.Elapsed += TimerOnElapsed;

        InicializarAsync();
    }
    
    public async Task InicializarAsync()
    {
        try
        {
            await _torService.InitializeAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine("Tor error: " + ex.Message);
        }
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

        if (_torService.ConnectionStatus != TorConnectionStatus.Conectado)
        {
            IsTorServiceEnabled = false;
        }
        else
        {
            IsTorServiceEnabled = true;
        }
        PropertyChanged?.Invoke(this, new(nameof(IsTorServiceEnabled)));
    }
    
    private void VerEliminarChatModal(ChatModel obj)
    {
        ChatEditable = new();
        PropertyChanged?.Invoke(this,new(nameof(ChatEditable)));
        IsEliminarChatModalVisible = true;
        PropertyChanged?.Invoke(this,new(nameof(IsEliminarChatModalVisible)));
        ChatEditable = obj;
        PropertyChanged?.Invoke(this,new(nameof(ChatEditable)));
        MensajeError = "";
        PropertyChanged?.Invoke(this,new(nameof(MensajeError)));
    }
    private void EliminarChat()
    {
        ChatEditable.MqttConexion.CerrarConexionAsync();
        Chats.Remove(ChatEditable);
        Chat = new NoChatView();
        PropertyChanged?.Invoke(this,new(nameof(Chat)));
        IsEliminarChatModalVisible = false;
        PropertyChanged?.Invoke(this,new(nameof(IsEliminarChatModalVisible)));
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
        MensajeError = "";
        if (string.IsNullOrWhiteSpace(ChatEditable.NombreUsuario))
        {
            MensajeError += "The username can't be empty.";
        }
        if (string.IsNullOrWhiteSpace(ChatEditable.Broker))
        {
            AgregarSaltoDeLineaMensajeError();
            MensajeError += "The broker can't be empty.";
        }
        try { _ = uint.Parse(ChatEditable.Puerto); }
        catch
        {
            AgregarSaltoDeLineaMensajeError();
            MensajeError += "The port must be a positive number";
        }
        if (string.IsNullOrWhiteSpace(ChatEditable.IdChat))
        {
            AgregarSaltoDeLineaMensajeError();
            MensajeError += "The chat id can't be empty.";
        }

        if (string.IsNullOrWhiteSpace(MensajeError))
        {
            ChatEditable.MqttConexion.ConectarAsync(ChatEditable.NombreUsuario, ChatEditable.Broker, int.Parse(ChatEditable.Puerto), ChatEditable.IdChat);
            Chats.Add(ChatEditable);
            
            ChatEditable.MqttConexion.MensajeRecibido += (topic, mensaje) =>
            {
                Dispatcher.UIThread.Post(() =>
                {
                    ChatModel? c = Chats.FirstOrDefault(x => x.IdChat == topic);

                    if (c == null)
                        return;

                    string desencriptado = CryptoHelper.Decrypt(mensaje, c.Contrasena);

                    if (string.IsNullOrEmpty(desencriptado) || desencriptado[0] != '[')
                        return;

                    int fin = desencriptado.IndexOf(']');

                    if (fin <= 1 || fin == desencriptado.Length - 1)
                        return;

                    string persona = desencriptado.Substring(1, fin - 1);
                    string contenido = desencriptado.Substring(fin + 1);

                    if (string.IsNullOrWhiteSpace(persona) ||
                        string.IsNullOrWhiteSpace(contenido))
                        return;

                    c.Mensajes.Add(new()
                    {
                        Autor = persona,
                        Color = ColorChatHelper.GetColorByAutor(persona),
                        Contenido = contenido
                    });
                });
            };
            CancelarModal();
        }
        else
        {
            PropertyChanged?.Invoke(this,new(nameof(MensajeError)));
        }
    }
    private void AgregarSaltoDeLineaMensajeError()
    {
        if (!string.IsNullOrWhiteSpace(MensajeError))
        {
            MensajeError += "\n";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}