# Verschlüsselt den Weg des Spiels zu einem Internet-Server. Das Spiel selbst kann kein TLS: Es verbindet sich mit diesem
# Fenster auf dem eigenen PC, und von hier geht alles über TLS weiter. Vorher wird der Fingerabdruck des Servers verglichen.
# start.ps1 startet es von selbst. Es endet, wenn das Spiel die Verbindung beendet hat.
param(
    [Parameter(Mandatory)][string]$Server,
    [Parameter(Mandatory)][int]$Port,
    [Parameter(Mandatory)][string]$Fingerprint,
    [Parameter(Mandatory)][int]$LocalPort,
    [string]$Ready = ''        # Name eines Ereignisses, das gesetzt wird, sobald das Spiel sich verbinden kann
)
$ErrorActionPreference = 'Stop'
$Host.UI.RawUI.WindowTitle = 'CloudriseReborn: sichere Verbindung, bitte offen lassen'
Write-Host "Sichere Verbindung zu ${Server}:$Port. Dieses Fenster schließt sich nach dem Spiel von selbst."
Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

public static class CloudriseTunnel
{
    static int open;
    static long idleSince;
    static bool used;

    public static void Run(string host, int port, string fingerprint, int localPort, string ready)
    {
        var listener = new TcpListener(IPAddress.Loopback, localPort);
        listener.Start();
        if (ready != "") using (var e = EventWaitHandle.OpenExisting(ready)) e.Set();
        idleSince = DateTime.UtcNow.Ticks;
        while (true)
        {
            if (listener.Pending())
            {
                var game = listener.AcceptTcpClient();
                Interlocked.Increment(ref open);
                Task.Run(() => One(game, host, port, fingerprint));
                continue;
            }
            // The game needs a while to start. After it has ended, nothing comes any more: a new start needs a new ticket.
            if (Volatile.Read(ref open) == 0 && DateTime.UtcNow.Ticks - Interlocked.Read(ref idleSince) > TimeSpan.FromSeconds(Volatile.Read(ref used) ? 60 : 600).Ticks) break;
            Thread.Sleep(30);
        }
        listener.Stop();
    }

    static async Task One(TcpClient game, string host, int port, string fingerprint)
    {
        var far = new TcpClient();
        try
        {
            await far.ConnectAsync(host, port);
            game.NoDelay = far.NoDelay = true;
            using (var tls = new SslStream(far.GetStream(), false, (s, c, chain, errors) => Print(c.GetRawCertData()) == fingerprint))
            {
                await tls.AuthenticateAsClientAsync("CloudriseReborn", null, SslProtocols.Tls12, false);
                Volatile.Write(ref used, true);
                Console.WriteLine("Verbunden und verschlüsselt.");
                var near = game.GetStream();
                await Task.WhenAny(Pass(near, tls), Pass(tls, near));
            }
            Console.WriteLine("Verbindung beendet.");
        }
        catch (AuthenticationException) { Console.WriteLine("Der Fingerabdruck stimmt nicht. Das ist nicht der erwartete Server, es wurde nichts gesendet."); }
        catch (Exception e) { Console.WriteLine("Verbindung verloren: " + e.GetBaseException().Message); }
        finally
        {
            far.Close();
            game.Close();
            Interlocked.Exchange(ref idleSince, DateTime.UtcNow.Ticks);
            Interlocked.Decrement(ref open);
        }
    }

    static async Task Pass(Stream from, Stream to)
    {
        var data = new byte[16384];
        try { for (int n; (n = await from.ReadAsync(data, 0, data.Length)) > 0; ) await to.WriteAsync(data, 0, n); }
        catch (IOException) { }
        catch (ObjectDisposedException) { }
    }

    static string Print(byte[] certificate) { using (var sha = SHA256.Create()) return BitConverter.ToString(sha.ComputeHash(certificate)).Replace("-", ""); }
}
'@
[CloudriseTunnel]::Run($Server, $Port, $Fingerprint, $LocalPort, $Ready)
