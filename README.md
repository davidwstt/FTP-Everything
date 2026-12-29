<div align="center">

<img src="icon.png" alt="FTP Everything" width="140">

# FTP Everything

### Send large files from a Windows PC or an Android phone to a PS5, a Switch and other devices at home

[![License](https://img.shields.io/badge/license-GPL--3.0-2b6cb0?style=for-the-badge)](LICENSE)
![Platform](https://img.shields.io/badge/Windows%20%2B%20Android-0078D4?style=for-the-badge)

<a href="https://davidwstt.github.io/FTP-Everything/"><img src="https://img.shields.io/badge/%E2%96%B6%20%20OPEN%20THE%20INSTALLER-111111?style=for-the-badge&labelColor=0a66c2" alt="Open the installer" height="44"></a>
&nbsp;
<a href="https://www.youtube.com/@Davidwstt"><img src="https://img.shields.io/badge/YouTube-@Davidwstt-FF0000?style=for-the-badge&logo=youtube&logoColor=white" alt="YouTube @Davidwstt" height="44"></a>

**🇬🇧 English** · [🇧🇷 Português](#-português)

</div>

---

![Window](janela-en.png)

- A small FTP server: choose a folder and type the address on the device.
- Resume, progress, speed, time left, and a warning when the copy stops.
- Eye button that hides the address, handy when recording video.
- Languages: English, Portuguese (Brazil), Spanish, Chinese and Japanese.
- For the Nintendo Switch, use it with **[Ponte](https://davidwstt.github.io/Ponte/)**.

> [!WARNING]
> There is **no password**: anyone on your network can see the chosen folder. Use it only on your home network and never open port 2121 on your router. Letting the device write or delete is off by default.

The program runs as administrator because it creates a Windows Firewall rule named "FTP Everything" for itself, limited to the local network. The .exe is not signed, so Windows may show a warning.

**Build:** run `build.bat` (uses the compiler that comes with Windows, .NET Framework 4).

## 📱 No PC? Android app

**[Download FTPEverything.apk](https://github.com/davidwstt/FTP-Everything/releases/latest/download/FTPEverything.apk)** (Android 7 or newer), tap **START** and choose a folder. The source is in [`android/`](android), and [GitHub Actions](https://github.com/davidwstt/FTP-Everything/actions) builds and tests the APK. It asks for access to all files so it can read zip, nro and nsp, but shares only the folder you choose, and only with the local network. It was tested on simulated phones (Android 8 and 14).

## 🙏 Credits

A project by **[Davidwstt](https://www.youtube.com/@Davidwstt)**, made with lots of AI and faith. 🤖🙏 **[Subscribe to the channel!](https://www.youtube.com/@Davidwstt)**


---

## 🇧🇷 Português

![Janela](janela-pt.png)

- Um servidor FTP simples: escolha a pasta e digite o endereço no aparelho.
- Continua de onde parou, mostra a velocidade e avisa se a cópia parar.
- Botão de olho que esconde o endereço, bom para gravar vídeo.
- Idiomas: português, inglês, espanhol, chinês e japonês.
- No Nintendo Switch, use com o **[Ponte](https://davidwstt.github.io/Ponte/)**.

> [!WARNING]
> **Não tem senha**: quem estiver na sua rede pode ver a pasta escolhida. Use só na rede de casa e nunca abra a porta 2121 no roteador. Gravar e apagar pelo aparelho vem desligado.

Ele roda como administrador porque cria uma regra no Firewall do Windows chamada "FTP Everything", só para a rede local. O .exe não é assinado, então o Windows pode mostrar um aviso.

**Compilar:** rode o `build.bat`.

## 📱 Sem PC? App para Android

**[Baixar FTPEverything.apk](https://github.com/davidwstt/FTP-Everything/releases/latest/download/FTPEverything.apk)** (Android 7 ou mais novo), toque em **LIGAR** e escolha a pasta. O código está em [`android/`](android), e o GitHub Actions monta e testa o APK. Ele pede acesso a todos os arquivos para ler zip, nro e nsp, mas só compartilha a pasta que você escolher, e só na rede local. Foi testado em celulares simulados (Android 8 e 14).

## 🙏 Créditos

Um projeto de **[Davidwstt](https://www.youtube.com/@Davidwstt)**, feito com muita IA e fé. 🤖🙏 **[Se inscreva no canal!](https://www.youtube.com/@Davidwstt)**
