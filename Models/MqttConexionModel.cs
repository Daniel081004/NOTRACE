using System;
using System.Threading.Tasks;
using MQTTnet;
using MQTTnet.Extensions.Socks5;

namespace NØTRACE.Models;

public class MqttConexionModel
{
    private IMqttClient? _cliente;
    private string _estado = "Without Connection";
    private string? _topic;

    public event Action<string, string>? MensajeRecibido;

    public string ObtenerEstado()
    {
        if (_cliente?.IsConnected == true)
            return "Connected";

        return _estado == "Connecting"
            ? "Connecting"
            : "Without Connection";
    }

    public async Task<IMqttClient> ConectarAsync(
        string nombreUsuario,
        string broker,
        int puerto,
        string topic)
    {
        if (_cliente?.IsConnected == true)
            await CerrarConexionAsync();

        _estado = "Connecting";

        try
        {
            var factory = new MqttClientFactory();

            _cliente = factory.CreateMqttClient();
            _topic = topic;

            _cliente.ApplicationMessageReceivedAsync += e =>
            {
                string topico = e.ApplicationMessage.Topic;
                string mensaje = e.ApplicationMessage
                    .ConvertPayloadToString();

                MensajeRecibido?.Invoke(topico, mensaje);

                return Task.CompletedTask;
            };

            _cliente.DisconnectedAsync += e =>
            {
                _estado = "Without Connection";
                return Task.CompletedTask;
            };

            var opciones = new MqttClientOptionsBuilder()
                .WithClientId(nombreUsuario)
                .WithTcpServer(broker, puerto)
                .WithSocks5Proxy(socks => socks
                    .WithHost("127.0.0.1")
                    .WithPort(9050)
                    .WithResolveDnsRemotely(true))
                .Build();

            await _cliente.ConnectAsync(opciones);

            await _cliente.SubscribeAsync(topic);

            _estado = "Connected";

            return _cliente;
        }
        catch
        {
            _estado = "Without Connection";
            throw;
        }
    }

    // ENVIAR MENSAJE AL TOPIC SUSCRITO
    public async Task EnviarMensajeAsync(string mensaje)
    {
        if (_cliente == null || !_cliente.IsConnected)
            throw new InvalidOperationException(
                "No existe una conexión MQTT activa.");

        if (string.IsNullOrWhiteSpace(_topic))
            throw new InvalidOperationException(
                "No hay un topic configurado.");

        var mensajeMqtt = new MqttApplicationMessageBuilder()
            .WithTopic(_topic)
            .WithPayload(mensaje)
            .Build();

        await _cliente.PublishAsync(mensajeMqtt);
    }

    public async Task CerrarConexionAsync()
    {
        if (_cliente != null)
        {
            if (_cliente.IsConnected)
                await _cliente.DisconnectAsync();

            _cliente.Dispose();
            _cliente = null;
        }

        _topic = null;
        _estado = "Without Connection";
    }
}
