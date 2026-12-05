<div align="center">

# NØTRACE

**Private messaging over MQTT, end-to-end encrypted and routed through Tor.**

*Private communication. No unnecessary traces.*

</div>

---

## What is NØTRACE?

NØTRACE is a desktop application for chatting through a public MQTT broker. It is designed to leave as little trace as possible:

- **Messages travel encrypted**: the broker only ever sees ciphertext.
- **Connections go through Tor**: the broker never sees your real IP address.
- **No history is stored**: when you close a chat or the application, the conversation is erased from your computer.

You don't need to install Tor yourself. The application downloads and manages its own Tor the first time it runs.

## Screenshots

<p align="center">
  <img src="Screenshots/bienvenida.png" alt="Welcome screen" width="700"><br>
  <em>Welcome screen</em>
</p>

<p align="center">
  <img src="Screenshots/nueva-conversacion.png" alt="New conversation" width="700"><br>
  <em>Setting up a new conversation</em>
</p>

<p align="center">
  <img src="Screenshots/chat.png" alt="Conversation" width="700"><br>
  <em>Encrypted conversation with several participants</em>
</p>

## Features

- Multiple simultaneous conversations, each with its own broker, topic and password.
- **AES-256-GCM** encryption with a key derived via **PBKDF2-SHA256** (100,000 iterations, random salt per message).
- All MQTT traffic goes out through Tor's SOCKS5 proxy, with remote DNS resolution.
- Automatic download and startup of Tor (`tor-expert-bundle`).
- Per-chat status indicator: `Connected`, `Connecting` or `Without Connection`.
- Each author gets a stable, unique color derived from their name.
- Cross-platform interface built with [Avalonia UI](https://avaloniaui.net/).

## How it works

```
┌──────────┐   message    ┌─────────────┐  ciphertext  ┌─────────────┐   SOCKS5   ┌─────┐   ┌────────┐
│ You type │ ───────────▶ │ AES-256-GCM │ ───────────▶ │ MQTT client │ ─────────▶ │ Tor │──▶│ Broker │
└──────────┘              └─────────────┘              └─────────────┘ 127.0.0.1  └─────┘   └────────┘
                                                                        :9050
```

1. When the application starts, Tor is launched in the background and listens on `127.0.0.1:9050`.
2. Until Tor is ready, the add-chat button stays disabled.
3. When you create a conversation, the application connects to the broker **through Tor** and subscribes to the topic (the *Chat ID*).
4. Every message is encrypted with the conversation's password before it is published.
5. Incoming messages are decrypted locally. If the password doesn't match, the message is discarded.

## Quick start

### 1. Run the compiled version

The precompiled binaries are in the [`Compiled/`](./Compiled) folder.

**Linux**

```bash
cd Compiled
chmod +x ./NØTRACE
./NØTRACE
```

**Windows**

Open `Compiled\NØTRACE.exe`.

> The first run needs an internet connection to download Tor (a few MB). After that it is cached and not downloaded again.

### 2. Create a conversation

Click **+** and fill in the form:

| Field | Description | Example |
|---|---|---|
| **Username** | Your name in the chat. Also used as the MQTT *Client ID*. | `John Doe` |
| **Broker** | Address of the MQTT server. | `test.mosquitto.org` |
| **Port** | Broker port. | `1883` |
| **Chat ID** | MQTT topic of the conversation. | `my-secret-room` |
| **Encryption password** | Password used to encrypt messages. | *(a long passphrase)* |

To chat with someone else, both of you must use **the same broker, port, Chat ID and password**. Share those details through a secure channel, separate from the chat itself.

## Building from source

### Requirements

- [.NET SDK 10](https://dotnet.microsoft.com/download)
- Linux (x64 or arm64) or Windows x64

### Steps

```bash
git clone https://github.com/Daniel081004/NOTRACE
cd NOTRACE

# Run in development mode
dotnet run

# Produce a distributable build
dotnet publish -c Release -o ./Compiled
```

## Where Tor stores its files

| System | Path |
|---|---|
| Linux | `~/.local/share/NOTRACE/Tor/` |
| Windows | `%LOCALAPPDATA%\NOTRACE\Tor\` |

If Tor fails to start or got corrupted, close the application and delete the version folder (for example `.../Tor/16.0.3`). It will be downloaded again on the next launch.

## Troubleshooting

**`Exec format error` when starting Tor**
A file that wasn't the Tor program was executed (the package's `debug/` folder also contains a file named `tor`). This is fixed in `TorService.FindTorExecutable()`. If you hit it on an older build, update and delete the Tor folder.

**The add-chat button stays disabled**
Tor hasn't finished starting yet. Wait a few seconds. If it doesn't change, check your internet connection and make sure port `9050` isn't being used by another program.

**The chat stays on `Connecting` or `Without Connection`**
Check the broker and port. Some public brokers block Tor exit nodes or may be unavailable.

## Security and limitations

NØTRACE reduces the trace you leave, but it is **not perfect anonymity**. Before using it, keep in mind:

- **Tor hides your IP from the broker, not the metadata.** The *Chat ID* (topic) and the *Client ID* (your username) are visible to the broker.
- **The connection to the broker does not use TLS.** The message is encrypted, but the Tor exit node can see the topic, the Client ID, and the size and timing of messages.
- **Security depends on the password.** Use a long, unique passphrase and share it through a secure channel.
- **Anyone who knows the topic** can subscribe and see the encrypted messages, and can publish junk to the channel.
- **There is no identity verification.** Any participant with the password can use any name they like.
- **Other participants may keep their own copies** of the conversation. Deleting your history doesn't delete theirs.
- Public brokers may log activity. If you need stronger guarantees, run your own broker.

Use it responsibly. The developers are not responsible for its misuse.

## Built with

- [.NET 10](https://dotnet.microsoft.com/) and [Avalonia UI 12](https://avaloniaui.net/)
- [MQTTnet](https://github.com/dotnet/MQTTnet) and `MQTTnet.Extensions.Socks5`
- [CommunityToolkit.Mvvm](https://learn.microsoft.com/dotnet/communitytoolkit/mvvm/)
- [Tor Expert Bundle](https://www.torproject.org/download/tor/)

## License

NØTRACE is intended to be free to use, modify, and distribute.

If you create your own version or derivative project based on NØTRACE, giving credit to the original project is greatly appreciated, although it is not mandatory.

**License note:** To make these permissions legally clear, consider publishing the project under the MIT License. It allows commercial and non-commercial use, modification, and redistribution, without requiring attribution to the original author. Attribution can instead be requested as a courtesy.

If you find NØTRACE useful, consider giving the repository a star on GitHub!